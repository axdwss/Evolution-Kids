using System;
using System.Collections.Generic;
using Godot;

/// <summary>
///   Local food populations and navigation for the classroom animal stage. Only nearby food is simulated.
/// </summary>
public partial class AnimalHabitat : Node3D
{
    private const int FoodCount = 36;

    private readonly Random random = new();
    private readonly List<Meal> meals = new();
    private readonly Dictionary<Color, SphereMesh> shapes = new();

#pragma warning disable CA2213
    private readonly Label status = MakeLabel(18, new Color("b5ffed"));
    private readonly Label hint = MakeLabel(17, Colors.White);
    private readonly Label marker = MakeLabel(16, Colors.White);
    private readonly Label result = MakeLabel(20, new Color("ffe5af"));
    private readonly PanelContainer panel = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private Node3D scenery = new();
#pragma warning restore CA2213

    private bool swimming;
    private float clock;
    private float hintTime;
    private float hudDelay;
    private float previousSwim;
    private float previousWalk;
    private float previousReach;
    private float heading;
    private AnimalBody? previousBody;
    private string feedback = string.Empty;

    public string Comparison { get; private set; } = string.Empty;

    public void Mount(Control hud)
    {
        var bg = new StyleBoxFlat
        {
            BgColor = new Color(0.02f, 0.1f, 0.15f, 0.87f),
            ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 9, ContentMarginBottom = 9,
        };
        bg.SetCornerRadiusAll(15);
        panel.AddThemeStyleboxOverride("panel", bg);
        hud.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        panel.GrowHorizontal = Control.GrowDirection.Both;
        panel.OffsetTop = 16;
        var stack = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddChild(stack);
        stack.AddChild(status);
        stack.AddChild(hint);
        hud.AddChild(marker);
        hud.AddChild(result);
        result.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        result.GrowHorizontal = Control.GrowDirection.Both;
        result.OffsetTop = 102;
        AddChild(scenery);
    }

    public void Step(MacroscopicCreature animal, MacroscopicCamera camera, float delta)
    {
        if (animal.Anatomy is not { } body)
            return;

        clock += delta;
        hintTime -= delta;
        hudDelay -= delta;
        var origin = animal.GlobalPosition;
        origin.Y += 0.85f;
        bool water = animal.MovementMode == MovementMode.Swimming;
        if (previousBody != body)
        {
            float swim = body.Speed(true, animal.Species.MuscularPower);
            float walk = body.Speed(false, animal.Species.MuscularPower);
            if (previousBody != null)
            {
                Comparison = Tr("ANIMAL_COMPARE").FormatSafe(previousSwim, swim, previousWalk, walk,
                    previousReach, body.Reach);
                feedback = Comparison;
                hintTime = 7;
            }

            previousBody = body;
            previousSwim = swim;
            previousWalk = walk;
            previousReach = body.Reach;
            camera.MaxArmLength = Math.Max(16, body.Extent * 4);
            camera.ArmLength = Math.Clamp(body.Extent * 1.6f, 6.8f, camera.MaxArmLength);
            float top = 0;
            foreach (var part in animal.Species.ModifiableBodyLayout.AsModifiable())
                top = Math.Max(top, part.Position.Y + part.Radius);

            camera.FollowOffset = new Vector3(0, Math.Max(1.5f, top * 0.55f), 0.5f);
        }

        if (meals.Count == 0 || water != swimming)
        {
            swimming = water;
            heading = camera.YRotation;
            Populate(origin);
        }

        if (swimming)
            Drift(origin, delta);

        float best = float.MaxValue;
        Meal? target = null;
        var forward = -camera.CameraNode.GlobalBasis.Z;
        forward.Y = 0;
        forward = forward.Normalized();
        for (int i = 0; i < meals.Count; ++i)
        {
            var meal = meals[i];
            var vector = meal.Home - origin;
            float distance = vector.Length();
            if (distance > 43 || MathF.Abs(vector.Y) > 7 || (distance > 18 && vector.Dot(forward) < -12))
            {
                Replant(meal, origin, forward);
                continue;
            }

            float phase = clock * 1.6f + i * 4;
            if (meal.Pull > 0)
            {
                meal.Pull -= delta * 3.4f;
                meal.Model.Position = meal.Home.Lerp(origin, 1 - Math.Max(0, meal.Pull));
                meal.Model.Scale = Vector3.One * Math.Max(0.05f, meal.Pull);
                if (meal.Pull <= 0)
                {
                    animal.Eat(meal.Gold);
                    feedback = Tr(meal.Gold ? "ANIMAL_PICK" : "ANIMAL_PICK_ALT").FormatSafe(
                        Tr(swimming ? (meal.Gold ? "ANIMAL_TINY" : "ANIMAL_ALGA") : "ANIMAL_BERRY"));
                    hintTime = 1.8f;
                    hudDelay = 0;
                    Replant(meal, origin, forward);
                }

                continue;
            }

            if (distance <= body.Reach)
            {
                meal.Pull = 1;
                continue;
            }

            if (swimming)
            {
                if (meal.Gold)
                {
                    // Dart away briefly when approached. A slow swimmer can still catch up.
                    if (distance < 5 && MathF.Sin(phase) > 0)
                        meal.Home += vector.Normalized() * (1.25f * delta);

                    meal.Model.Rotation = new Vector3(0, phase * 0.55f, MathF.Sin(phase * 3) * 0.22f);
                }

                meal.Model.Position = meal.Home + Vector3.Up * (0.26f * MathF.Sin(phase));
            }

            // Prefer visible, useful food in the current direction of travel.
            float score = distance - forward.Dot(vector) * 0.43f;
            if (meal.Gold == (animal.NitrogenCollected < animal.PhosphorusCollected))
                score *= 0.84f;

            if (distance <= body.Sight && score < best)
            {
                target = meal;
                best = score;
            }
        }

        if (hudDelay > 0)
            return;

        hudDelay = 0.1f;
        status.Text = Tr(ClassroomPad.UsingPad ? "PAD_PANEL" : "ANIMAL_PANEL").FormatSafe(
            animal.Species.Generation, animal.NitrogenCollected,
            animal.PhosphorusCollected, body.Required, animal.ProcessCompoundStorage.GetCompoundAmount(Compound.ATP));
        var moveHint = ClassroomPad.UsingPad ? (swimming ? "PAD_WATER" : "PAD_LAND") :
            (swimming ? "ANIMAL_MOVES" : "ANIMAL_LAND_MOVES");
        hint.Text = animal.CanReproduce ? Tr(ClassroomPad.UsingPad ? "PAD_GROWN" : "ANIMAL_GROWN") :
            (clock % 16 < 8 ? Tr(moveHint) :
                Tr(swimming ? "ANIMAL_HUNT" : "ANIMAL_FRUIT"));
        result.Text = hintTime > 0 ? feedback : string.Empty;
        marker.Visible = target != null && !animal.CanReproduce;
        if (marker.Visible && target != null)
            PointToFood(camera.CameraNode, target, origin);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            meals.Clear();
            foreach (var mesh in shapes.Values)
            {
                if (!IsInstanceValid(mesh))
                    continue;

                mesh.Material?.Dispose();
                mesh.Dispose();
            }

            shapes.Clear();
        }

        base.Dispose(disposing);
    }

    private static Label MakeLabel(int size, Color colour)
    {
        var label = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeColorOverride("font_color", colour);
        label.AddThemeColorOverride("font_outline_color", new Color("0a2334"));
        label.AddThemeConstantOverride("outline_size", 5);
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }

    private void PointToFood(Camera3D camera, Meal meal, Vector3 origin)
    {
        var view = marker.GetViewportRect().Size;
        var position = meal.Model.GlobalPosition;
        marker.Text = Tr("ANIMAL_FOOD").FormatSafe(position.DistanceTo(origin));
        marker.Modulate = meal.Gold ? new Color("fff3b0") : new Color("eecaff");
        var screen = camera.UnprojectPosition(position + Vector3.Up * 0.85f);
        if (Math.Abs(screen.X - view.X * 0.5f) < 90 && screen.Y > view.Y * 0.33f)
            screen.Y = view.Y * 0.33f;

        if (camera.IsPositionBehind(position))
            screen.X = camera.GlobalBasis.X.Dot(position - origin) > 0 ? view.X : 0;

        marker.Position = new Vector2(Math.Clamp(screen.X - marker.Size.X / 2, 16, Math.Max(16, view.X - 128)),
            Math.Clamp(screen.Y - 36, 134, Math.Max(134, view.Y - 124)));
    }

    private void Replant(Meal meal, Vector3 origin, Vector3 forward)
    {
        var ray = forward.Rotated(Vector3.Up, (random.NextSingle() - 0.5f) * 3.9f);
        meal.Home = origin + ray * (7 + random.NextSingle() * 25);
        meal.Home.Y = swimming ? origin.Y + (random.NextSingle() - 0.5f) * 3.6f : 0.57f;
        meal.Model.Position = meal.Home;
        meal.Model.Scale = Vector3.One;
        meal.Pull = 0;
    }

    private void Populate(Vector3 origin)
    {
        foreach (var meal in meals)
            meal.Model.QueueFree();

        meals.Clear();
        scenery.QueueFree();
        scenery = new Node3D();
        AddChild(scenery);
        for (int i = 0; i < FoodCount; ++i)
        {
            bool gold = i % 2 == 0;
            var model = new Node3D();
            AddChild(model);
            var meal = new Meal(model, gold);
            meals.Add(meal);
            var colour = gold ? new Color("ffb647") : new Color("b894ff");
            if (swimming && gold)
            {
                Blob(model, Vector3.Zero, new Vector3(0.35f, 0.38f, 0.56f), colour);
                for (int side = -1; side <= 1; side += 2)
                {
                    Blob(model, new Vector3(0.22f * side, 0.13f, -0.31f), Vector3.One * 0.1f, new Color("123344"));
                    Blob(model, new Vector3(0.15f * side, 0, 0.55f), new Vector3(0.13f, 0.24f, 0.24f),
                        new Color("ff8242"));
                }
            }
            else
            {
                for (int j = 0; j < 5; ++j)
                {
                    var offset = Vector3.Right.Rotated(Vector3.Up, j * 1.257f) * 0.24f;
                    Blob(model, offset, Vector3.One * 0.26f, colour);
                }

                Blob(model, Vector3.Up * 0.23f, Vector3.One * 0.26f, colour.Lightened(0.3f));
                Blob(model, Vector3.Up * 0.45f, new Vector3(0.37f, 0.09f, 0.15f), new Color("71da98"));
            }

            // A little trail lets a new player practise using just the forward key.
            var direction = Vector3.Forward.Rotated(Vector3.Up, heading + (i < 5 ? 0 : i * 2.4f));
            meal.Home = origin + direction * (i < 5 ? 8 + i * 5 : 8 + random.NextSingle() * 27);
            meal.Home.Y = swimming ? origin.Y + (i < 5 ? 0 : MathF.Sin(i) * 2) : 0.57f;
            model.Position = meal.Home;
        }

        if (swimming)
        {
            Reef(origin);
        }
        else
        {
            Meadow(origin);
        }
    }

    private void Blob(Node3D parent, Vector3 position, Vector3 radii, Color colour, float tilt = 0)
    {
        if (!shapes.TryGetValue(colour, out var mesh))
        {
            mesh = new SphereMesh
            {
                Radius = 1, Height = 2, RadialSegments = 12, Rings = 6,
                Material = new StandardMaterial3D
                {
                    AlbedoColor = colour, EmissionEnabled = true, Emission = colour,
                    EmissionEnergyMultiplier = colour.R > 0.6f ? 0.64f : 0.17f,
                },
            };
            shapes.Add(colour, mesh);
        }

        parent.AddChild(new MeshInstance3D
        {
            Position = position, Mesh = mesh, Scale = radii, Rotation = Vector3.Back * tilt,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private void Meadow(Vector3 origin)
    {
        for (int i = 0; i < 120; ++i)
        {
            var patch = new Node3D();
            scenery.AddChild(patch);
            patch.Position = origin + Vector3.Forward.Rotated(Vector3.Up, 2.4f * i) * (6 + random.NextSingle() * 54);
            patch.Position = new Vector3(patch.Position.X, 0.01f, patch.Position.Z);
            patch.Rotation = Vector3.Up * i;
            float height = 0.28f + random.NextSingle() * 0.6f;
            for (int leaf = -2; leaf <= 2; ++leaf)
            {
                Blob(patch, new Vector3(leaf * 0.24f, height * 0.46f, MathF.Sin(leaf) * 0.28f),
                    new Vector3(0.17f, height, 0.09f), leaf % 2 == 0 ? new Color("448853") :
                        new Color("82b148"), -leaf * 0.45f);
            }

            if (i % 4 == 0)
                Blob(patch, Vector3.Up * height * 1.3f, new Vector3(0.15f, 0.09f, 0.15f), new Color("ffd3c5"));
        }
    }

    private void Reef(Vector3 origin)
    {
        var floor = new MeshInstance3D
        {
            Mesh = new PlaneMesh
            {
                Size = new Vector2(180, 180),
                Material = new StandardMaterial3D
                {
                    AlbedoColor = new Color("5c9eaf"),
                    AlbedoTexture = GD.Load<Texture2D>("res://assets/textures/environment/Terrain_01_Albedo.png"),
                    Uv1Scale = new Vector3(18, 18, 18),
                },
            },
            Position = origin + Vector3.Down * 9,
        };
        scenery.AddChild(floor);
        for (int i = 0; i < 24; ++i)
        {
            var reef = new Node3D();
            scenery.AddChild(reef);
            reef.Position = origin + new Vector3(random.NextSingle() * 72 - 36, -7 - random.NextSingle() * 4,
                random.NextSingle() * 72 - 36);
            Blob(reef, Vector3.Zero, new Vector3(3.2f, 1.3f, 2.5f), new Color("244758"));
            for (int j = -3; j <= 3; ++j)
            {
                float h = 0.8f + random.NextSingle() * 1.3f;
                Blob(reef, new Vector3(j * 0.46f, h + 0.5f, MathF.Sin(j)), new Vector3(0.18f, h, 0.36f),
                    i % 3 == 0 ? new Color("c05357") : new Color("21997b"), -j * 0.14f);
            }
        }
    }

    private void Drift(Vector3 origin, float delta)
    {
        var floor = scenery.GetChild<Node3D>(0);
        var offset = floor.Position - origin;
        if (MathF.Abs(offset.X) > 25)
            offset.X -= MathF.CopySign(40, offset.X);

        if (MathF.Abs(offset.Z) > 25)
            offset.Z -= MathF.CopySign(40, offset.Z);

        offset.Y = -9;
        floor.Position = origin + offset;
        for (int i = 1; i < scenery.GetChildCount(); ++i)
        {
            var reef = scenery.GetChild<Node3D>(i);
            var v = reef.Position - origin;
            if (MathF.Abs(v.X) > 36)
                v.X -= MathF.CopySign(72, v.X);

            if (MathF.Abs(v.Z) > 36)
                v.Z -= MathF.CopySign(72, v.Z);

            v.Y += Math.Clamp(-8 - v.Y, -4, 4) * delta;
            reef.Position = origin + v;
            reef.Rotation = new Vector3(0, i * 1.8f, MathF.Sin(clock + i) * 0.033f);
        }
    }

    private sealed class Meal(Node3D model, bool gold)
    {
        public Vector3 Home;

        public Node3D Model { get; } = model;
        public bool Gold { get; } = gold;
        public float Pull { get; set; }
    }
}
