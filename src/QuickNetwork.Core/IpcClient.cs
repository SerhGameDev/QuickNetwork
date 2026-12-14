using System.IO.Pipes;
using System.Text.Json;

namespace QuickNetwork.Core;
public sealed class IpcClient
{
    public async Task<JsonElement> Call(string method, object? parameters = null, CancellationToken token = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(2500);
        using var pipe = new NamedPipeClientStream(".", Wire.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(timeout.Token);
        var id = Guid.NewGuid().ToString("N");
        await Wire.WriteLine(pipe, Wire.Serialize(new { version = 1, id, method, @params = parameters ?? new { } }), timeout.Token);
        using var doc = JsonDocument.Parse(await Wire.ReadLine(pipe, timeout.Token), new() { MaxDepth = 8 });
        var root = doc.RootElement;
        if (root.GetProperty("version").GetInt32() != 1 || root.GetProperty("id").GetString() != id) throw new InvalidDataException("Несовместимый ответ IPC");
        if (!root.GetProperty("ok").GetBoolean()) throw new InvalidOperationException(root.GetProperty("error").GetProperty("code").GetString());
        return root.GetProperty("result").Clone();
    }
    public async Task<Status> GetStatus(CancellationToken token = default)
    {
        var status = (await Call("getStatus", token: token)).Deserialize<Status>(Wire.Json) ?? throw new InvalidDataException();
        if (status.ProtocolVersion != 1) throw new InvalidDataException("Несовместимый протокол");
        return status.Redacted();
    }
}
