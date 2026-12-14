using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace QuickNetworkExtension;
public partial class QuickNetworkExtensionCommandsProvider : CommandProvider, IDisposable
{
    private readonly NetworkPage page = new();
    public QuickNetworkExtensionCommandsProvider() { DisplayName = "QuickNetwork"; Icon = IconHelpers.FromRelativePath("Assets\\StoreLogo.png"); }
    public override ICommandItem[] TopLevelCommands() =>
    [
        new CommandItem(page) { Title = "QuickNetwork / Network", Subtitle = "Сеть, IP, страна и реальный трафик" },
        new CommandItem(page) { Title = "Network Status", Subtitle = "Состояние сети" },
        .. page.Actions().Select(item => new CommandItem(item.Command!) { Title = item.Title, Subtitle = item.Subtitle })
    ];
    public new void Dispose() { page.Dispose(); GC.SuppressFinalize(this); }
}
