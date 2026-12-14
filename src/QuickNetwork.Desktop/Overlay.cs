using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace QuickNetwork.Desktop;
internal static class Native
{
    public static readonly int TaskbarCreated = RegisterWindowMessage("TaskbarCreated");
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int RegisterWindowMessage(string message);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out RectNative rect);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetStyle(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetStyle(IntPtr hwnd, int index, IntPtr value);
    [DllImport("shell32.dll")] public static extern UIntPtr SHAppBarMessage(uint message, ref AppBar data);
    [StructLayout(LayoutKind.Sequential)] public struct RectNative { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct AppBar { public uint Size; public IntPtr Window; public uint Callback, Edge; public RectNative Rect; public IntPtr Param; }
    public static string StartupShortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "QuickNetwork.lnk");
    public static void SetStartup(bool enabled)
    {
        if (!enabled) { if (File.Exists(StartupShortcut)) File.Delete(StartupShortcut); return; }
        var installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "QuickNetwork", "QuickNetwork.exe");
        if (!string.Equals(Environment.ProcessPath, installed, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException();
        var type = Type.GetTypeFromProgID("WScript.Shell")!; dynamic shell = Activator.CreateInstance(type)!;
        try { dynamic shortcut = shell.CreateShortcut(StartupShortcut); try { shortcut.TargetPath = installed; shortcut.WorkingDirectory = Path.GetDirectoryName(installed); shortcut.Save(); } finally { Marshal.FinalReleaseComObject(shortcut); } }
        finally { Marshal.FinalReleaseComObject(shell); }
    }
}
internal sealed class Overlay : Window
{
    private readonly NetworkService service;
    private readonly TextBlock text = new() { FontFamily = new FontFamily("Consolas"), Margin = new Thickness(12, 8, 12, 8), TextTrimming = TextTrimming.CharacterEllipsis };
    public Overlay(NetworkService service)
    {
        this.service = service; Title = "QuickNetwork widget"; Width = 360; Height = 80; ShowInTaskbar = false; ShowActivated = false; Topmost = true; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true;
        Content = text; IsHitTestVisible = false;
        SourceInitialized += (_, _) => { var handle = new WindowInteropHelper(this).Handle; Native.SetStyle(handle, -20, (IntPtr)(Native.GetStyle(handle, -20).ToInt64() | 0x08000000 | 0x80 | 0x20)); };
    }
    public void Render()
    {
        var s = service.Settings; var status = service.Snapshot;
        if (s.Mode == "Tray only") { text.Text = ""; Hide(); return; }
        var country = s.ShowCountry ? $"{status.CountryCode ?? "—"} {status.CountryName ?? "Страна неизвестна"}" : "";
        var ip = s.ShowIp ? Display.Ip(status) : "";
        var parts = s.CountryFirst ? new[] { country, ip } : new[] { ip, country };
        var rates = (s.ShowDown ? "↓ " + Display.Rate(status.DownBytesPerSecond, s.Bits) : "") + (s.ShowUp ? "  ↑ " + Display.Rate(status.UpBytesPerSecond, s.Bits) : "");
        text.Text = string.Join(s.Mode == "Compact" ? "  ·  " : "\n", parts.Where(p => p.Length > 0)) + "\n" + rates;
        text.FontSize = s.FontSize; Width = s.Mode == "Compact" ? 400 : 360; Height = s.FontSize * (s.Mode == "Compact" ? 3.2 : 4.5);
        var dark = s.Theme == "Dark" || (s.Theme == "Auto" && (int?)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0);
        Background = SystemParameters.HighContrast ? SystemColors.WindowBrush : new SolidColorBrush(dark ? Color.FromRgb(28, 30, 36) : Color.FromRgb(246, 247, 250));
        text.Foreground = SystemParameters.HighContrast ? SystemColors.WindowTextBrush : dark ? Brushes.White : Brushes.Black;
        UpdatePlacement();
    }
    public void UpdatePlacement()
    {
        var s = service.Settings;
        var data = new Native.AppBar { Size = (uint)Marshal.SizeOf<Native.AppBar>() };
        if (s.Mode == "Tray only" || (Native.SHAppBarMessage(4, ref data).ToUInt64() & 1) != 0 || Native.SHAppBarMessage(5, ref data) == UIntPtr.Zero) { Hide(); return; }
        var screen = System.Windows.Forms.Screen.PrimaryScreen!; var fg = Native.GetForegroundWindow();
        if (Native.GetWindowRect(fg, out var rect) && rect.Left <= screen.Bounds.Left && rect.Top <= screen.Bounds.Top && rect.Right >= screen.Bounds.Right && rect.Bottom >= screen.Bounds.Bottom) { Hide(); return; }
        if (!IsVisible) Show();
        var source = PresentationSource.FromVisual(this); var transform = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var topLeft = transform.Transform(new Point(screen.WorkingArea.Left, screen.WorkingArea.Top));
        var bottomRight = transform.Transform(new Point(screen.WorkingArea.Right, Math.Min(screen.WorkingArea.Bottom, data.Rect.Top)));
        Left = Math.Clamp(s.Anchor == "Left" ? topLeft.X + s.OffsetX : bottomRight.X - Width - s.OffsetX, topLeft.X, Math.Max(topLeft.X, bottomRight.X - Width));
        Top = Math.Max(topLeft.Y, bottomRight.Y - Height - s.OffsetY);
    }
}
