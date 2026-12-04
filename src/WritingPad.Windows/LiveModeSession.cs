using System.Security.Cryptography;
using System.Threading.Channels;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Security.Cryptography;
using WritingPad.Core.Connectivity;
using WritingPad.Core.Devices;
using WritingPad.Core.Protocol;
using WritingPad.Core.Recorded;

namespace WritingPad_Windows;

internal sealed class LiveModeSession : IAsyncDisposable
{
    private static readonly Guid CommandServiceUuid = Guid.Parse("6e400001-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid CommandWriteUuid = Guid.Parse("6e400002-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid CommandNotifyUuid = Guid.Parse("6e400003-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid RealtimeServiceUuid = Guid.Parse("00001523-1212-efde-1523-785feabcd123");
    private static readonly Guid RealtimeNotifyUuid = Guid.Parse("00001524-1212-efde-1523-785feabcd123");
    private static readonly Guid RealtimeIndicateUuid = Guid.Parse("00001525-1212-efde-1523-785feabcd123");

    private readonly Channel<byte[]> _commandNotifications = Channel.CreateUnbounded<byte[]>();
    private readonly object _decodeLock = new();
    private readonly RealTimePointDecoder _decoder = new(firmwareComplianceLevel: 2);
    private BluetoothLEDevice? _device;
    private GattCharacteristic? _writeCharacteristic;
    private GattCharacteristic? _commandNotifyCharacteristic;
    private GattCharacteristic? _realtimeNotifyCharacteristic;
    private GattCharacteristic? _realtimeIndicateCharacteristic;
    private bool _stopping;

    public event Action<RecordedPoint>? PointReceived;
    public event Action<string>? StatusChanged;
    public event Action<ConnectionStatus>? StateChanged;
    public event Action? Disconnected;

    public Task StartAsync(ulong address, CancellationToken cancellationToken = default)
    {
        return StartAsync(address, TimeSpan.FromSeconds(60), cancellationToken);
    }

    public async Task StartAsync(
        ulong address,
        TimeSpan advertisementTimeout,
        CancellationToken cancellationToken = default)
    {
        StateChanged?.Invoke(ConnectionStatus.Scanning);
        Status("Waiting for the pad to advertise...");
        var addressType = await WaitForAdvertisementAsync(address, advertisementTimeout, cancellationToken);
        StateChanged?.Invoke(ConnectionStatus.Connecting);
        Status("Connecting...");
        _device = await BluetoothLEDevice.FromBluetoothAddressAsync(address, addressType);
        if (_device is null)
        {
            throw new InvalidOperationException($"Could not create BluetoothLEDevice for {address:X12}.");
        }

        _device.ConnectionStatusChanged += OnDeviceConnectionStatusChanged;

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
            throw new InvalidOperationException($"Service discovery failed: {services?.Status}.");
        }

        var commandService = services.Services.FirstOrDefault(service => service.Uuid == CommandServiceUuid)
            ?? throw new InvalidOperationException("Command service not found.");
        var commandCharacteristics = await commandService.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
        _writeCharacteristic = commandCharacteristics.Characteristics.FirstOrDefault(c => c.Uuid == CommandWriteUuid);
        _commandNotifyCharacteristic = commandCharacteristics.Characteristics.FirstOrDefault(c => c.Uuid == CommandNotifyUuid);
        if (_writeCharacteristic is null || _commandNotifyCharacteristic is null)
        {
            throw new InvalidOperationException("Command characteristics not found.");
        }

        _commandNotifyCharacteristic.ValueChanged += OnCommandNotification;
        await EnableNotificationsAsync(_commandNotifyCharacteristic, GattClientCharacteristicConfigurationDescriptorValue.Notify);

        StateChanged?.Invoke(ConnectionStatus.Authorizing);
        await AuthorizeAsync();
        StateChanged?.Invoke(ConnectionStatus.Connected);
        await EnableRealtimeAsync();

        Status("Switching to real-time mode...");
        var switchResponse = await RequestAsync(WacomCommands.SwitchMode(DeviceMode.Realtime), TimeSpan.FromSeconds(10), cancellationToken);
        if (switchResponse is null || !WacomResponses.IsAck(switchResponse))
        {
            throw new InvalidOperationException("Failed to switch the pad to real-time mode.");
        }

        _decoder.Reset(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        StateChanged?.Invoke(ConnectionStatus.Live);
        Status("Live mode active.");
    }

    public async Task StopAsync(bool updateStatus = true)
    {
        _stopping = true;
        try
        {
            if (_writeCharacteristic is not null
                && _device?.ConnectionStatus == BluetoothConnectionStatus.Connected)
            {
                Status("Returning pad to ready mode...");
                await RequestAsync(WacomCommands.SwitchMode(DeviceMode.Ready), TimeSpan.FromSeconds(5), CancellationToken.None);
            }
        }
        catch
        {
        }

        if (_commandNotifyCharacteristic is not null)
        {
            _commandNotifyCharacteristic.ValueChanged -= OnCommandNotification;
        }

        if (_realtimeNotifyCharacteristic is not null)
        {
            _realtimeNotifyCharacteristic.ValueChanged -= OnRealtimeNotification;
        }

        if (_realtimeIndicateCharacteristic is not null)
        {
            _realtimeIndicateCharacteristic.ValueChanged -= OnRealtimeNotification;
        }

        if (_device is not null)
        {
            _device.ConnectionStatusChanged -= OnDeviceConnectionStatusChanged;
        }

        _device?.Dispose();
        _device = null;
        if (updateStatus)
        {
            StateChanged?.Invoke(ConnectionStatus.NotConnected);
            Status("Live mode stopped.");
        }

        _stopping = false;
    }

    private void OnDeviceConnectionStatusChanged(BluetoothLEDevice sender, object args)
    {
        if (_stopping || sender.ConnectionStatus != BluetoothConnectionStatus.Disconnected)
        {
            return;
        }

        StateChanged?.Invoke(
            ConnectionStatus.Failed(ConnectionFailureReason.PadDisconnected, hasUnsavedData: true));
        Status("Slate disconnected. Live points retained; save as page.");
        Disconnected?.Invoke();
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

                WacomAdvertisementMatch match;
                if (WacomAdvertisement.TryMatch(fullData, out match))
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
            throw new TimeoutException("The pad is not advertising. Wake it and try again.");
        }

        return await completion.Task;
    }

    private async Task AuthorizeAsync()
    {
        var appId = LoadOrCreateAppId();
        Status("Checking authorization...");
        var check = await RequestAsync(WacomCommands.CheckAuthorization(appId), TimeSpan.FromSeconds(5), CancellationToken.None);
        if (check is not null && WacomResponses.IsAck(check))
        {
            return;
        }

        Status("Press the Slate button to confirm authorization...");
        Console.Beep(1200, 250);
        Console.Beep(1200, 250);
        var authorize = await RequestAsync(WacomCommands.Authorize(appId), TimeSpan.FromSeconds(60), CancellationToken.None);
        if (authorize is not [0xE4, 0x01, 0x00])
        {
            throw new InvalidOperationException("Authorization was not confirmed. Press the pad button and try again.");
        }
    }

    private async Task EnableRealtimeAsync()
    {
        var services = await _device!.GetGattServicesAsync(BluetoothCacheMode.Uncached);
        var realtimeService = services.Services.FirstOrDefault(service => service.Uuid == RealtimeServiceUuid)
            ?? throw new InvalidOperationException("Real-time service not found.");
        var characteristics = await realtimeService.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
        _realtimeNotifyCharacteristic = characteristics.Characteristics.FirstOrDefault(c => c.Uuid == RealtimeNotifyUuid);
        _realtimeIndicateCharacteristic = characteristics.Characteristics.FirstOrDefault(c => c.Uuid == RealtimeIndicateUuid);
        if (_realtimeNotifyCharacteristic is null || _realtimeIndicateCharacteristic is null)
        {
            throw new InvalidOperationException("Real-time characteristics not found.");
        }

        _realtimeNotifyCharacteristic.ValueChanged += OnRealtimeNotification;
        _realtimeIndicateCharacteristic.ValueChanged += OnRealtimeNotification;
        await EnableNotificationsAsync(_realtimeNotifyCharacteristic, GattClientCharacteristicConfigurationDescriptorValue.Notify);
        await EnableNotificationsAsync(_realtimeIndicateCharacteristic, GattClientCharacteristicConfigurationDescriptorValue.Indicate);
    }

    private async Task EnableNotificationsAsync(
        GattCharacteristic characteristic,
        GattClientCharacteristicConfigurationDescriptorValue value)
    {
        var status = await characteristic.WriteClientCharacteristicConfigurationDescriptorAsync(value);
        if (status != GattCommunicationStatus.Success)
        {
            throw new InvalidOperationException($"Enabling {value} for {characteristic.Uuid} failed: {status}.");
        }
    }

    private async Task<byte[]?> RequestAsync(byte[] frame, TimeSpan timeout, CancellationToken cancellationToken)
    {
        DrainCommandNotifications();
        var buffer = CryptographicBuffer.CreateFromByteArray(frame);
        var writeStatus = await _writeCharacteristic!.WriteValueAsync(buffer);
        if (writeStatus != GattCommunicationStatus.Success)
        {
            throw new InvalidOperationException($"Write failed: {writeStatus}.");
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            return await _commandNotifications.Reader.ReadAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private void OnCommandNotification(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        CryptographicBuffer.CopyToByteArray(args.CharacteristicValue, out var data);
        _commandNotifications.Writer.TryWrite(data);
    }

    private void OnRealtimeNotification(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        CryptographicBuffer.CopyToByteArray(args.CharacteristicValue, out var data);
        var points = new List<RecordedPoint>();
        lock (_decodeLock)
        {
            _decoder.Process(data, points);
        }

        foreach (var point in points)
        {
            PointReceived?.Invoke(point);
        }
    }

    private void DrainCommandNotifications()
    {
        while (_commandNotifications.Reader.TryRead(out _))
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

    public async ValueTask DisposeAsync()
    {
        await StopAsync(updateStatus: false);
    }
}



