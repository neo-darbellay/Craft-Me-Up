using Godot;

/// <summary>
/// The player's settings, saved in user://settings.cfg (loaded automatically on first access)
/// </summary>
public static class GameSettings
{
    private const string FilePath = "user://settings.cfg";

    /// <summary>Whether the shots target the closest enemy (true) or the cursor (false)</summary>
    public static bool AutoAim { get; set; } = false;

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
    }

    public static void Save()
    {
        var config = new ConfigFile();

        config.SetValue("game", "auto_aim", AutoAim);

        config.Save(FilePath);
    }
}
