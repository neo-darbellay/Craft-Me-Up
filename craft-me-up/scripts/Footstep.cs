using Godot;

public partial class Footstep : Node2D
{
    private Sprite2D _sprite;

    private float _lifetime;
    private float _scale;
    private Color _color;
    private bool _fadeOut;
    private Texture2D _texture;

    public void Setup(Texture2D texture, float lifetime, float scale, Color color, bool fadeOut)
    {
        _texture = texture;
        _lifetime = lifetime;
        _scale = scale;
        _color = color;
        _fadeOut = fadeOut;
    }

    public override void _Ready()
    {
        _sprite = GetNode<Sprite2D>("Sprite2D");

        _sprite.Texture = _texture;
        _sprite.Scale = Vector2.One * _scale;
        _sprite.Modulate = _color;

        // Render behind the character
        ZIndex = 0;

        if (_fadeOut)
        {
            Tween tween = CreateTween();

            tween.TweenProperty(_sprite, "modulate:a", 0.0f, _lifetime);

            tween.TweenCallback(Callable.From(QueueFree));
        }
        else
            GetTree().CreateTimer(_lifetime).Timeout += QueueFree;
    }
}