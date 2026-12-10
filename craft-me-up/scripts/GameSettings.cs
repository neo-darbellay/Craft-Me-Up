using Godot;

/// <summary>
/// The player's settings, saved in user://settings.cfg (loaded automatically on first access)
/// </summary>
public static class GameSettings
{
    private const string FilePath = "user://settings.cfg";
    public const float MinimumGameSpeed = 0.2f;
    public const float MaximumGameSpeed = 3.0f;

    /// <summary>Whether the shots target the closest enemy (true) or the cursor (false)</summary>
    public static bool AutoAim { get; set; } = false;
    public static float GameSpeed { get; set; } = 1.0f;

    static GameSettings()
    {
        Load();
        Engine.TimeScale = GameSpeed;
    }

    public static void Load()
    {
        var config = new ConfigFile();

        if (config.Load(FilePath) != Error.Ok)
            return;

        AutoAim = config.GetValue("game", "auto_aim", false).AsBool();
        GameSpeed = Mathf.Clamp(
            config.GetValue("game", "game_speed", 1.0f).AsSingle(),
            MinimumGameSpeed,
            MaximumGameSpeed);
    }

    public static void Save()
    {
        var config = new ConfigFile();

        config.SetValue("game", "auto_aim", AutoAim);
        config.SetValue("game", "game_speed", GameSpeed);

        config.Save(FilePath);
    }
}
