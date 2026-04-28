using Dalamud.Configuration;
using System.Numerics;

namespace BDOInventory;

public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public string LastSearch { get; set; } = string.Empty;
    public bool SearchUnowned { get; set; } = false;
    public Vector2? WindowPosition { get; set; }
    public Vector2? WindowSize { get; set; }
}
