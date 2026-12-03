using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Security.Cryptography;
using WritingPad.Core.Devices;
using WritingPad.Core.Protocol;
using WritingPad.Core.Recorded;

namespace WritingPad.BleSpike;

internal sealed class ColumbiaConsumerSession : IAsyncDisposable
{
    private static readonly Guid CommandServiceUuid = Guid.Parse("6e400001-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid CommandWriteUuid = Guid.Parse("6e400002-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid CommandNotifyUuid = Guid.Parse("6e400003-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid RecordingServiceUuid = Guid.Parse("ffee0001-bbaa-9988-7766-554433221100");
    private static readonly Guid RecordingNotifyUuid = Guid.Parse("ffee0003-bbaa-9988-7766-554433221100");
    private static readonly Guid RecordingIndicateUuid = Guid.Parse("ffee0004-bbaa-9988-7766-554433221100");

    private readonly Channel<byte[]> _notifications = Channel.CreateUnbounded<byte[]>();
    private readonly object _fileLock = new();
    private readonly MemoryStream _fileBuffer = new();
    private BluetoothLEDevice? _device;
    private GattCharacteristic? _writeCharacteristic;
    private GattCharacteristic? _notifyCharacteristic;
    private GattCharacteristic? _fileNotifyCharacteristic;
    private GattCharacteristic? _fileIndicateCharacteristic;

    public static async Task RunAsync(
        string macAddress,
        BluetoothAddressType fallbackAddressType,
        bool deleteAfterImport = false)
    {
        var address = ulong.Parse(macAddress.Replace(":", string.Empty), NumberStyles.HexNumber);
        Console.WriteLine($"Scanning for {macAddress}...");
        var found = await WaitForAdvertisementAsync(
            address,
            TimeSpan.FromSeconds(90),
            fallbackAddressType,
            requiredState: null);
        Console.WriteLine($"Found {found.Match.Family}/{found.Match.State} as {found.AddressType}.");

        await using var session = new ColumbiaConsumerSession();
        await session.ConnectAsync(address, found.AddressType);
        if (!await session.AuthorizeAsync())
        {
            Console.WriteLine("Authorization did not complete.");
            return;
        }

        await session.RunFileTransferPocAsync(deleteAfterImport);
    }

    private static async Task<FoundAdvertisement> WaitForAdvertisementAsync(
        ulong targetAddress,
        TimeSpan timeout,
        BluetoothAddressType fallbackAddressType,
        WacomAdvertisementState? requiredState)
    {
        var completion = new TaskCompletionSource<FoundAdvertisement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var watcher = new BluetoothLEAdvertisementWatcher
        {
            ScanningMode = BluetoothLEScanningMode.Active
        };

        watcher.Received += (_, args) =>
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

                if (WacomAdvertisement.TryMatch(fullData, out var match) && (requiredState is null || match.State == requiredState))
                {
                    completion.TrySetResult(new FoundAdvertisement(match, args.BluetoothAddressType));
                    watcher.Stop();
                }
            }
        };

        watcher.Start();
        var completed = await Task.WhenAny(completion.Task, Task.Delay(timeout));
        watcher.Stop();

        if (completed != completion.Task)
        {
            throw new TimeoutException(
                $"No Wacom advertisement from {targetAddress:X12} within {timeout.TotalSeconds:0} seconds. " +
                $"Last fallback address type: {fallbackAddressType}.");
        }

        return await completion.Task;
    }

    private async Task ConnectAsync(ulong address, BluetoothAddressType addressType)
    {
        Console.WriteLine($"Connecting to {address:X12} ({addressType})...");
        _device = await BluetoothLEDevice.FromBluetoothAddressAsync(address, addressType);
        if (_device is null)
        {
            throw new InvalidOperationException($"Could not create BluetoothLEDevice for {address:X12}.");
        }

        _device.ConnectionStatusChanged += (_, _) =>
            Console.WriteLine($"Connection status: {_device.ConnectionStatus}");

        Console.WriteLine(
            $"Pairing: paired={_device.DeviceInformation.Pairing.IsPaired}, " +
            $"canPair={_device.DeviceInformation.Pairing.CanPair}, " +
            $"status={_device.ConnectionStatus}");

        GattDeviceServicesResult? serviceResult = null;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            Console.WriteLine($"Service discovery attempt {attempt}...");
            serviceResult = await _device.GetGattServicesAsync(BluetoothCacheMode.Uncached);
            Console.WriteLine($"Service discovery status: {serviceResult.Status}");
            if (serviceResult.Status == GattCommunicationStatus.Success)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        if (serviceResult is null || serviceResult.Status != GattCommunicationStatus.Success)
        {
            throw new InvalidOperationException(
                $"Service discovery failed: {serviceResult?.Status}. Wake the Slate and retry.");
        }

        Console.WriteLine($"Discovered {serviceResult.Services.Count} services.");
        foreach (var service in serviceResult.Services)
        {
            var characteristicResult = await service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
            var characteristics = characteristicResult.Status == GattCommunicationStatus.Success
                ? characteristicResult.Characteristics
                : [];
            Console.WriteLine($"  {service.Uuid}  ({characteristics.Count} characteristics)");
            foreach (var characteristic in characteristics)
            {
                Console.WriteLine($"    {characteristic.Uuid}  {characteristic.CharacteristicProperties}");
            }
        }

        var commandService = serviceResult.Services.FirstOrDefault(service => service.Uuid == CommandServiceUuid)
            ?? throw new InvalidOperationException($"Command service {CommandServiceUuid} was not found.");
        var commandCharacteristics = await commandService.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
        _writeCharacteristic = commandCharacteristics.Characteristics.FirstOrDefault(characteristic => characteristic.Uuid == CommandWriteUuid);
        _notifyCharacteristic = commandCharacteristics.Characteristics.FirstOrDefault(characteristic => characteristic.Uuid == CommandNotifyUuid);
        if (_writeCharacteristic is null || _notifyCharacteristic is null)
        {
            throw new InvalidOperationException("Command write/notify characteristics were not found.");
        }

        _notifyCharacteristic.ValueChanged += OnNotification;
        await EnableNotificationsAsync(_notifyCharacteristic, GattClientCharacteristicConfigurationDescriptorValue.Notify);

        var recordingService = serviceResult.Services.FirstOrDefault(service => service.Uuid == RecordingServiceUuid)
            ?? throw new InvalidOperationException($"Recording service {RecordingServiceUuid} was not found.");
        var recordingCharacteristics = await recordingService.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
        _fileNotifyCharacteristic = recordingCharacteristics.Characteristics.FirstOrDefault(characteristic => characteristic.Uuid == RecordingNotifyUuid);
        _fileIndicateCharacteristic = recordingCharacteristics.Characteristics.FirstOrDefault(characteristic => characteristic.Uuid == RecordingIndicateUuid);
        if (_fileNotifyCharacteristic is null || _fileIndicateCharacteristic is null)
        {
            throw new InvalidOperationException("Recording notify/indicate characteristics were not found.");
        }

        _fileNotifyCharacteristic.ValueChanged += OnFileData;
        _fileIndicateCharacteristic.ValueChanged += OnFileData;
        await EnableNotificationsAsync(_fileNotifyCharacteristic, GattClientCharacteristicConfigurationDescriptorValue.Notify);
        await EnableNotificationsAsync(_fileIndicateCharacteristic, GattClientCharacteristicConfigurationDescriptorValue.Indicate);

        Console.WriteLine("Notifications enabled.");
    }

    private async Task EnableNotificationsAsync(
        GattCharacteristic characteristic,
        GattClientCharacteristicConfigurationDescriptorValue value)
    {
        var status = await characteristic.WriteClientCharacteristicConfigurationDescriptorAsync(value);
        if (status != GattCommunicationStatus.Success)
        {
            throw new InvalidOperationException(
                $"Enabling {value} for {characteristic.Uuid} failed: {status}.");
        }
    }

    private async Task<bool> AuthorizeAsync()
    {
        var appId = LoadOrCreateAppId();
        Console.WriteLine($"App ID: {Convert.ToHexString(appId)}");

        var checkFrame = WacomCommands.CheckAuthorization(appId);
        Console.WriteLine($"TX check: {Convert.ToHexString(checkFrame)}");
        await WriteAsync(checkFrame);
        var checkResult = await ReadFramesAsync(TimeSpan.FromSeconds(10));
        if (checkResult is { Length: 3 } && WacomResponses.IsAck(checkResult))
        {
            Console.WriteLine("Check authorization acknowledged.");
            return true;
        }

        Console.WriteLine("Check authorization was not acknowledged. Trying authorize.");

        var authorizeFrame = WacomCommands.Authorize(appId);
        Console.WriteLine($"TX authorize: {Convert.ToHexString(authorizeFrame)}");
        Console.WriteLine("If the Slate is waiting for user confirmation, press its button now.");
        await WriteAsync(authorizeFrame);
        Console.Beep(1200, 250);
        Console.Beep(1200, 250);

        var result = await ReadFramesAsync(TimeSpan.FromSeconds(60));
        if (result is [0xE4, 0x01, 0x00])
        {
            Console.WriteLine("User confirmation acknowledged.");
            return true;
        }

        if (result is [0xE4, 0x01, 0x01])
        {
            Console.WriteLine("User confirmation timed out.");
            return false;
        }

        Console.WriteLine("No authorization completion frame received.");
        return false;
    }

    private async Task RunFileTransferPocAsync(bool deleteAfterImport)
    {
        await QueryDeviceInfoAsync();
        await SwitchModeAsync(DeviceMode.FileTransfer);

        while (true)
        {
            var count = await GetFilesCountAsync();
            Console.WriteLine($"Files on pad: {count}");
            if (count == 0)
            {
                return;
            }

            var info = await GetFileInfoAsync();
            Console.WriteLine($"Oldest file size: {info.Size} bytes, timestamp: {info.Timestamp:O}");

            var raw = await DownloadOldestFileAsync(info.Size);
            if (raw is null)
            {
                return;
            }

            var hash = Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WritingPad",
                "raw-imports");
            Directory.CreateDirectory(directory);
            var rawPath = Path.Combine(directory, $"{hash}.bin");
            await File.WriteAllBytesAsync(rawPath, raw);
            Console.WriteLine($"Saved raw file: {rawPath}");

            try
            {
                var page = RecordedFileDecoder.Decode(raw, info.Timestamp.ToUnixTimeMilliseconds());
                var summary = new
                {
                    source = "Bamboo Slate A4 / Columbia Consumer",
                    sha256 = hash,
                    size = raw.Length,
                    fileVersion = $"0x{page.FileVersion:X8}",
                    crc32 = $"0x{Crc32.Compute(raw):X8}",
                    points = page.Points.Count,
                    strokes = page.StrokeCount,
                    descriptors = page.Descriptors.Count,
                    lostPoints = page.LostPointCount,
                    startTimestampMs = page.StartTimestampMilliseconds,
                    endTimestampMs = page.EndTimestampMilliseconds
                };

                var summaryPath = Path.ChangeExtension(rawPath, ".json");
                await File.WriteAllTextAsync(
                    summaryPath,
                    JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
                Console.WriteLine($"Saved summary: {summaryPath}");
                Console.WriteLine(JsonSerializer.Serialize(summary));
            }
            catch (Exception exception)
            {
                Console.WriteLine($"Raw file saved, but parsing failed: {exception}");
            }

            if (!deleteAfterImport)
            {
                Console.WriteLine("Stopping after one file. Pad file was not deleted.");
                return;
            }

            if (count <= 1)
            {
                Console.WriteLine("Newest file imported; keeping it on the pad.");
                return;
            }

            var deleteResponse = await SendAndReadAsync(WacomCommands.DeleteOldestFile(), TimeSpan.FromSeconds(10));
            if (deleteResponse is null || !WacomResponses.IsAck(deleteResponse))
            {
                Console.WriteLine("Delete failed; stopping.");
                return;
            }

            Console.WriteLine("Deleted oldest file from pad.");
        }
    }

    private async Task QueryDeviceInfoAsync()
    {
        var name = await SendAndReadAsync(WacomCommands.GetDeviceName(), TimeSpan.FromSeconds(5));
        if (name is not null && WacomResponses.TryParseDeviceName(name, out var deviceName))
        {
            Console.WriteLine($"Device name: {deviceName}");
        }

        var firmware = await SendAndReadAsync(WacomCommands.GetFirmwareVersion(), TimeSpan.FromSeconds(5));
        if (firmware is not null && WacomResponses.TryGetFirmwareVersionPayload(firmware, out var firmwarePayload))
        {
            Console.WriteLine($"Firmware bytes: {Convert.ToHexString(firmwarePayload)}");
        }

        var width = await SendAndReadAsync(WacomCommands.GetParameter(3), TimeSpan.FromSeconds(5));
        if (width is not null && WacomResponses.TryParseParameterValue(width, out var widthValue))
        {
            Console.WriteLine($"NOTE_WIDTH: {widthValue.Value}");
        }

        var height = await SendAndReadAsync(WacomCommands.GetParameter(4), TimeSpan.FromSeconds(5));
        if (height is not null && WacomResponses.TryParseParameterValue(height, out var heightValue))
        {
            Console.WriteLine($"NOTE_HEIGHT: {heightValue.Value}");
        }
    }

    private async Task SwitchModeAsync(DeviceMode mode)
    {
        var response = await SendAndReadAsync(WacomCommands.SwitchMode(mode), TimeSpan.FromSeconds(10));
        if (response is null || !WacomResponses.IsAck(response))
        {
            throw new InvalidOperationException($"Switch mode {mode} failed.");
        }

        Console.WriteLine($"Switched to {mode}.");
    }

    private async Task<ushort> GetFilesCountAsync()
    {
        var response = await SendAndReadAsync(WacomCommands.GetFilesCount(), TimeSpan.FromSeconds(10));
        if (response is null || !WacomResponses.TryParseFileCount(response, out var count))
        {
            throw new InvalidOperationException("Could not read file count.");
        }

        return count;
    }

    private async Task<WritingPad.Core.Protocol.FileInfo> GetFileInfoAsync()
    {
        var response = await SendAndReadAsync(WacomCommands.GetFileInfo(), TimeSpan.FromSeconds(10));
        if (response is null || !WacomResponses.TryParseFileInfo(response, out var info))
        {
            throw new InvalidOperationException("Could not read file info.");
        }

        return info;
    }

    private async Task<byte[]?> DownloadOldestFileAsync(uint expectedSize)
    {
        lock (_fileLock)
        {
            _fileBuffer.SetLength(0);
        }

        DrainNotifications();
        var start = await SendAndReadAsync(WacomCommands.DownloadOldestFile(), TimeSpan.FromSeconds(10));
        if (start is null || !WacomResponses.TryParseUploadStarted(start))
        {
            Console.WriteLine("Download did not start.");
            return null;
        }

        Console.WriteLine("Download started.");
        var deadline = DateTime.UtcNow + TimeSpan.FromMinutes(2);
        while (DateTime.UtcNow < deadline)
        {
            var remaining = deadline - DateTime.UtcNow;
            var frame = await ReadNextFrameAsync(remaining);
            if (frame is null)
            {
                break;
            }

            Console.WriteLine($"RX command: {Convert.ToHexString(frame)}");
            if (WacomResponses.TryParseUploadEnded(frame, out var ended))
            {
                await Task.Delay(500);
                byte[] raw;
                lock (_fileLock)
                {
                    raw = _fileBuffer.ToArray();
                }

                Console.WriteLine($"Received {raw.Length} bytes (expected {expectedSize}).");
                if (raw.Length != expectedSize)
                {
                    Console.WriteLine("Received size does not match the pad file info.");
                    return null;
                }

                var crc = Crc32.Compute(raw);
                Console.WriteLine($"CRC32: 0x{crc:X8} (pad: 0x{ended.Crc32:X8})");
                if (crc != ended.Crc32)
                {
                    Console.WriteLine("CRC32 mismatch.");
                    return null;
                }

                return raw;
            }

            if (WacomResponses.TryGetNackCode(frame, out var nackCode))
            {
                Console.WriteLine($"Download NACK: {nackCode}.");
                return null;
            }
        }

        Console.WriteLine("Download timed out.");
        return null;
    }

    private async Task<byte[]?> SendAndReadAsync(byte[] frame, TimeSpan timeout)
    {
        DrainNotifications();
        Console.WriteLine($"TX: {Convert.ToHexString(frame)}");
        await WriteAsync(frame);
        var response = await ReadNextFrameAsync(timeout);
        if (response is not null)
        {
            Console.WriteLine($"RX: {Convert.ToHexString(response)}");
        }

        return response;
    }

    private async Task<byte[]?> ReadFramesAsync(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        byte[]? last = null;
        while (DateTime.UtcNow < deadline)
        {
            var frame = await ReadNextFrameAsync(deadline - DateTime.UtcNow);
            if (frame is null)
            {
                break;
            }

            last = frame;
            Console.WriteLine($"RX: {Convert.ToHexString(frame)}");
            if (WacomResponses.IsAck(frame))
            {
                return frame;
            }

            if (WacomResponses.TryGetNackCode(frame, out var nackCode))
            {
                Console.WriteLine($"NACK code: {nackCode}.");
                return frame;
            }

            if (frame is [0xE4, 0x01, 0x00] or [0xE4, 0x01, 0x01])
            {
                return frame;
            }
        }

        return last;
    }

    private async Task<byte[]?> ReadNextFrameAsync(TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        try
        {
            return await _notifications.Reader.ReadAsync(cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private void DrainNotifications()
    {
        while (_notifications.Reader.TryRead(out _))
        {
        }
    }

    private async Task WriteAsync(byte[] frame)
    {
        var buffer = CryptographicBuffer.CreateFromByteArray(frame);
        var status = await _writeCharacteristic!.WriteValueAsync(buffer);
        if (status != GattCommunicationStatus.Success)
        {
            throw new InvalidOperationException($"Write failed: {status}.");
        }
    }

    private void OnNotification(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        CryptographicBuffer.CopyToByteArray(args.CharacteristicValue, out var data);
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
        return ValueTask.CompletedTask;
    }

    private readonly record struct FoundAdvertisement(
        WacomAdvertisementMatch Match,
        BluetoothAddressType AddressType);
}
