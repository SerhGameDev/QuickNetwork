using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;

if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || System.Runtime.InteropServices.RuntimeInformation.OSArchitecture != System.Runtime.InteropServices.Architecture.X64)
{ Console.Error.WriteLine("Windows 11 x64 required."); return 1; }
Console.WriteLine("QuickNetwork 0.1.0 — Desktop installer\nInstalls for the current user without administrator rights.\nPowerToys extension is separate. Settings are preserved on update.\nThis unsigned installer does not change Windows security or execution policy.");
if (!args.Contains("--silent")) { Console.Write("Install QuickNetwork? [y/N]: "); if (!string.Equals(Console.ReadLine(), "y", StringComparison.OrdinalIgnoreCase)) return 0; }
var folder = Path.Combine(Path.GetTempPath(), "QuickNetwork.Setup." + Guid.NewGuid().ToString("N"));
try
{
    Directory.CreateDirectory(folder);
    using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload.zip")!)
    using (var zip = new ZipArchive(stream)) zip.ExtractToDirectory(folder);
    var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe")) { UseShellExecute = false };
    // PowerShell 7 may supply a module search path incompatible with Windows PowerShell 5.1.
    // Let Windows PowerShell construct its own standard module path.
    start.Environment.Remove("PSModulePath");
    start.ArgumentList.Add("-NoProfile"); start.ArgumentList.Add("-File"); start.ArgumentList.Add(Path.Combine(folder, "Install-QuickNetwork.ps1"));
    using var process = Process.Start(start)!; process.WaitForExit();
    Console.WriteLine(process.ExitCode == 0 ? "Installation complete. Open QuickNetwork from the Start menu." : "Installation failed. Review the error above. No security settings were changed.");
    if (!args.Contains("--silent")) { Console.WriteLine("Press Enter to close."); Console.ReadLine(); }
    return process.ExitCode;
}
catch (Exception) { Console.Error.WriteLine("Installer failed. Use the ZIP distribution for detailed PowerShell diagnostics."); return 1; }
finally
{
    // Only the randomly generated extraction folder created by this invocation.
    if (Directory.Exists(folder) && !new DirectoryInfo(folder).Attributes.HasFlag(FileAttributes.ReparsePoint)) Directory.Delete(folder, true);
}
