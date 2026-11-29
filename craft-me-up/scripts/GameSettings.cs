using Godot;

/// <summary>
/// The player's settings, saved in user://settings.cfg (loaded automatically on first access)
/// </summary>
public static class GameSettings
{
    public enum MapSizeOption
    {
        Small,
        Normal,
        Medium,
        Large
    }

    private const string FilePath = "user://settings.cfg";

    /// <summary>Whether the shots target the closest enemy (true) or the cursor (false)</summary>
    public static bool AutoAim { get; set; } = false;

    public static MapSizeOption MapSize { get; set; } = MapSizeOption.Normal;

    /// <summary>The map's size in chunks</summary>
    public static int MapSizeValue => MapSize switch
    {
        MapSizeOption.Small => 16,
        MapSizeOption.Normal => 32,
        MapSizeOption.Medium => 64,
        MapSizeOption.Large => 128,
        _ => 32
    };

    static GameSettings()
    {
        Load();
    }

    public static void Load()
    {
        var config = new ConfigFile();

        if (config.Load(FilePath) != Error.Ok)
            return;

        AutoAim = config.GetValue("game", "auto_aim", false).AsBool();
        MapSize = (MapSizeOption)config.GetValue("game", "map_size", (int)MapSizeOption.Normal).AsInt32();
    }

    public static void Save()
    {
        var config = new ConfigFile();

        config.SetValue("game", "auto_aim", AutoAim);
        config.SetValue("game", "map_size", (int)MapSize);

        config.Save(FilePath);
    }
}
