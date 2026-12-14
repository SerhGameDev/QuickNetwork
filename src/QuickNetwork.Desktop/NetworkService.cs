using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace QuickNetwork.Desktop;

public sealed class SettingsStore
{
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickNetwork");
    public static string FilePath => Path.Combine(Folder, "settings.json");
    public Settings Load()
    {
        try { var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Wire.Json) ?? new(); s.Validate(); return s; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    public void Save(Settings s)
    {
        s.Validate(); Directory.CreateDirectory(Folder);
        var temp = FilePath + ".tmp"; File.WriteAllText(temp, Wire.Serialize(s)); File.Move(temp, FilePath, true);
    }
}
public sealed class NetworkService : IDisposable
{
    private readonly object gate = new();
    private readonly SpeedCalculator speed = new();
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 16384 };
    private readonly CancellationTokenSource stop = new();
    private Status status = new();
    private string? privateIp;
    private DateTimeOffset nextGeo;
    private bool refreshing;
    private int failures;
    private Task? loop;
    private NetworkInterface? selectedAdapter;
    private DateTimeOffset adapterExpires;
    public Settings Settings { get; set; }
    public string AdapterName { get; private set; } = "Не определён";
    public event Action? Changed;
    public NetworkService(Settings settings) => Settings = settings;
    public Status Snapshot { get { lock (gate) return status.Redacted(); } }
    public void Start() { NetworkChange.NetworkAddressChanged += NetworkChanged; loop = Run(); }
    private void NetworkChanged(object? sender, EventArgs args)
    {
        lock (gate) { status = status with { DataState = privateIp is null ? "unavailable" : "stale", ConnectionState = "unknown" }; nextGeo = DateTimeOffset.UtcNow.AddSeconds(5) > nextGeo ? DateTimeOffset.UtcNow.AddSeconds(5) : nextGeo; speed.Reset(); adapterExpires = default; }
        Changed?.Invoke();
    }
    public void SetVisibility(bool visible) { lock (gate) status = status with { IpVisible = visible, PublicIp = visible ? privateIp : null }; Changed?.Invoke(); }
    public object? ExplicitIp() { lock (gate) return status.DataState == "fresh" && privateIp is not null ? new { publicIp = privateIp, lastUpdatedUtc = status.LastUpdatedUtc } : null; }
    public void ApplySettings()
    {
        lock (gate)
        {
            speed.Reset();
            adapterExpires = default;
            if (!Settings.GeoEnabled) { privateIp = null; status = status with { PublicIp = null, CountryCode = null, CountryName = null, LastUpdatedUtc = null, DataState = "unavailable", ConnectionState = "unknown" }; }
        }
        Changed?.Invoke();
    }
    public void Refresh()
    {
        lock (gate)
        {
            if (!Settings.GeoEnabled || refreshing || DateTimeOffset.UtcNow < nextGeo) return;
            refreshing = true; nextGeo = DateTimeOffset.UtcNow.AddSeconds(60);
            status = status with { DataState = privateIp is null ? "unavailable" : "stale" };
        }
        _ = RefreshAsync();
    }
    private async Task RefreshAsync()
    {
        try
        {
            using var response = await http.GetAsync("https://ipwho.is/?fields=success,ip,country_code,country", stop.Token);
            if ((int)response.StatusCode == 429)
            {
                var until = response.Headers.RetryAfter?.Date ?? DateTimeOffset.UtcNow.Add(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromDays(1));
                lock (gate) nextGeo = until > nextGeo ? until : nextGeo;
            }
            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(stop.Token));
            var root = doc.RootElement;
            if (!root.GetProperty("success").GetBoolean() || !IPAddress.TryParse(root.GetProperty("ip").GetString(), out var ip)) throw new InvalidDataException();
            var code = root.GetProperty("country_code").GetString();
            if (code is null || code.Length != 2 || !code.All(c => c is >= 'A' and <= 'Z')) throw new InvalidDataException();
            string country;
            try { country = new RegionInfo(code).DisplayName; } catch (ArgumentException) { country = code; }
            lock (gate)
            {
                if (!Settings.GeoEnabled) return;
                privateIp = ip.ToString(); failures = 0;
                status = status with { PublicIp = status.IpVisible ? privateIp : null, CountryCode = code, CountryName = country, LastUpdatedUtc = DateTimeOffset.UtcNow, DataState = "fresh", ConnectionState = "connected" };
                // Manual requests remain possible after 60s; periodic refresh is scheduled separately.
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException)
        {
            lock (gate)
            {
                failures = Math.Min(8, failures + 1);
                var retry = DateTimeOffset.UtcNow.AddSeconds(Math.Min(3600, 60 * Math.Pow(2, failures - 1)));
                if (retry > nextGeo) nextGeo = retry;
                status = status with { DataState = privateIp is null ? "unavailable" : "stale", ConnectionState = "unknown" };
            }
        }
        finally { lock (gate) refreshing = false; Changed?.Invoke(); }
    }
    private async Task Run()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                lock (gate)
                {
                    if (DateTimeOffset.UtcNow >= adapterExpires) { selectedAdapter = SelectAdapter(); adapterExpires = DateTimeOffset.UtcNow.AddSeconds(5); }
                    var adapter = selectedAdapter; AdapterName = adapter?.Name ?? "Нет подходящего адаптера";
                    if (adapter is null) { speed.Reset(); status = status with { DownBytesPerSecond = null, UpBytesPerSecond = null, ConnectionState = "disconnected", DataState = privateIp is null ? "unavailable" : "stale" }; }
                    else
                    {
                        var counters = adapter.GetIPStatistics();
                        var rates = speed.Sample(adapter.Id, counters.BytesReceived, counters.BytesSent, (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency, Math.Max(15, Settings.Interval * 3));
                        status = status with { DownBytesPerSecond = rates.Down, UpBytesPerSecond = rates.Up };
                    }
                    if (status.LastUpdatedUtc is { } updated && DateTimeOffset.UtcNow - updated > TimeSpan.FromMinutes(Settings.GeoMinutes + 1)) status = status with { DataState = "stale" };
                    if (status.LastUpdatedUtc is { } age && DateTimeOffset.UtcNow - age > TimeSpan.FromHours(1)) { privateIp = null; status = status with { PublicIp = null, CountryCode = null, CountryName = null, DataState = "unavailable" }; }
                }
                if (Snapshot.LastUpdatedUtc is not { } last || DateTimeOffset.UtcNow - last >= TimeSpan.FromMinutes(Settings.GeoMinutes) || Snapshot.DataState != "fresh") Refresh();
                Changed?.Invoke();
                await Task.Delay(TimeSpan.FromSeconds(Settings.Interval), stop.Token);
            }
            catch (OperationCanceledException) { break; }
            catch (NetworkInformationException) { lock (gate) { speed.Reset(); status = status with { DownBytesPerSecond = null, UpBytesPerSecond = null }; } await Task.Delay(1000); }
        }
    }
    public static NetworkInterface[] Adapters() => NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback).ToArray();
    private NetworkInterface? SelectAdapter()
    {
        var all = Adapters().Where(n => n.OperationalStatus == OperationalStatus.Up).ToArray();
        if (Settings.AdapterMode != "Auto") return all.FirstOrDefault(n => n.Id == Settings.AdapterId && (Settings.AdapterMode != "Physical" || n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211));
        // Windows route selection includes route and interface metrics. No traffic is sent to these destinations.
        foreach (var address in new[] { "1.1.1.1", "2606:4700:4700::1111" })
        {
            var ip = IPAddress.Parse(address); var socket = new byte[28]; var bytes = ip.GetAddressBytes();
            socket[0] = (byte)(bytes.Length == 4 ? 2 : 23); Array.Copy(bytes, 0, socket, bytes.Length == 4 ? 4 : 8, bytes.Length);
            if (GetBestInterfaceEx(socket, out var index) != 0) continue;
            foreach (var adapter in all)
            {
                try { var p = adapter.GetIPProperties(); if ((bytes.Length == 4 ? p.GetIPv4Properties()?.Index : p.GetIPv6Properties()?.Index) == index) return adapter; } catch (NetworkInformationException) { }
            }
        }
        return null;
    }
    [DllImport("iphlpapi.dll")] private static extern uint GetBestInterfaceEx(byte[] address, out uint index);
    public void Dispose() { NetworkChange.NetworkAddressChanged -= NetworkChanged; stop.Cancel(); http.Dispose(); }
}
