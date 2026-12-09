using System.Globalization;
using System.Security.Cryptography;
using System.Threading.Channels;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Security.Cryptography;
using WritingPad.Core.Connectivity;
using WritingPad.Core.Devices;
using WritingPad.Core.Pages;
using WritingPad.Core.Protocol;
using WritingPad.Core.Recorded;

namespace WritingPad_Windows;

internal sealed class SlateSyncException : Exception
{
    public SlateSyncException(ConnectionFailureReason reason, string message, Exception? inner = null)
        : base(message, inner)
    {
        Reason = reason;
    }

    public ConnectionFailureReason Reason { get; }
}

internal sealed record SlateImportedSegment(string Id, DateTimeOffset Timestamp, int PointCount);

internal sealed record SlateSyncResult(
    int Imported,
    int Skipped,
    int Failed,
    IReadOnlyList<SlateImportedSegment> Segments,
    BatteryReading? Battery);

internal sealed class SlateSyncService : IAsyncDisposable
{
    private static readonly Guid CommandServiceUuid = Guid.Parse("6e400001-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid CommandWriteUuid = Guid.Parse("6e400002-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid CommandNotifyUuid = Guid.Parse("6e400003-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid RecordingServiceUuid = Guid.Parse("ffee0001-bbaa-9988-7766-554433221100");
    private static readonly Guid BatteryServiceUuid = Guid.Parse("0000180f-0000-1000-8000-00805f9b34fb");
    private static readonly Guid BatteryLevelUuid = Guid.Parse("00002a19-0000-1000-8000-00805f9b34fb");
    private static readonly Guid RecordingNotifyUuid = Guid.Parse("ffee0003-bbaa-9988-7766-554433221100");
    private static readonly Guid RecordingIndicateUuid = Guid.Parse("ffee0004-bbaa-9988-7766-554433221100");

    private readonly Channel<byte[]> _notifications = Channel.CreateUnbounded<byte[]>();
    private readonly object _fileLock = new();
    private readonly MemoryStream _fileBuffer = new();
    private BluetoothLEDevice? _device;
    private GattCharacteristic? _writeCharacteristic;
    private GattCharacteristic? _notifyCharacteristic;
    private GattCharacteristic? _batteryLevelCharacteristic;
    private GattCharacteristic? _fileNotifyCharacteristic;
    private GattCharacteristic? _fileIndicateCharacteristic;

    public event Action<string>? StatusChanged;
    public event Action<ConnectionStatus>? StateChanged;
    public event Action<BatteryReading>? BatteryChanged;

    public async Task<SlateSyncResult> SyncAllAsync(
        ulong address,
        CancellationToken cancellationToken = default)
    {
        var imported = 0;
        var skipped = 0;
        var failed = 0;
        var importedSegments = new List<SlateImportedSegment>();


        try
        {
            StateChanged?.Invoke(ConnectionStatus.Scanning);
            Status("Waiting for the Slate to advertise...");
            var addressType = await WaitForAdvertisementAsync(
                address,
                TimeSpan.FromSeconds(60),
                cancellationToken);

            StateChanged?.Invoke(ConnectionStatus.Connecting);
            Status("Connecting...");
            await ConnectAsync(address, addressType, cancellationToken);

            StateChanged?.Invoke(ConnectionStatus.Authorizing);
            await AuthorizeAsync(cancellationToken);

            var battery = await TryReadBatteryAsync(cancellationToken);
            StateChanged?.Invoke(ConnectionStatus.Connected);
            await SwitchModeAsync(DeviceMode.FileTransfer, cancellationToken);

            StateChanged?.Invoke(ConnectionStatus.Syncing);
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = await GetFilesCountAsync(cancellationToken);
                Status($"Files on Slate: {count}.");
                if (count == 0)
                {
                    Status("Sync complete. No files on the Slate.");
                    break;
                }

                var info = await GetFileInfoAsync(cancellationToken);
                Status($"Downloading {info.Size} bytes from {info.Timestamp.LocalDateTime:g}...");
                var raw = await DownloadOldestFileAsync(info.Size, cancellationToken);
                var hash = Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
                var rawPath = Path.Combine(PageCatalog.RawImportsDirectory, $"{hash}.bin");
                var rawExisted = File.Exists(rawPath);
                Directory.CreateDirectory(PageCatalog.RawImportsDirectory);

                try
                {
                    await File.WriteAllBytesAsync(rawPath, raw, cancellationToken);
                }
                catch (Exception exception)
                {
                    throw new SlateSyncException(
                        ConnectionFailureReason.LocalSaveFailed,
                        $"Could not save {hash}.bin locally. The file remains on the Slate.",
                        exception);
                }

                try
                {
                    RecordedFileDecoder.Decode(raw, info.Timestamp.ToUnixTimeMilliseconds());
                }
                catch (Exception exception)
                {
                    failed++;
                    throw new SlateSyncException(
                        ConnectionFailureReason.FileParseFailed,
                        $"Saved {hash}.bin but could not parse it. The file remains on the Slate.",
                        exception);
                }

                var store = await PageStore.LoadAsync(PageCatalog.PagesPath);
                if (store.FindPageForSegment(hash) is null && !rawExisted)
                {
                    imported++;
                    importedSegments.Add(new SlateImportedSegment(
                        hash,
                        info.Timestamp,
                        RecordedFileDecoder.Decode(raw, 0).Points.Count));
                    Status($"Found new segment {hash[..8]}; review required.");
                }
                else
                {
                    skipped++;
                    Status($"Segment {hash[..8]} was already imported.");
                }

                if (count <= 1)
                {
                    Status("Newest file kept on the Slate.");
                    break;
                }

                var deleteResponse = await SendAndReadAsync(
                    WacomCommands.DeleteOldestFile(),
                    TimeSpan.FromSeconds(10),
                    cancellationToken);
                if (deleteResponse is null || !WacomResponses.IsAck(deleteResponse))
                {
                    throw new SlateSyncException(
                        ConnectionFailureReason.SyncFailed,
                        "The page was saved locally, but the Slate did not delete the imported file.");
                }
            }

            return new SlateSyncResult(imported, skipped, failed, importedSegments, battery);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SlateSyncException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new SlateSyncException(
                ConnectionFailureReason.ConnectFailed,
                exception.Message,
                exception);
        }
        finally
        {
            await DisposeAsync();
        }
    }

    private async Task ConnectAsync(
        ulong address,
        BluetoothAddressType addressType,
        CancellationToken cancellationToken)
    {
        _device = await BluetoothLEDevice.FromBluetoothAddressAsync(address, addressType);
        if (_device is null)
        {
            throw new SlateSyncException(
                ConnectionFailureReason.ConnectFailed,
                $"Could not create a Bluetooth device for {address:X12}.");
        }

        GattDeviceServicesResult? services = null;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Status($"Discovering services ({attempt}/5)...");
            services = await _device.GetGattServicesAsync(BluetoothCacheMode.Uncached);
            if (services.Status == GattCommunicationStatus.Success)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }

        if (services is null || services.Status != GattCommunicationStatus.Success)
        {
            throw new SlateSyncException(
                ConnectionFailureReason.ServiceDiscoveryFailed,
                $"Service discovery failed: {services?.Status}. Wake the Slate and retry.");
        }

        var commandService = services.Services.FirstOrDefault(service => service.Uuid == CommandServiceUuid)
            ?? throw new SlateSyncException(
                ConnectionFailureReason.CharacteristicMissing,
                "The Slate command service was not found.");
        var commandCharacteristics = await commandService.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
        _writeCharacteristic = commandCharacteristics.Characteristics.FirstOrDefault(c => c.Uuid == CommandWriteUuid);
        _notifyCharacteristic = commandCharacteristics.Characteristics.FirstOrDefault(c => c.Uuid == CommandNotifyUuid);
        if (_writeCharacteristic is null || _notifyCharacteristic is null)
        {
            throw new SlateSyncException(
                ConnectionFailureReason.CharacteristicMissing,
                "The Slate command characteristics were not found.");
        }

        _notifyCharacteristic.ValueChanged += OnNotification;
        await EnableNotificationsAsync(
            _notifyCharacteristic,
            GattClientCharacteristicConfigurationDescriptorValue.Notify);

        var batteryService = services.Services.FirstOrDefault(service => service.Uuid == BatteryServiceUuid);
        if (batteryService is not null)
        {
            var batteryCharacteristics = await batteryService.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
            _batteryLevelCharacteristic = batteryCharacteristics.Characteristics
                .FirstOrDefault(characteristic => characteristic.Uuid == BatteryLevelUuid);
        }

        var recordingService = services.Services.FirstOrDefault(service => service.Uuid == RecordingServiceUuid)
            ?? throw new SlateSyncException(
                ConnectionFailureReason.CharacteristicMissing,
                "The Slate recording service was not found.");
        var recordingCharacteristics = await recordingService.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
        _fileNotifyCharacteristic = recordingCharacteristics.Characteristics.FirstOrDefault(c => c.Uuid == RecordingNotifyUuid);
        _fileIndicateCharacteristic = recordingCharacteristics.Characteristics.FirstOrDefault(c => c.Uuid == RecordingIndicateUuid);
        if (_fileNotifyCharacteristic is null || _fileIndicateCharacteristic is null)
        {
            throw new SlateSyncException(
                ConnectionFailureReason.CharacteristicMissing,
                "The Slate recording characteristics were not found.");
        }

        _fileNotifyCharacteristic.ValueChanged += OnFileData;
        _fileIndicateCharacteristic.ValueChanged += OnFileData;
        await EnableNotificationsAsync(
            _fileNotifyCharacteristic,
            GattClientCharacteristicConfigurationDescriptorValue.Notify);
        await EnableNotificationsAsync(
            _fileIndicateCharacteristic,
            GattClientCharacteristicConfigurationDescriptorValue.Indicate);
    }

    private async Task AuthorizeAsync(CancellationToken cancellationToken)
    {
        var appId = LoadOrCreateAppId();
        Status("Checking authorization...");
        var check = await SendAndReadAsync(
            WacomCommands.CheckAuthorization(appId),
            TimeSpan.FromSeconds(5),
            cancellationToken);
        if (check is not null && WacomResponses.IsAck(check))
        {
            return;
        }

        Status("Press the Slate button to confirm authorization...");
        var authorize = await SendAndReadAsync(
            WacomCommands.Authorize(appId),
            TimeSpan.FromSeconds(60),
            cancellationToken);
        if (authorize is [0xE4, 0x01, 0x00])
        {
            return;
        }

        throw new SlateSyncException(
            ConnectionFailureReason.AuthorizationTimeout,
            "Authorization was not confirmed. Press the Slate button and retry.");
    }

    private async Task SwitchModeAsync(DeviceMode mode, CancellationToken cancellationToken)
    {
        var response = await SendAndReadAsync(
            WacomCommands.SwitchMode(mode),
            TimeSpan.FromSeconds(10),
            cancellationToken);
        if (response is null || !WacomResponses.IsAck(response))
        {
            throw new SlateSyncException(
                ConnectionFailureReason.ModeSwitchFailed,
                $"Could not switch the Slate to {mode} mode.");
        }
    }

    private async Task<ushort> GetFilesCountAsync(CancellationToken cancellationToken)
    {
        var response = await SendAndReadAsync(
            WacomCommands.GetFilesCount(),
            TimeSpan.FromSeconds(10),
            cancellationToken);
        if (response is null || !WacomResponses.TryParseFileCount(response, out var count))
        {
            throw new SlateSyncException(
                ConnectionFailureReason.NotificationTimeout,
                "Could not read the Slate file count.");
        }

        return count;
    }

    private async Task<WritingPad.Core.Protocol.FileInfo> GetFileInfoAsync(CancellationToken cancellationToken)
    {
        var response = await SendAndReadAsync(
            WacomCommands.GetFileInfo(),
            TimeSpan.FromSeconds(10),
            cancellationToken);
        if (response is null || !WacomResponses.TryParseFileInfo(response, out var info))
        {
            throw new SlateSyncException(
                ConnectionFailureReason.NotificationTimeout,
                "Could not read the Slate file info.");
        }

        return info;
    }

    private async Task<byte[]> DownloadOldestFileAsync(
        uint expectedSize,
        CancellationToken cancellationToken)
    {
        lock (_fileLock)
        {
            _fileBuffer.SetLength(0);
        }

        DrainNotifications();
        var start = await SendAndReadAsync(
            WacomCommands.DownloadOldestFile(),
            TimeSpan.FromSeconds(10),
            cancellationToken);
        if (start is null || !WacomResponses.TryParseUploadStarted(start))
        {
            throw new SlateSyncException(
                ConnectionFailureReason.SyncFailed,
                "The Slate did not start the file download.");
        }

        var deadline = DateTime.UtcNow + TimeSpan.FromMinutes(2);
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var remaining = deadline - DateTime.UtcNow;
            var frame = await ReadNextFrameAsync(remaining, cancellationToken);
            if (frame is null)
            {
                throw new SlateSyncException(
                    ConnectionFailureReason.DownloadTimeout,
                    "File download timed out. Keep the Slate awake and retry.");
            }

            if (WacomResponses.TryParseUploadEnded(frame, out var ended))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
                byte[] raw;
                lock (_fileLock)
                {
                    raw = _fileBuffer.ToArray();
                }

                if (raw.Length != expectedSize)
                {
                    throw new SlateSyncException(
                        ConnectionFailureReason.DownloadTimeout,
                        $"Received {raw.Length} bytes, expected {expectedSize}.");
                }

                if (Crc32.Compute(raw) != ended.Crc32)
                {
                    throw new SlateSyncException(
                        ConnectionFailureReason.CrcMismatch,
                        "Downloaded file failed CRC verification. The file remains on the Slate.");
                }

                return raw;
            }

            if (WacomResponses.TryGetNackCode(frame, out var nackCode))
            {
                throw new SlateSyncException(
                    ConnectionFailureReason.SyncFailed,
                    $"The Slate rejected the download (NACK {nackCode}).");
            }
        }

        throw new SlateSyncException(
            ConnectionFailureReason.DownloadTimeout,
            "File download timed out. Keep the Slate awake and retry.");
    }

    private async Task<byte[]?> SendAndReadAsync(
        byte[] frame,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        DrainNotifications();
        var buffer = CryptographicBuffer.CreateFromByteArray(frame);
        var status = await _writeCharacteristic!.WriteValueAsync(buffer);
        if (status != GattCommunicationStatus.Success)
        {
            throw new SlateSyncException(
                ConnectionFailureReason.WriteFailed,
                $"Bluetooth write failed: {status}.");
        }

        return await ReadNextFrameAsync(timeout, cancellationToken);
    }

    private async Task<byte[]?> ReadNextFrameAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            return await _notifications.Reader.ReadAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private async Task<BatteryReading?> TryReadBatteryAsync(CancellationToken cancellationToken)
    {
        BatteryReading? reading = null;
        if (_batteryLevelCharacteristic is not null)
        {
            try
            {
                var value = await _batteryLevelCharacteristic.ReadValueAsync(BluetoothCacheMode.Uncached);
                if (value.Status == GattCommunicationStatus.Success)
                {
                    CryptographicBuffer.CopyToByteArray(value.Value, out var data);
                    if (data.Length > 0 && data[0] <= 100)
                    {
                        reading = new BatteryReading(data[0], null);
                    }
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Status("Battery level characteristic was unavailable.");
            }
        }

        try
        {
            var response = await SendAndReadAsync(
                WacomCommands.GetBatteryState(),
                TimeSpan.FromSeconds(3),
                cancellationToken);
            if (response is not null && WacomResponses.TryParseBatteryState(response, out var wacomReading))
            {
                reading = wacomReading;
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            Status($"Battery state unavailable: {exception.Message}");
        }

        return reading;
    }

    private async Task EnableNotificationsAsync(
        GattCharacteristic characteristic,
        GattClientCharacteristicConfigurationDescriptorValue value)
    {
        var status = await characteristic.WriteClientCharacteristicConfigurationDescriptorAsync(value);
        if (status != GattCommunicationStatus.Success)
        {
            throw new SlateSyncException(
                ConnectionFailureReason.CharacteristicMissing,
                $"Enabling {value} for {characteristic.Uuid} failed: {status}.");
        }
    }

    private static async Task<BluetoothAddressType> WaitForAdvertisementAsync(
        ulong targetAddress,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<BluetoothAddressType>(TaskCreationOptions.RunContinuationsAsynchronously);
        var watcher = new BluetoothLEAdvertisementWatcher
        {
            ScanningMode = BluetoothLEScanningMode.Active
        };

        watcher.Received += (watcherSender, args) =>
        {
            if (args.BluetoothAddress != targetAddress)
            {
                return;
            }

            foreach (var manufacturerData in args.Advertisement.ManufacturerData)
            {
                CryptographicBuffer.CopyToByteArray(manufacturerData.Data, out var payload);
                var fullData = new byte[payload.Length + 2];
                fullData[0] = (byte)(manufacturerData.CompanyId & 0xFF);
                fullData[1] = (byte)(manufacturerData.CompanyId >> 8);
                payload.CopyTo(fullData, 2);

                if (WacomAdvertisement.TryMatch(fullData, out _))
                {
                    completion.TrySetResult(args.BluetoothAddressType);
                    watcher.Stop();
                }
            }
        };

        watcher.Start();
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        var completed = await Task.WhenAny(completion.Task, Task.Delay(timeout, timeoutSource.Token));
        watcher.Stop();

        if (completed != completion.Task)
        {
            throw new SlateSyncException(
                ConnectionFailureReason.PadNotAdvertising,
                "The Slate is not advertising. Wake it and press its button, then retry.");
        }

        return await completion.Task;
    }

    private void OnNotification(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        CryptographicBuffer.CopyToByteArray(args.CharacteristicValue, out var data);
        if (WacomResponses.TryParseBatteryState(data, out var battery))
        {
            BatteryChanged?.Invoke(battery);
        }

        _notifications.Writer.TryWrite(data);
    }

    private void OnFileData(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        CryptographicBuffer.CopyToByteArray(args.CharacteristicValue, out var data);
        lock (_fileLock)
        {
            _fileBuffer.Write(data);
        }
    }

    private void DrainNotifications()
    {
        while (_notifications.Reader.TryRead(out _))
        {
        }
    }

    private static byte[] LoadOrCreateAppId()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WritingPad");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "appid.hex");
        if (File.Exists(path))
        {
            var existing = File.ReadAllText(path).Trim();
            if (existing.Length == 12)
            {
                return Convert.FromHexString(existing);
            }
        }

        var appId = RandomNumberGenerator.GetBytes(6);
        File.WriteAllText(path, Convert.ToHexString(appId));
        return appId;
    }

    private void Status(string message)
    {
        StatusChanged?.Invoke(message);
    }

    public ValueTask DisposeAsync()
    {
        if (_notifyCharacteristic is not null)
        {
            _notifyCharacteristic.ValueChanged -= OnNotification;
        }

        if (_fileNotifyCharacteristic is not null)
        {
            _fileNotifyCharacteristic.ValueChanged -= OnFileData;
        }

        if (_fileIndicateCharacteristic is not null)
        {
            _fileIndicateCharacteristic.ValueChanged -= OnFileData;
        }

        _device?.Dispose();
        _device = null;
        return ValueTask.CompletedTask;
    }
}
