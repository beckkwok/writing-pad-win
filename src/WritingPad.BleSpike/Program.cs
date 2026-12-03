using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Storage.Streams;
using WritingPad.BleSpike;
using WritingPad.Core.Devices;
using WritingPad.Core.Recorded;

if (args.Length > 0 && args[0].Equals("decode", StringComparison.OrdinalIgnoreCase))
{
    var path = args.Length > 1 ? args[1] : "";
    var page = RecordedFileDecoder.Decode(File.ReadAllBytes(path), 0);
    Console.WriteLine($"points={page.Points.Count} strokes={page.StrokeCount} version=0x{page.FileVersion:X8}");
    Console.WriteLine($"bounds x={page.Points.Min(p => p.X)}..{page.Points.Max(p => p.X)} y={page.Points.Min(p => p.Y)}..{page.Points.Max(p => p.Y)}");
    foreach (var group in page.Points.GroupBy(p => p.Phase))
    {
        Console.WriteLine($"{group.Key}: {group.Count()}");
    }
    foreach (var point in page.Points.Where(p => p.X > 50000 || p.Y > 50000).Take(10))
    {
        Console.WriteLine($"outlier {point}");
    }
    return;
}

if (args.Length > 0 && args[0].Equals("connect", StringComparison.OrdinalIgnoreCase))
{
    var macAddress = args.Length > 1 ? args[1] : "FC0194D94160";
    var addressType = args.Length > 2 && args[2].Equals("random", StringComparison.OrdinalIgnoreCase)
        ? BluetoothAddressType.Random
        : BluetoothAddressType.Public;
    var deleteAfterImport = args.Any(arg => arg.Equals("delete", StringComparison.OrdinalIgnoreCase));
    await ColumbiaConsumerSession.RunAsync(macAddress, addressType, deleteAfterImport);
    return;
}

var scanSeconds = 20;
if (args.Length > 0 && args[0].Equals("scan", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
{
    int.TryParse(args[1], out scanSeconds);
}

Console.WriteLine($"Scanning for BLE advertisements for {scanSeconds} seconds...");
Console.WriteLine("Turn on the Bamboo Slate and keep it near the PC.");
Console.WriteLine();

var watcher = new BluetoothLEAdvertisementWatcher
{
    ScanningMode = BluetoothLEScanningMode.Active
};

watcher.Received += (_, args) =>
{
    var name = string.IsNullOrWhiteSpace(args.Advertisement.LocalName)
        ? "(no name)"
        : args.Advertisement.LocalName;

    if (args.Advertisement.ManufacturerData.Count == 0)
    {
        Console.WriteLine($"{args.BluetoothAddress:X12}  {name}  Type={args.BluetoothAddressType}  RSSI={args.RawSignalStrengthInDBm}");
        return;
    }

    foreach (var manufacturerData in args.Advertisement.ManufacturerData)
    {
        var payload = ReadBuffer(manufacturerData.Data);
        var fullData = new byte[payload.Length + 2];
        fullData[0] = (byte)(manufacturerData.CompanyId & 0xFF);
        fullData[1] = (byte)(manufacturerData.CompanyId >> 8);
        payload.CopyTo(fullData, 2);

        var matched = WacomAdvertisement.TryMatch(fullData, out var match);
        var suffix = matched
            ? $"  WACOM {match.Family}/{match.State}"
            : string.Empty;

        Console.WriteLine(
            $"{args.BluetoothAddress:X12}  {name}  Type={args.BluetoothAddressType}  RSSI={args.RawSignalStrengthInDBm}  " +
            $"Company=0x{manufacturerData.CompanyId:X4}  Data={Convert.ToHexString(fullData)}{suffix}");
    }
};

watcher.Stopped += (_, args) =>
{
    Console.WriteLine($"Watcher stopped: {args.Error}");
};

watcher.Start();
await Task.Delay(TimeSpan.FromSeconds(scanSeconds));
watcher.Stop();

Console.WriteLine("Scan complete.");

static byte[] ReadBuffer(IBuffer buffer)
{
    var bytes = new byte[buffer.Length];
    using var reader = DataReader.FromBuffer(buffer);
    reader.ReadBytes(bytes);
    return bytes;
}
