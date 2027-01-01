using System;
using Godot;

/// <summary>
///   A time-compressed illustration of accretion. Each orbiting grain disappears as it
///   reaches the growing planet. The illustration is separate from the simulation.
/// </summary>
public partial class PlanetBirth : Control
{
    private float elapsed;

    public void Restart()
    {
        elapsed = 0;
        Show();
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!IsVisibleInTree() || elapsed >= 15)
            return;

        elapsed += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        base._Draw();
        var origin = Size * 0.5f;
        var progress = Math.Clamp(elapsed / 13, 0, 1);
        var radius = 31 + 135 * MathF.Sqrt(progress);
        var fire = new Color(1, 0.47f, 0.14f);
        var gold = new Color(1, 0.84f, 0.48f);
        for (var i = 0; i < 9; ++i)
            DrawCircle(origin, radius + 72 - i * 8, new Color(fire, 0.031f));

        for (var pass = 0; pass < 2; ++pass)
        {
            for (var i = 0; i < 240; ++i)
            {
                var t = (i * 89 % 241) / 240.0f;
                var distance = 83 + 245 * t - 195 * progress;
                if (distance <= radius)
                    continue;

                var angle = i * 2.4f + elapsed * (0.28f + 0.55f * (1 - t));
                var depth = MathF.Sin(angle);
                if ((depth < 0) != (pass == 0))
                    continue;

                var position = new Vector2(MathF.Cos(angle), depth * 0.45f).Rotated(-0.35f) * distance;
                position.Y += MathF.Sin(73 * i) * 28;
                DrawCircle(origin + position, 1 + i % 6, new Color(gold, 0.25f + (i % 5) * 0.15f));
            }

            if (pass > 0)
                break;

            DrawCircle(origin, radius, fire, true, -1, true);
            for (var i = 1; i <= 28; ++i)
            {
                var fraction = i / 28.0f;
                var light = origin + new Vector2(-0.45f, -0.42f) * radius * fraction;
                DrawCircle(light, radius * (1 - fraction), new Color(gold, 0.1f));
            }

            // Dark patches rotate across the molten surface as the crust cools.
            for (var i = 0; i < 95; ++i)
            {
                var y = MathF.Sin(5.3f * i) * 0.88f;
                var latitude = MathF.Sqrt(1 - y * y);
                var angle = 2.4f * i + elapsed * 0.2f;
                var x = MathF.Sin(angle) * latitude;
                var weight = MathF.Cos(angle) * latitude;
                if (weight < 0.18f)
                    continue;

                var pos = new Vector2(x, y) * radius * 0.9f;
                var rock = new Color(0.28f, 0.105f, 0.07f, progress * (0.4f + i % 4 * 0.12f));
                DrawCircle(origin + pos, radius * (0.09f + i % 4 * 0.045f) * weight, rock, true, -1, true);
            }

            DrawArc(origin, radius, 0, MathF.Tau, 128, gold, 2, true);
        }
    }
}
