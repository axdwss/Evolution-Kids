using System;
using System.Collections.Generic;
using Godot;

/// <summary>
///   Water, a cutaway river bed, and individually growing leaves and roots.
/// </summary>
public partial class PlantGarden : Control
{
    private const string Water = """
        shader_type canvas_item;
        uniform float sunlight = 1.0;
        uniform float clock = 0.0;
        void fragment() {
            vec2 p = UV;
            float x = p.x + p.y * .24 + .018 * sin(clock + p.y * 3.);
            float beams = pow(abs(sin(19.*x+.3*sin(clock))*.6 + .4*cos(53.*x)), 4.);
            vec3 sea = mix(vec3(.10,.62,.63), vec3(.014,.15,.22), sqrt(p.y));
            sea += vec3(.44,.60,.42) * (beams * .46 + .2) * (1.-p.y);
            float bed = p.y - .705 + .009*sin(p.x*23.);
            vec3 sand = mix(vec3(.57,.48,.32),vec3(.075,.105,.14),smoothstep(-.02,.23,bed));
            sand += .035*fract(sin(dot(floor(p*490.), vec2(43.,76.)))*1234.);
            sea = mix(sea,sand,smoothstep(-.012,.009,bed));
            COLOR = vec4(sea*mix(vec3(.22,.36,.48),vec3(1.),sunlight),1.);
        }
        """;

#pragma warning disable CA2213
    private readonly ShaderMaterial background = new();
    private readonly SubViewport world = new() { OwnWorld3D = true, TransparentBg = true };
    private readonly DirectionalLight3D sun = new() { RotationDegrees = new Vector3(-42, -28, 0) };
    private readonly Camera3D camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Size = 6.6f };
    private readonly List<Node3D> blades = new();
    private readonly List<Node3D> rootlets = new();
    private readonly List<Node3D> bubbles = new();
    private Node3D? runner;
#pragma warning restore CA2213

    private float clock;
    private float brightness = 1;

    public override void _Ready()
    {
        base._Ready();
        MouseFilter = MouseFilterEnum.Ignore;
        background.Shader = new Shader { Code = Water };
        var water = new ColorRect { Material = background, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(water);
        water.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var display = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(display);
        display.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        display.AddChild(world);
        world.AddChild(camera);
        world.AddChild(sun);
        world.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(22, 48, 0),
            LightColor = new Color("a1e9ff"),
            LightEnergy = 0.65f,
        });

        for (int i = 0; i < 40; ++i)
        {
            float x = (i - 19) * 0.46f;
            float size = 0.07f + Math.Abs(MathF.Sin(i * 114.8f)) * 0.08f;
            var pebble = Oval(world, new Vector3(x, 0.025f * MathF.Cos(x * 12), -1),
                new Vector3(size * 1.8f, size * 0.68f, size), i % 2 == 0 ? "bbaa83" : "807969");
            pebble.Rotation = Vector3.Back * (0.32f * MathF.Sin(i));
        }

        for (int i = 0; i < 16; ++i)
        {
            var bubble = Oval(world, Vector3.Zero, Vector3.One * (0.018f + i % 4 * 0.012f), "bafef4");
            bubble.Transparency = 0.55f;
            bubbles.Add(bubble);
        }
    }

    public void Grow(int leaves, int roots, bool daughter, int types, float efficiency)
    {
        if (!daughter && runner != null)
        {
            runner.QueueFree();
            runner = null;
        }

        ResizeGroup(blades, leaves, i => MakeBlade(world, i, types, efficiency));
        ResizeGroup(rootlets, roots, i => MakeRoot(world, i));
        if (daughter && runner == null)
        {
            runner = new Node3D { Scale = Vector3.One * 0.01f };
            world.AddChild(runner);
            var child = new Node3D { Position = Vector3.Right * 2.25f, Scale = Vector3.One * 0.52f };
            runner.AddChild(child);
            Rod(runner, Vector3.Zero, new Vector3(1.1f, 0.14f, 0), 0.038f, "92ca55");
            Rod(runner, new Vector3(1.1f, 0.14f, 0), child.Position, 0.038f, "92ca55");
            MakeBlade(child, 0, types, efficiency);
            MakeBlade(child, 1, types, efficiency);
            MakeRoot(child, 0);
        }
    }

    public void Animate(float delta, bool shaded)
    {
        clock += delta;
        brightness = Mathf.MoveToward(brightness, shaded ? 0 : 1, delta * 2);
        background.SetShaderParameter("sunlight", brightness);
        background.SetShaderParameter("clock", clock);
        sun.LightEnergy = 0.12f + brightness * 0.72f;
        camera.Position = new Vector3(-6.6f * 182 / Math.Max(1, Size.Y) + (runner == null ? 0 : 0.5f), 1.35f, 8);
        for (int i = 0; i < blades.Count; ++i)
        {
            Expand(blades[i], delta);
            blades[i].Rotation = Vector3.Back * (0.055f * MathF.Sin(clock * 1.35f + 0.8f * i));
        }

        foreach (var root in rootlets)
            Expand(root, delta);

        if (runner != null)
            Expand(runner, delta * 0.65f);

        for (int i = 0; i < bubbles.Count; ++i)
        {
            var bubble = bubbles[i];
            bubble.Visible = !shaded && i < blades.Count * 2;
            float t = (clock * 0.23f + i * 0.3819f) % 1;
            float side = i % 2 == 0 ? 1 : -1;
            bubble.Position = new Vector3(side * (0.45f + 0.14f * (i % 7)) + 0.1f * MathF.Sin(16 * t + i),
                1.4f + t * 3.4f, 0.6f);
        }
    }

    private static void Expand(Node3D node, float delta)
    {
        if (node.Scale.X < 1)
            node.Scale = Vector3.One * Math.Min(1, node.Scale.X + delta * 0.95f);
    }

    private static void ResizeGroup(List<Node3D> group, int count, Func<int, Node3D> create)
    {
        while (group.Count > count)
        {
            group[^1].QueueFree();
            group.RemoveAt(group.Count - 1);
        }

        while (group.Count < count)
        {
            var node = create(group.Count);
            node.Scale = Vector3.One * 0.02f;
            group.Add(node);
        }
    }

    private static Node3D MakeBlade(Node parent, int index, int types, float efficiency)
    {
        var leaf = new Node3D();
        parent.AddChild(leaf);
        float side = index % 2 == 0 ? 1 : -1;
        float width = 0.24f + (types % 5) * 0.036f;
        float reach = index switch { 0 => 1.28f, 1 => 1.57f, 2 => 0.48f, 3 => 0.57f, 4 => 1.96f, 5 => 2, _ => 0.14f };
        float height = 4.2f - reach * 1.28f;
        var baseColor = new Color("198779").Lerp(new Color("75ad28"), efficiency);
        var tip = index % 3 == 0 ? new Color("c3e947") : new Color("8deb85");
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        var last = Vector3.Zero;
        const int steps = 20;
        for (int i = 0; i <= steps; ++i)
        {
            float t = (float)i / steps;
            float curl = MathF.Sin(MathF.PI * t);
            var center = new Vector3(side * (reach * t * t + 0.09f * MathF.Sin(6 * t)), height * (t + 0.16f * curl),
                index * 0.092f * t + curl * 0.11f);
            var span = new Vector3(width, -side * width * t * 0.68f, 0.1f * MathF.Sin(5 * t + index))
                * MathF.Pow(Math.Max(0, curl), 0.76f);
            for (int j = -1; j <= 1; ++j)
            {
                surface.SetColor(baseColor.Lerp(tip, t * 0.83f + (j == 0 ? 0.17f : 0)).SrgbToLinear());
                surface.AddVertex(center + span * j - Vector3.Back * (Math.Abs(j) * curl * 0.09f));
            }

            if (i == 0)
                continue;

            for (int k = i * 3 - 3; k < i * 3 - 1; ++k)
            {
                surface.AddIndex(k);
                surface.AddIndex(k + 3);
                surface.AddIndex(k + 1);
                surface.AddIndex(k + 1);
                surface.AddIndex(k + 3);
                surface.AddIndex(k + 4);
            }

            if (i % 2 == 0)
            {
                var point = center + Vector3.Back * 0.018f;
                Rod(leaf, last, point, 0.022f - t * 0.016f, "def18b");
                last = point;
            }
        }

        surface.GenerateNormals();
        leaf.AddChild(new MeshInstance3D
        {
            Mesh = surface.Commit(),
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Roughness = 0.62f,
            },
        });
        return leaf;
    }

    private static Node3D MakeRoot(Node parent, int index)
    {
        var root = new Node3D();
        parent.AddChild(root);
        float side = index % 2 == 0 ? 1 : -1;
        var last = Vector3.Zero;
        for (int i = 1; i <= 8; ++i)
        {
            float t = i / 8.0f;
            var point = new Vector3((index * 0.42f + 0.12f) * side * t + 0.06f * MathF.Sin(i * 2 + index),
                -(1.62f - index * 0.15f) * t, 0);
            Rod(root, last, point, 0.04f - 0.029f * t, "fbe7a4");
            if (i > 1 && i < 8)
                Rod(root, point, point + new Vector3(i % 2 == 0 ? 0.19f : -0.19f, -0.24f, 0.1f), 0.012f, "edcf88");
            last = point;
        }

        return root;
    }

    private static void Rod(Node parent, Vector3 a, Vector3 b, float width, string color)
    {
        var line = Oval(parent, (a + b) / 2, new Vector3(width, a.DistanceTo(b) * 0.62f, width), color);
        line.Quaternion = new Quaternion(Vector3.Up, (b - a).Normalized());
    }

    private static MeshInstance3D Oval(Node parent, Vector3 position, Vector3 scale, string color)
    {
        var oval = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 12, Rings = 6 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(color) },
            Position = position,
            Scale = scale,
        };
        parent.AddChild(oval);
        return oval;
    }
}
