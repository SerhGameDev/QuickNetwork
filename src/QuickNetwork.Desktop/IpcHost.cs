using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace QuickNetwork.Desktop;
public sealed class IpcHost : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly NetworkService service;
    private readonly Action openSettings;
    public IpcHost(NetworkService service, Action openSettings) { this.service = service; this.openSettings = openSettings; }
    public Task Run() => Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Listen()));
    private async Task Listen()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = CreateLocalPipe();
                await pipe.WaitForConnectionAsync(stop.Token);
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); deadline.CancelAfter(3000);
                var request = await Wire.ReadLine(pipe, deadline.Token);
                var response = await System.Windows.Application.Current.Dispatcher.InvokeAsync(() => Handle(request));
                await Wire.WriteLine(pipe, response, deadline.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) when (e is IOException or JsonException or System.Text.DecoderFallbackException or System.ComponentModel.Win32Exception) { if (!stop.IsCancellationRequested) await Task.Delay(100, stop.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); }
        }
    }
    private string Handle(string request)
    {
        string? id = null;
        string Error(string code) => Wire.Serialize(new { version = 1, id, ok = false, error = new { code, message = code } });
        string Ok(object result) => Wire.Serialize(new { version = 1, id, ok = true, result });
        try
        {
            using var doc = JsonDocument.Parse(request, new() { MaxDepth = 8 }); var root = doc.RootElement;
            id = root.GetProperty("id").GetString();
            if (id is null || id.Length is 0 or > 64) { id = null; return Error("BAD_REQUEST"); }
            if (root.GetProperty("version").GetInt32() != 1) return Error("UNSUPPORTED_VERSION");
            var method = root.GetProperty("method").GetString(); var p = root.GetProperty("params");
            if (p.ValueKind != JsonValueKind.Object) return Error("BAD_REQUEST");
            if (root.EnumerateObject().Count() != 4) return Error("BAD_REQUEST");
            if (method == "setIpVisibility")
            {
                if (p.EnumerateObject().Count() != 1 || !p.TryGetProperty("visible", out var visible) || visible.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return Error("BAD_REQUEST");
                service.SetVisibility(visible.GetBoolean()); return Ok(service.Snapshot);
            }
            if (p.EnumerateObject().Any()) return Error("BAD_REQUEST");
            switch (method)
            {
                case "getStatus": return Ok(service.Snapshot);
                case "refresh": service.Refresh(); return Ok(service.Snapshot);
                case "getPublicIp": var ip = service.ExplicitIp(); return ip is null ? Error("NOT_AVAILABLE") : Ok(ip);
                case "openSettings": openSettings(); return Ok(new { opened = true });
                default: return Error("UNKNOWN_METHOD");
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { return Error("BAD_REQUEST"); }
    }
    private static NamedPipeServerStream CreateLocalPipe()
    {
        var sid = WindowsIdentity.GetCurrent().User!.Value;
        // Explicit owner-only ACL plus PIPE_REJECT_REMOTE_CLIENTS; no NETWORK access even with same credentials.
        if (!ConvertStringSecurityDescriptorToSecurityDescriptor($"D:P(A;;GA;;;{sid})", 1, out var sd, out _)) throw new System.ComponentModel.Win32Exception();
        try
        {
            var attributes = new SecurityAttributes { Length = Marshal.SizeOf<SecurityAttributes>(), Descriptor = sd };
            var handle = CreateNamedPipe(@"\\.\pipe\" + Wire.PipeName, 0x40000003, 0x8, 4, Wire.Limit, Wire.Limit, 3000, ref attributes);
            if (handle.IsInvalid) throw new System.ComponentModel.Win32Exception();
            return new NamedPipeServerStream(PipeDirection.InOut, true, false, handle);
        }
        finally { LocalFree(sd); }
    }
    [StructLayout(LayoutKind.Sequential)] private struct SecurityAttributes { public int Length; public IntPtr Descriptor; public int Inherit; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern SafePipeHandle CreateNamedPipe(string name, uint open, uint mode, int instances, int output, int input, int timeout, ref SecurityAttributes attributes);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(string text, int revision, out IntPtr descriptor, out uint size);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);
    public void Dispose() => stop.Cancel();
}
