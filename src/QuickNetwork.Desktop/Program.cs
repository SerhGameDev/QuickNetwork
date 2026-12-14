using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace QuickNetwork.Desktop;
public sealed class Program : Application
{
    private NetworkService service = null!;
    private IpcHost ipc = null!;
    private Forms.NotifyIcon tray = null!;
    private readonly SettingsStore store = new();
    private Window? settingsWindow, details;
    private TextBlock? detailsText;
    private Overlay overlay = null!;
    private HwndSource messages = null!;
    private DispatcherTimer timer = null!;
    private string hotkeyMessage = "";
    [STAThread] public static void Main()
    {
        using var mutex = new Mutex(true, @"Local\QuickNetwork.Desktop." + System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value, out var first);
        if (!first) { try { new IpcClient().Call("openSettings").GetAwaiter().GetResult(); } catch { } return; }
        var app = new Program { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.Run();
    }
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        service = new(store.Load()); overlay = new(service);
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Сведения", null, (_, _) => OpenDetails());
        menu.Items.Add("Показать / скрыть IP", null, (_, _) => service.SetVisibility(!service.Snapshot.IpVisible));
        menu.Items.Add("Копировать IP…", null, (_, _) => CopyIp());
        menu.Items.Add("Обновить IP и страну", null, (_, _) => service.Refresh());
        menu.Items.Add("Настройки", null, (_, _) => OpenSettings());
        menu.Items.Add("Выход", null, (_, _) => Shutdown());
        tray = new() { Icon = System.Drawing.SystemIcons.Information, Text = "QuickNetwork — IP скрыт", ContextMenuStrip = menu, Visible = true };
        tray.MouseClick += (_, args) => { if (args.Button == Forms.MouseButtons.Left) OpenDetails(); };
        messages = new HwndSource(new HwndSourceParameters("QuickNetwork.Messages") { Width = 0, Height = 0, WindowStyle = 0 });
        messages.AddHook(MessageHook); RegisterKeys();
        service.Changed += OnChanged;
        ipc = new(service, OpenSettings); _ = ipc.Run(); service.Start();
        timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; timer.Tick += (_, _) => overlay.UpdatePlacement(); timer.Start();
        if (!File.Exists(SettingsStore.FilePath)) OpenSettings();
    }
    private IntPtr MessageHook(IntPtr hwnd, int message, IntPtr wparam, IntPtr lparam, ref bool handled)
    {
        if (message == 0x312) { if (wparam.ToInt32() == 1) service.SetVisibility(!service.Snapshot.IpVisible); if (wparam.ToInt32() == 2) OpenSettings(); handled = true; }
        if (message == Native.TaskbarCreated) { tray.Visible = false; tray.Visible = true; }
        return IntPtr.Zero;
    }
    private void RegisterKeys()
    {
        Native.UnregisterHotKey(messages.Handle, 1); Native.UnregisterHotKey(messages.Handle, 2); hotkeyMessage = "";
        if (!service.Settings.Hotkeys) return;
        if (!Native.RegisterHotKey(messages.Handle, 1, 0x4007, service.Settings.VisibilityKey)) hotkeyMessage += "Горячая клавиша IP занята. ";
        if (!Native.RegisterHotKey(messages.Handle, 2, 0x4007, service.Settings.SettingsKey)) hotkeyMessage += "Горячая клавиша настроек занята.";
    }
    private void OnChanged()
    {
        if (Dispatcher.HasShutdownStarted) return;
        if (Dispatcher.CheckAccess()) Render(); else Dispatcher.BeginInvoke(Render);
    }
    private string Summary()
    {
        var s = service.Snapshot;
        return $"{s.CountryName ?? "Страна не определена"} ({s.CountryCode ?? "—"})\n{Display.Ip(s)}\n\n↓ {Display.Rate(s.DownBytesPerSecond, service.Settings.Bits)}    ↑ {Display.Rate(s.UpBytesPerSecond, service.Settings.Bits)}\n\nТрафик: {service.AdapterName}\nРежим: {service.Settings.AdapterMode}\nСеть: {s.ConnectionState}\nIP/страна: {s.DataState}\nОбновление: {s.LastUpdatedUtc?.ToLocalTime().ToString("HH:mm:ss") ?? "—"}\n\nСтрана относится к выходу в интернет, а не к вашему местоположению.\nСчётчики включают локальный трафик выбранного адаптера.";
    }
    private void Render()
    {
        if (detailsText is not null) detailsText.Text = Summary();
        tray.Text = "QuickNetwork — " + (service.Snapshot.IpVisible ? "IP показан" : "IP скрыт");
        overlay.Render();
    }
    private void CopyIp()
    {
        if (!service.Snapshot.IpVisible && MessageBox.Show("Скопировать скрытый IP в буфер обмена? Он станет доступен другим приложениям, читающим буфер.", "QuickNetwork", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        var data = service.ExplicitIp();
        if (data is null) { MessageBox.Show("Свежий IP недоступен. Обновите сведения.", "QuickNetwork"); return; }
        using var doc = System.Text.Json.JsonDocument.Parse(Wire.Serialize(data));
        try { Clipboard.SetText(doc.RootElement.GetProperty("publicIp").GetString()!); } catch (System.Runtime.InteropServices.COMException) { MessageBox.Show("Буфер обмена занят.", "QuickNetwork"); }
    }
    private static Button Button(string text, Action action)
    {
        var b = new Button { Content = text, Margin = new Thickness(0, 5, 0, 0), Padding = new Thickness(10, 6, 10, 6), HorizontalAlignment = HorizontalAlignment.Stretch };
        b.Click += (_, _) => action(); return b;
    }
    private static void EscapeCloses(Window window) => window.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) window.Close(); };
    private void OpenDetails()
    {
        if (details is not null) { details.Activate(); return; }
        var panel = new StackPanel { Margin = new Thickness(22) };
        detailsText = new TextBlock { Text = Summary(), TextWrapping = TextWrapping.Wrap, FontSize = 15 };
        panel.Children.Add(detailsText);
        panel.Children.Add(Button("Показать / скрыть IP", () => service.SetVisibility(!service.Snapshot.IpVisible)));
        panel.Children.Add(Button("Копировать IP…", CopyIp)); panel.Children.Add(Button("Обновить IP и страну", service.Refresh)); panel.Children.Add(Button("Настройки", OpenSettings));
        details = new Window { Title = "QuickNetwork — сведения", Width = 520, Height = 560, Content = new ScrollViewer { Content = panel }, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        EscapeCloses(details); details.Closed += (_, _) => { detailsText = null; details = null; }; details.Show();
    }
    public void OpenSettings()
    {
        if (settingsWindow is not null) { settingsWindow.Activate(); return; }
        var s = service.Settings;
        var panel = new StackPanel { Margin = new Thickness(22) };
        panel.Children.Add(new TextBlock { Text = "QuickNetwork", FontSize = 26, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = "Реальный трафик компьютера • внешний IP • страна выхода", Margin = new Thickness(0, 4, 0, 16), TextWrapping = TextWrapping.Wrap });
        ComboBox Choice(string title, string[] options, string value)
        {
            panel.Children.Add(new TextBlock { Text = title, Margin = new Thickness(0, 10, 0, 4) }); var c = new ComboBox { ItemsSource = options, SelectedItem = value, MinHeight = 30 }; System.Windows.Automation.AutomationProperties.SetName(c, title); panel.Children.Add(c); return c;
        }
        CheckBox Check(string title, bool value) { var c = new CheckBox { Content = title, IsChecked = value, Margin = new Thickness(0, 10, 0, 0) }; panel.Children.Add(c); return c; }
        TextBox Input(string title, string value) { panel.Children.Add(new TextBlock { Text = title, Margin = new Thickness(0, 10, 0, 4) }); var b = new TextBox { Text = value, MinHeight = 28 }; System.Windows.Automation.AutomationProperties.SetName(b, title); panel.Children.Add(b); return b; }
        var mode = Choice("Режим (мини-панель располагается НАД панелью задач)", ["Tray only", "Compact", "Expanded"], s.Mode);
        var bits = Check("Показывать скорость в битах/с", s.Bits);
        var interval = Input("Интервал измерения, секунды (0,5–5)", s.Interval.ToString());
        var adapterMode = Choice("Режим выбора адаптера", ["Auto", "Physical", "Manual"], s.AdapterMode);
        var adapters = NetworkService.Adapters();
        var adapter = Choice("Адаптер для Physical / Manual", adapters.Select(a => a.Name + " [" + a.Id + "]").ToArray(), adapters.Where(a => a.Id == s.AdapterId).Select(a => a.Name + " [" + a.Id + "]").FirstOrDefault() ?? "");
        var geo = Check("Определять внешний IP и страну через ipwho.is (HTTPS)", s.GeoEnabled);
        panel.Children.Add(new TextBlock { Text = "Сервис видит внешний IP запроса. Адрес хранится только в памяти. Скрытие IP не отключает запросы; этот переключатель отключает. VPN и системный прокси сохраняются.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
        var minutes = Input("Обновлять геолокацию каждые N минут (минимум 5)", s.GeoMinutes.ToString());
        var theme = Choice("Тема мини-панели", ["Auto", "Light", "Dark"], s.Theme);
        var font = Input("Размер шрифта мини-панели (10–28)", s.FontSize.ToString());
        var country = Check("Показывать страну", s.ShowCountry); var ip = Check("Показывать строку IP (видимость адреса переключается отдельно)", s.ShowIp);
        var down = Check("Показывать приём", s.ShowDown); var up = Check("Показывать отдачу", s.ShowUp);
        var first = Check("Страна перед строкой IP", s.CountryFirst);
        var anchor = Choice("Якорь мини-панели", ["Right", "Left"], s.Anchor);
        var x = Input("Отступ по горизонтали", s.OffsetX.ToString()); var y = Input("Отступ над панелью задач", s.OffsetY.ToString());
        var keys = Check("Включить горячие клавиши Ctrl+Alt+Shift+буква", s.Hotkeys);
        var ipKey = Input("Буква скрытия / показа IP (A–Z)", ((char)s.VisibilityKey).ToString());
        var settingsKey = Input("Буква открытия настроек (A–Z)", ((char)s.SettingsKey).ToString());
        var startup = Check("Запускать с Windows (для установленной копии)", File.Exists(Native.StartupShortcut));
        var feedback = new TextBlock { Text = hotkeyMessage, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) }; panel.Children.Add(feedback);
        panel.Children.Add(Button("Сохранить и посмотреть", () =>
        {
            if (!double.TryParse(interval.Text, out var seconds) || !int.TryParse(minutes.Text, out var min) || !double.TryParse(font.Text, out var size) || !double.TryParse(x.Text, out var dx) || !double.TryParse(y.Text, out var dy) || ipKey.Text.Length != 1 || settingsKey.Text.Length != 1) { feedback.Text = "Проверьте числовые поля и буквы горячих клавиш."; return; }
            s.Mode = mode.SelectedItem?.ToString() ?? "Tray only"; s.Bits = bits.IsChecked == true; s.Interval = seconds;
            s.AdapterMode = adapterMode.SelectedItem?.ToString() ?? "Auto"; s.AdapterId = adapter.SelectedIndex >= 0 ? adapters[adapter.SelectedIndex].Id : null;
            s.GeoEnabled = geo.IsChecked == true; s.GeoMinutes = min; s.Theme = theme.SelectedItem?.ToString() ?? "Auto"; s.FontSize = size;
            s.ShowCountry = country.IsChecked == true; s.ShowIp = ip.IsChecked == true; s.ShowDown = down.IsChecked == true; s.ShowUp = up.IsChecked == true; s.CountryFirst = first.IsChecked == true;
            s.Anchor = anchor.SelectedItem?.ToString() ?? "Right"; s.OffsetX = dx; s.OffsetY = dy; s.Hotkeys = keys.IsChecked == true;
            s.VisibilityKey = char.ToUpperInvariant(ipKey.Text[0]); s.SettingsKey = char.ToUpperInvariant(settingsKey.Text[0]);
            try { store.Save(s); Native.SetStartup(startup.IsChecked == true); service.ApplySettings(); RegisterKeys(); Render(); feedback.Text = "Сохранено. " + hotkeyMessage; } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { feedback.Text = "Не удалось сохранить настройки или автозапуск. Установите приложение штатным установщиком."; }
        }));
        panel.Children.Add(Button("Показать / скрыть IP", () => service.SetVisibility(!service.Snapshot.IpVisible)));
        panel.Children.Add(Button("Сведения", OpenDetails));
        panel.Children.Add(Button("Сбросить настройки", () => { service.Settings = new(); store.Save(service.Settings); service.SetVisibility(false); service.ApplySettings(); RegisterKeys(); settingsWindow?.Close(); OpenSettings(); }));
        panel.Children.Add(new TextBlock { Text = "Значок может быть скрыт Windows: Параметры → Персонализация → Панель задач → Другие значки панели задач. Доступ с клавиатуры: Win+B. Мини-панель не принимает ввод; при автоскрытии панели задач и полноэкранном окне скрывается.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 0) });
        settingsWindow = new Window { Title = "QuickNetwork — настройки", Width = 620, Height = 760, MinWidth = 460, Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        EscapeCloses(settingsWindow); settingsWindow.Closed += (_, _) => settingsWindow = null; settingsWindow.Show();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        timer.Stop(); service.Changed -= OnChanged; ipc.Dispose(); service.Dispose(); tray.Dispose(); overlay.Close();
        Native.UnregisterHotKey(messages.Handle, 1); Native.UnregisterHotKey(messages.Handle, 2); messages.Dispose(); base.OnExit(e);
    }
}
