using System.Globalization;
using System.Net;
using System.Text.Json;

namespace QuickNetwork.Core;

public record Status(int ProtocolVersion = 1, bool IpVisible = false, string? PublicIp = null,
    string? CountryCode = null, string? CountryName = null, double? DownBytesPerSecond = null,
    double? UpBytesPerSecond = null, DateTimeOffset? LastUpdatedUtc = null,
    string ConnectionState = "unknown", string DataState = "unavailable")
{
    public Status Redacted() => this with { PublicIp = IpVisible && IPAddress.TryParse(PublicIp, out _) ? PublicIp : null };
}
public sealed class Settings
{
    public int SchemaVersion { get; set; } = 1;
    public string Mode { get; set; } = "Tray only";
    public bool Bits { get; set; }
    public double Interval { get; set; } = 1;
    public bool GeoEnabled { get; set; } = true;
    public int GeoMinutes { get; set; } = 5;
    public string AdapterMode { get; set; } = "Auto";
    public string? AdapterId { get; set; }
    public string Theme { get; set; } = "Auto";
    public double FontSize { get; set; } = 14;
    public bool ShowCountry { get; set; } = true;
    public bool ShowIp { get; set; } = true;
    public bool ShowDown { get; set; } = true;
    public bool ShowUp { get; set; } = true;
    public bool CountryFirst { get; set; } = true;
    public double OffsetX { get; set; } = 12;
    public double OffsetY { get; set; } = 12;
    public string Anchor { get; set; } = "Right";
    public bool Hotkeys { get; set; } = true;
    public uint VisibilityKey { get; set; } = 0x49;
    public uint SettingsKey { get; set; } = 0x4E;
    public void Validate()
    {
        Interval = double.IsFinite(Interval) ? Math.Clamp(Interval, .5, 5) : 1;
        FontSize = double.IsFinite(FontSize) ? Math.Clamp(FontSize, 10, 28) : 14;
        OffsetX = double.IsFinite(OffsetX) ? Math.Clamp(OffsetX, 0, 1000) : 12;
        OffsetY = double.IsFinite(OffsetY) ? Math.Clamp(OffsetY, 0, 1000) : 12;
        GeoMinutes = Math.Clamp(GeoMinutes, 5, 1440);
        if (Mode is not ("Tray only" or "Compact" or "Expanded")) Mode = "Tray only";
        if (AdapterMode is not ("Auto" or "Physical" or "Manual")) AdapterMode = "Auto";
        if (Theme is not ("Auto" or "Light" or "Dark")) Theme = "Auto";
        if (VisibilityKey is < 0x41 or > 0x5A) VisibilityKey = 0x49;
        if (SettingsKey is < 0x41 or > 0x5A) SettingsKey = 0x4E;
    }
}
public static class Wire
{
    public const string PipeName = "QuickNetwork.IPC.v1";
    public const int Limit = 16 * 1024;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth = 8 };
    public static string Serialize(object value) => JsonSerializer.Serialize(value, Json);
    public static async Task<string> ReadLine(Stream stream, CancellationToken token)
    {
        using var buffer = new MemoryStream(); var single = new byte[1];
        while (await stream.ReadAsync(single, token) != 0)
        {
            if (single[0] == 10) return new System.Text.UTF8Encoding(false, true).GetString(buffer.ToArray()).TrimEnd('\r');
            if (buffer.Length >= Limit) throw new InvalidDataException("Message too large");
            buffer.WriteByte(single[0]);
        }
        throw new EndOfStreamException();
    }
    public static Task WriteLine(Stream stream, string value, CancellationToken token) =>
        stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(value + "\n"), token).AsTask();
}
public sealed class SpeedCalculator
{
    private (string Id, long Down, long Up, double Time)? previous;
    public void Reset() => previous = null;
    public (double? Down, double? Up) Sample(string id, long down, long up, double seconds, double maxGap = 15)
    {
        var old = previous; previous = (id, down, up, seconds);
        if (old is not { } p || p.Id != id || down < p.Down || up < p.Up || seconds <= p.Time || seconds - p.Time > maxGap) return (null, null);
        return ((down - p.Down) / (seconds - p.Time), (up - p.Up) / (seconds - p.Time));
    }
}
public static class Display
{
    public static string Rate(double? number, bool bits = false)
    {
        if (number is not { } n || !double.IsFinite(n) || n < 0) return "—";
        if (bits) n *= 8;
        string[] units = bits ? ["бит/с", "кбит/с", "Мбит/с", "Гбит/с"] : ["Б/с", "КБ/с", "МБ/с", "ГБ/с"];
        var i = 0; while (n >= 1000 && i < 3) { n /= 1000; i++; }
        return n.ToString(i == 0 ? "0" : "0.0", CultureInfo.GetCultureInfo("ru-RU")) + " " + units[i];
    }
    public static string Ip(Status status) => status.IpVisible ? status.Redacted().PublicIp ?? "—" : "IP скрыт";
}
