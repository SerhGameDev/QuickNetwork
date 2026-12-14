using System.Diagnostics;
using System.Net;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using QuickNetwork.Core;

namespace QuickNetworkExtension;
internal sealed partial class NetworkPage : ListPage, IDisposable
{
    private readonly IpcClient client = new();
    private readonly CancellationTokenSource stop = new();
    private readonly SemaphoreSlim busy = new(1, 1);
    private readonly ListItem statusItem = new(new NoOpCommand()) { Title = "Подключение к QuickNetwork…" };
    private int started;
    public NetworkPage() { Id = "quicknetwork.status"; Title = "QuickNetwork"; Name = "Открыть"; }
    public override IListItem[] GetItems()
    {
        if (Interlocked.Exchange(ref started, 1) == 0) _ = Poll();
        return [statusItem, .. Actions()];
    }
    public ListItem[] Actions() =>
    [
        Item("Network Hide IP", "Скрыть IP", () => Execute("setIpVisibility", new { visible = false })),
        Item("Network Show IP", "Показать IP", () => Execute("setIpVisibility", new { visible = true })),
        Item("Network Toggle IP", "Переключить видимость", async () => { var current = await client.GetStatus(stop.Token); await Execute("setIpVisibility", new { visible = !current.IpVisible }); }),
        new ListItem(new CopyCommand(client)) { Title = "Network Copy IP", Subtitle = "Скопировать IP с подтверждением" },
        Item("Network Refresh", "Обновить IP и страну (без Speedtest)", () => Execute("refresh")),
        Item("Network Settings", "Открыть настройки", () => Execute("openSettings")),
        Item("Network Start", "Запустить установленный QuickNetwork", StartDesktop)
    ];
    private ListItem Item(string title, string description, Func<Task> action) => new(new AsyncAction(async () =>
    {
        try { await action(); await Update(); }
        catch { Clear("QuickNetwork недоступен: проверьте запуск и совместимость Desktop"); }
    })) { Title = title, Subtitle = description };
    private async Task Execute(string method, object? args = null)
    {
        if (method == "setIpVisibility") Clear("Обновление видимости…");
        await client.Call(method, args, stop.Token);
    }
    private async Task StartDesktop()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "QuickNetwork", "QuickNetwork.exe");
        if (!File.Exists(path)) { Clear("QuickNetwork не установлен. Установите Desktop из GitHub Releases."); return; }
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path) });
        for (var i = 0; i < 5; i++) { try { await client.GetStatus(stop.Token); return; } catch { await Task.Delay(500, stop.Token); } }
    }
    private async Task Poll()
    {
        try { while (!stop.IsCancellationRequested) { await Update(); await Task.Delay(1000, stop.Token); } }
        catch (OperationCanceledException) { }
    }
    private async Task Update()
    {
        if (!await busy.WaitAsync(0, stop.Token)) return;
        try
        {
            var status = await client.GetStatus(stop.Token);
            statusItem.Title = $"{status.CountryName ?? "Страна неизвестна"} ({status.CountryCode ?? "—"}) · {Display.Ip(status)}";
            statusItem.Subtitle = $"↓ {Display.Rate(status.DownBytesPerSecond)}  ↑ {Display.Rate(status.UpBytesPerSecond)} · {status.ConnectionState} · {status.DataState}";
        }
        catch { Clear("QuickNetwork не запущен или IPC недоступен. Network Start — запуск."); }
        finally { busy.Release(); }
    }
    private void Clear(string message) { statusItem.Title = message; statusItem.Subtitle = "IP скрыт · данные недоступны"; }
    public void Dispose() { stop.Cancel(); Clear("QuickNetwork закрыт"); }
}
internal sealed partial class AsyncAction(Func<Task> action) : InvokableCommand
{
    private int running;
    public override ICommandResult Invoke() { if (Interlocked.Exchange(ref running, 1) == 0) _ = Run(); return CommandResult.KeepOpen(); }
    private async Task Run() { try { await action(); } finally { Interlocked.Exchange(ref running, 0); } }
}
internal sealed partial class CopyCommand(IpcClient client, bool confirmed = false) : InvokableCommand
{
    public override ICommandResult Invoke()
    {
        if (!confirmed) return CommandResult.Confirm(new ConfirmationArgs { Title = "Скопировать публичный IP?", Description = "Адрес попадёт в буфер обмена, доступный другим приложениям. Видимость IP не изменится.", PrimaryCommand = new CopyCommand(client, true) { Name = "Скопировать" }, IsPrimaryCommandCritical = true });
        try
        {
            var result = client.Call("getPublicIp").GetAwaiter().GetResult();
            var ip = result.GetProperty("publicIp").GetString();
            if (!IPAddress.TryParse(ip, out _)) return CommandResult.ShowToast("Свежий IP недоступен");
            ClipboardHelper.SetText(ip!);
            if (ClipboardHelper.GetText() != ip) return CommandResult.ShowToast("Буфер обмена занят: копирование не подтверждено");
            return CommandResult.ShowToast("IP скопирован");
        }
        catch { return CommandResult.ShowToast("Не удалось скопировать: проверьте Desktop и актуальность IP"); }
    }
}
