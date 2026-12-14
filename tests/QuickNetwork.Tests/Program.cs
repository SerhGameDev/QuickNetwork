using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using QuickNetwork.Core;

var count = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); count++; }
var speed = new SpeedCalculator();
Check(speed.Sample("a", 100, 200, 1) == (null, null), "first sample unavailable");
Check(speed.Sample("a", 1100, 400, 2) == (1000d, 200d), "counter deltas / monotonic time");
Check(speed.Sample("a", 1100, 400, 3) == (0d, 0d), "real zero traffic");
Check(speed.Sample("b", 90000, 90000, 4) == (null, null), "adapter change resets baseline");
Check(speed.Sample("b", 10, 10, 5) == (null, null), "counter reset");
Check(speed.Sample("b", 100, 100, 40) == (null, null), "sleep gap resets baseline");
Check(speed.Sample("b", 110, 110, 40) == (null, null), "zero elapsed time");
Check(Display.Rate(null) == "—" && Display.Rate(-1) == "—" && Display.Rate(double.NaN) == "—", "invalid rates are unavailable");
Check(Display.Rate(0) == "0 Б/с", "zero format");
Check(Display.Rate(125000, true) == "1,0 Мбит/с", "bits conversion");
Check(Display.Rate(1000000000) == "1,0 ГБ/с", "decimal units");
var hidden = new Status(PublicIp: "203.0.113.24");
Check(hidden.Redacted().PublicIp == null && Display.Ip(hidden) == "IP скрыт", "defensive hidden-IP redaction");
Check(new Status(IpVisible: true, PublicIp: "not an ip").Redacted().PublicIp == null, "invalid public address");
Check(new Status(IpVisible: true, PublicIp: "2001:db8::1").Redacted().PublicIp == "2001:db8::1", "IPv6 preserved");
var json = Wire.Serialize(hidden.Redacted());
Check(json.Contains("\"publicIp\":null") && json.Contains("\"protocolVersion\":1") && !json.Contains("203.0.113"), "canonical camelCase and null");
var config = new Settings { Interval = double.NaN, FontSize = double.PositiveInfinity, GeoMinutes = -1 }; config.Validate();
Check(config.Interval == 1 && config.FontSize == 14 && config.GeoMinutes == 5, "settings validation");
Check(!Wire.Serialize(config).Contains("publicIp", StringComparison.OrdinalIgnoreCase), "settings contain no address");
Check(await Wire.ReadLine(new MemoryStream(Encoding.UTF8.GetBytes("{}\r\n")), default) == "{}", "CRLF transport");
try { await Wire.ReadLine(new MemoryStream(new byte[Wire.Limit + 1]), default); Check(false, "oversize"); } catch (InvalidDataException) { Check(true, "oversize rejected before unbounded allocation"); }
try { await Wire.ReadLine(new MemoryStream([0xff, 10]), default); Check(false, "UTF8"); } catch (DecoderFallbackException) { Check(true, "invalid UTF8 rejected"); }

if (args.Contains("--integration"))
{
    var client = new IpcClient();
    await client.Call("setIpVisibility", new { visible = false });
    var status = await client.GetStatus();
    Check(!status.IpVisible && status.PublicIp is null, "live server hidden status");
    var response = await client.Call("refresh");
    Check(response.GetProperty("publicIp").ValueKind == JsonValueKind.Null, "refresh cannot disclose hidden IP");
    foreach (var (request, code) in new[] {
        ("{\"version\":2,\"id\":\"t\",\"method\":\"getStatus\",\"params\":{}}", "UNSUPPORTED_VERSION"),
        ("{\"version\":1,\"id\":\"t\",\"method\":\"startSpeedTest\",\"params\":{}}", "UNKNOWN_METHOD"),
        ("{\"version\":1,\"id\":\"t\",\"method\":\"setIpVisibility\",\"params\":{\"visible\":\"true\"}}", "BAD_REQUEST"),
        ("{broken", "BAD_REQUEST") })
    {
        using var pipe = new NamedPipeClientStream(".", Wire.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var timeout = new CancellationTokenSource(3000); await pipe.ConnectAsync(timeout.Token);
        await Wire.WriteLine(pipe, request, timeout.Token);
        using var doc = JsonDocument.Parse(await Wire.ReadLine(pipe, timeout.Token));
        Check(doc.RootElement.GetProperty("error").GetProperty("code").GetString() == code, "live IPC " + code);
    }
    Console.WriteLine("Live data state: " + status.DataState + "; address omitted from test output.");
}
else
{
    async Task FakeReply(Func<string, string> reply, Func<IpcClient, Task> test)
    {
        using var server = new NamedPipeServerStream(Wire.PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var timeout = new CancellationTokenSource(4000);
        var host = Task.Run(async () => { await server.WaitForConnectionAsync(timeout.Token); var req = await Wire.ReadLine(server, timeout.Token); await Wire.WriteLine(server, reply(req), timeout.Token); });
        await test(new()); await host;
    }
    await FakeReply(req => { using var d = JsonDocument.Parse(req); return Wire.Serialize(new { version = 1, id = d.RootElement.GetProperty("id").GetString(), ok = true, result = hidden }); }, async c => Check((await c.GetStatus()).PublicIp is null, "client suppresses malicious hidden response"));
    await FakeReply(_ => "{\"version\":1,\"id\":\"wrong\",\"ok\":true,\"result\":{}}", async c => { try { await c.GetStatus(); Check(false, "id"); } catch (InvalidDataException) { Check(true, "correlation mismatch rejected"); } });
    await FakeReply(req => { using var d = JsonDocument.Parse(req); return Wire.Serialize(new { version = 2, id = d.RootElement.GetProperty("id").GetString(), ok = true, result = hidden }); }, async c => { try { await c.GetStatus(); Check(false, "version"); } catch (InvalidDataException) { Check(true, "incompatible response version rejected"); } });
    await FakeReply(_ => "not json", async c => { try { await c.GetStatus(); Check(false, "malformed"); } catch (JsonException) { Check(true, "malformed server reply rejected"); } });
    var started = System.Diagnostics.Stopwatch.StartNew();
    try { await new IpcClient().GetStatus(); Check(false, "absent server"); } catch (OperationCanceledException) { Check(started.Elapsed < TimeSpan.FromSeconds(4), "absent server bounded timeout"); }
}
Console.WriteLine($"PASS: {count} checks");
