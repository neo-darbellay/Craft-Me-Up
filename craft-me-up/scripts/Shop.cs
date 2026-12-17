using Godot;

/// <summary>
/// The shop scene's logic. Walking onto the portal (the Nether Portal tiles of the Ground layer)
/// sends the player to the next map, behind the loading screen.
/// Put it in the shop scene, after the Player and the GameHud.
/// </summary>
public partial class Shop : Node
{
    /// <summary>The scene of the next map</summary>
    [Export(PropertyHint.File, "*.tscn")]
    public string NextWorldScenePath = "res://maps/main.tscn";

    private readonly RandomNumberGenerator _random = new();

    private TileMapLayer _ground;
    private PlayerCharacter _player;
    private bool _leaving;


    public override void _Ready()
    {
        _random.Randomize();

        Node world = GetParent();
        _ground = world.GetNodeOrNull<TileMapLayer>("Ground");
        _player = world.GetNodeOrNull<PlayerCharacter>("Player");

        if (_ground == null || _player == null)
        {
            GD.PushError("Shop needs the Ground layer and the Player next to it.");
            return;
        }

        // No WaveManager in here to tell the HUD
        if (RunState.Wave > 0)
            world.GetNodeOrNull<GameHud>("GameHud")?.SetWaveNumber(RunState.Wave);
    }


    public override void _PhysicsProcess(double delta)
    {
        if (_leaving || _ground == null || _player == null)
            return;

        Vector2I cell = _ground.LocalToMap(_ground.ToLocal(_player.GlobalPosition));

        if (_ground.GetCellSourceId(cell) == Biomes.Ground.NetherPortal)
            GoThroughPortal();
    }


    private void GoThroughPortal()
    {
        _leaving = true;

        // Picked now so the loading screen can show it, built by the WorldGenerator of the next map
        Biome biome = Biomes.PickRandom(_random, RunState.Wave);
        RunState.NextBiome = biome;
        _player.SaveForNextScene();

        if (LoadingScreen.Instance == null)
            ChangeToNextWorld();
        else
            _ = LoadingScreen.Instance.RunAsync(biome, ChangeToNextWorld);
    }


    private void ChangeToNextWorld()
    {
        Error error = GetTree().ChangeSceneToFile(NextWorldScenePath);

        if (error != Error.Ok)
            GD.PushError($"Shop could not load {NextWorldScenePath}: {error}.");
    }
}