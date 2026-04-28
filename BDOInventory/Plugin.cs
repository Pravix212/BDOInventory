using Dalamud.Game.Command;
using Dalamud.Interface;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace BDOInventory;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] public static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] public static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] public static IClientState ClientState { get; private set; } = null!;
    [PluginService] public static IDataManager DataManager { get; private set; } = null!;
    [PluginService] public static IFramework Framework { get; private set; } = null!;
    [PluginService] public static IUiBuilder UiBuilder { get; private set; } = null!;

    public string Name => "BDOInventory";

    private readonly BDOInventoryWindow _window;
    private readonly Configuration _config;

    public Plugin()
    {
        _config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        _window = new BDOInventoryWindow(_config);

        CommandManager.AddHandler("/bdoinv", new CommandInfo(OnCommand)
        {
            HelpMessage = "Opens the BDOInventory global item search (Ctrl+F)."
        });

        UiBuilder.Draw += _window.Draw;
    }

    private void OnCommand(string command, string arguments)
    {
        _window.IsOpen = !_window.IsOpen;
    }

    public void Dispose()
    {
        CommandManager.RemoveHandler("/bdoinv");
        UiBuilder.Draw -= _window.Draw;
        _window.Dispose();

        // Save config when plugin unloads
        PluginInterface.SavePluginConfig(_config);
    }
}
