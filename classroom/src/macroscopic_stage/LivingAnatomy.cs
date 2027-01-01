using System;
using System.Collections.Generic;
using Godot;

/// <summary>
///   Articulated tissue details shared by the body preview and the playable creature.
///   Each local frame follows a placed tissue, including asymmetric and repeated limbs.
/// </summary>
public partial class LivingAnatomy : Node3D
{
    private readonly List<Joint> joints = new();
    private readonly Dictionary<Color, SphereMesh> shapes = new();
    private float clock;
    private float effort;
    private int lastHash;
    private CellType? previewType;
    private float previewSize;
    private float previewAlpha = 1;
    private int previewSide;

    private enum Motion
    {
        Stride,
        Knee,
        Sway,
        Paddle,
        Feel,
    }

    public AnimalBody? Body { get; private set; }
    public bool Structural { get; init; }
    internal bool ShowTissues { get; set; }

    public void ShowPlacement(MacroscopicMetaball ball, float alpha)
    {
        int side = ball.Position.X < 0 ? -1 : 1;
        Vector3 offset = Vector3.Right * (side * 0.01f);
        Position = ball.Position - offset;
        Show();
        if (previewType == ball.ModifiableCellType && Mathf.IsEqualApprox(previewSize, ball.Size) &&
            Mathf.IsEqualApprox(previewAlpha, alpha) && side == previewSide)
        {
            return;
        }

        previewType = ball.ModifiableCellType;
        previewSide = side;
        previewSize = ball.Size;
        previewAlpha = alpha;
        Build(new[] { new MacroscopicMetaball(previewType) { Size = ball.Size, Position = offset } });
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!IsVisibleInTree() || joints.Count == 0)
            return;

        var creature = GetParent().GetParentOrNull<MacroscopicCreature>();
        var walking = creature?.MovementMode == MovementMode.Walking;
        float speed = creature?.LinearVelocity.Length() ?? 2;
        effort = float.Lerp(effort, Math.Min(1, speed * 0.23f), Math.Min(1, (float)delta * 6));
        clock = (clock + (float)delta * (1.9f + effort * 6.2f)) % (MathF.Tau * 20);
        foreach (var joint in joints)
        {
            float phase = clock + joint.Phase;
            float swing = MathF.Sin(phase);
            float movement = joint.Kind switch
            {
                Motion.Stride => walking ? effort * swing : 0.35f + swing * effort * 0.22f,
                Motion.Knee => walking ? Math.Max(0, MathF.Cos(phase)) * effort : 0.3f,
                Motion.Paddle => swing * (walking ? 0.12f : 0.18f + effort),
                Motion.Feel => MathF.Sin(phase * 0.5f) * 0.65f + swing * 0.25f,
                _ => swing * (0.12f + effort),
            };
            joint.Pivot.Rotation = joint.Rest + joint.Axis * movement;
        }
    }

    public void Build(IReadOnlyList<MacroscopicMetaball> layout)
    {
        var hash = default(HashCode);
        hash.Add(previewAlpha);
        hash.Add(ShowTissues);
        foreach (var ball in layout)
        {
            hash.Add(ball.Position);
            hash.Add(ball.Size);
            hash.Add(ball.Colour);
            foreach (var organelle in ball.ModifiableCellType.Organelles)
                hash.Add(organelle.Definition.InternalName);
        }

        var key = hash.ToHashCode();
        if (key == lastHash && Body != null)
            return;

        lastHash = key;
        joints.Clear();
        ReleaseShapes();
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        Body = new AnimalBody(layout);
        foreach (var ball in layout)
        {
            var colour = ball.Colour.Lerp(new Color(0.5f, 0.83f, 0.82f), 0.18f);
            colour.A = 1;
            float side = ball.Position.X < 0 ? -1 : 1;
            float phase = (side < 0 ? MathF.PI : 0) + ball.Position.Z * 1.8f;
            float size = Math.Clamp(ball.Radius, 0.32f, 1.5f);
            var anchor = Pivot(this, ball.Position);
            if (Structural && ball.ModifiableParent is { } parent)
            {
                Segment(this, parent.Position, ball.Position, Math.Min(parent.Radius, ball.Radius) * 0.65f,
                    colour.Lerp(parent.Colour, 0.4f));
            }

            anchor.Scale = Vector3.One * size;
            float radius = ball.Radius / size;
            var face = Pivot(anchor, Vector3.Zero);
            face.Rotation = Vector3.Up * Math.Clamp(-ball.Position.X * 0.32f, -0.85f, 0.85f);
            foreach (var organelle in ball.ModifiableCellType.Organelles)
            {
                switch (organelle.Definition.InternalName)
                {
                    case "tissueHead":
                        Head(face, radius, colour);
                        break;
                    case "tissueEye":
                        Eyes(face, radius);
                        break;
                    case "tissueJaw":
                        Jaw(face, radius, colour);
                        break;
                    case "tissueLongTail":
                        LongTail(anchor, radius, colour);
                        break;
                    case "tissueTail":
                        Tail(anchor, radius, colour);
                        break;
                    case "tissueFin":
                        Fin(anchor, radius, colour, side);
                        break;
                    case "tissueLeg":
                        Leg(anchor, (ball.Position.Y + Body.Lift) / size, colour, side, phase);
                        break;
                    case "tissueArm":
                        Arm(anchor, radius, colour, side, phase);
                        break;
                    case "tissueTentacle":
                        Tentacle(anchor, radius, colour, side, phase);
                        break;
                    case "tissueGill":
                        Gills(anchor, radius, colour);
                        break;
                    case "myofibril" when Structural || ShowTissues:
                        for (int i = -2; i <= 2; ++i)
                        {
                            Oval(anchor, new Vector3(0.29f * i, 0.82f - 0.07f * i * i, 0) * radius,
                                new Vector3(0.15f, 0.22f, 1.08f) * radius, new Color("f68164"));
                        }

                        break;
                    case "axon" when Structural || ShowTissues:
                        for (int i = 0; i < 6; ++i)
                        {
                            var axis = Vector3.Right.Rotated(Vector3.Up, i * MathF.Tau / 6);
                            var start = Vector3.Up * radius;
                            var end = (axis * 0.93f + Vector3.Up * 0.55f) * radius;
                            Segment(anchor, start, end, 0.08f * radius, new Color("ffc65a"));
                            Oval(anchor, end, Vector3.One * (0.14f * radius), new Color("ffdc84"));
                        }

                        break;
                }
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            joints.Clear();
            ReleaseShapes();
        }

        base.Dispose(disposing);
    }

    private static Node3D Pivot(Node3D parent, Vector3 position)
    {
        var node = new Node3D { Position = position };
        parent.AddChild(node);
        return node;
    }

    private void ReleaseShapes()
    {
        foreach (var mesh in shapes.Values)
        {
            if (!IsInstanceValid(mesh))
                continue;

            mesh.Material?.Dispose();
            mesh.Dispose();
        }

        shapes.Clear();
    }

    private Node3D Hinge(Node3D parent, Vector3 offset, Vector3 axis, float phase, Motion kind)
    {
        var pivot = Pivot(parent, offset);
        joints.Add(new Joint(pivot, pivot.Rotation, axis, phase, kind));
        return pivot;
    }

    private void Oval(Node3D parent, Vector3 centre, Vector3 radii, Color colour, float tilt = 0)
    {
        if (!shapes.TryGetValue(colour, out var mesh))
        {
            mesh = new SphereMesh
            {
                RadialSegments = 16,
                Rings = 9,
                Radius = 1,
                Height = 2,
                Material = new StandardMaterial3D { AlbedoColor = colour, Roughness = 0.48f },
            };
            shapes.Add(colour, mesh);
        }

        parent.AddChild(new MeshInstance3D
        {
            Position = centre, Mesh = mesh, Rotation = new Vector3(tilt, 0, 0), Scale = radii,
            Transparency = 1 - previewAlpha,
        });
    }

    private void Segment(Node3D parent, Vector3 a, Vector3 b, float width, Color colour)
    {
        var joint = Pivot(parent, (a + b) * 0.5f);
        joint.Quaternion = new Quaternion(Vector3.Up, (b - a).Normalized());
        Oval(joint, Vector3.Zero, new Vector3(width, a.DistanceTo(b) * 0.6f + width * 0.3f, width), colour);
    }

    private void Head(Node3D root, float r, Color colour)
    {
        Oval(root, new Vector3(0, 0, -0.27f) * r, new Vector3(1.04f, 0.96f, 0.97f) * r, colour);
        Oval(root, new Vector3(0, -0.26f, -0.92f) * r, new Vector3(0.72f, 0.36f, 0.55f) * r,
            colour.Lightened(0.25f));
        Oval(root, new Vector3(0, -0.32f, -1.4f) * r, new Vector3(0.36f, 0.044f, 0.08f) * r,
            colour.Darkened(0.75f));
    }

    private void Eyes(Node3D root, float r)
    {
        for (int i = -1; i <= 1; i += 2)
        {
            var socket = Pivot(root, new Vector3(0.73f * i, 0.39f, -0.61f) * r);
            socket.Rotation = new Vector3(0, -i * 0.85f, 0);
            Oval(socket, Vector3.Zero, Vector3.One * 0.32f, new Color("f0f9df"));
            Oval(socket, Vector3.Forward * 0.2f, new Vector3(0.235f, 0.235f, 0.156f), new Color("efa742"));
            Oval(socket, Vector3.Forward * 0.31f, Vector3.One * 0.145f, new Color("102337"));
            Oval(socket, new Vector3(0.05f, 0.08f, -0.42f), Vector3.One * 0.051f, Colors.White);
        }
    }

    private void Jaw(Node3D root, float r, Color colour)
    {
        var lower = Hinge(root, Vector3.Down * 0.28f, Vector3.Left * 0.18f, 0, Motion.Feel);
        Oval(root, new Vector3(0, 0.08f, -r), new Vector3(0.77f, 0.42f, 1.32f), colour);
        Oval(lower, new Vector3(0, -0.29f, -r), new Vector3(0.64f, 0.2f, 1.18f), colour.Lightened(0.35f));
        for (int side = -1; side <= 1; side += 2)
        {
            Oval(root, new Vector3(0.28f * side, 0.32f, -r - 0.86f), new Vector3(0.1f, 0.09f, 0.11f),
                colour.Darkened(0.81f));
            for (int i = 0; i < 4; ++i)
            {
                var tooth = new Vector3((0.57f - i * 0.065f) * side, -0.22f, -r - 0.27f * i);
                Oval(root, tooth, new Vector3(0.08f, 0.19f, 0.088f), new Color("f6eccb"));
            }
        }
    }

    private void LongTail(Node3D root, float r, Color colour)
    {
        var segment = Pivot(root, Vector3.Back * r * 0.36f);
        for (int i = 0; i < 10; ++i)
        {
            float thickness = 0.72f - i * 0.068f;
            segment = Hinge(segment, Vector3.Back * 0.5f,
                new Vector3(0.035f, 0.13f, 0), -i * 0.45f, Motion.Sway);
            Oval(segment, Vector3.Zero, new Vector3(thickness, thickness * 1.15f, 0.62f),
                colour.Lightened(i * 0.028f));
            if (i < 7)
            {
                Oval(segment, Vector3.Up * (thickness * 1.36f), new Vector3(0.08f, thickness * 0.78f, 0.16f),
                    colour.Darkened(0.29f), 0.44f);
            }
        }
    }

    private void Tail(Node3D root, float r, Color colour)
    {
        var part = Hinge(root, Vector3.Back * (r * 0.5f), Vector3.Up * 0.42f, 0, Motion.Paddle);
        for (int i = 0; i < 3; ++i)
        {
            Oval(part, Vector3.Back * 0.36f, new Vector3(0.61f - i * 0.18f, 0.74f - i * 0.18f, 0.78f),
                colour.Lightened(i * 0.07f));
            part = Hinge(part, Vector3.Back * 0.7f, Vector3.Up * 0.29f, -0.75f * (i + 1), Motion.Paddle);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            Oval(part, new Vector3(0, side * 0.46f, 0.46f), new Vector3(0.13f, 0.42f, 1.15f),
                colour.Lightened(0.24f), -0.84f * side);
            Segment(part, Vector3.Zero, new Vector3(0, side * 1.33f, 1.1f), 0.065f, colour);
        }
    }

    private void Fin(Node3D root, float r, Color colour, float side)
    {
        var baseJoint = Hinge(root, Vector3.Right * (side * r * 0.5f), Vector3.Back * (side * 0.54f), 0,
            Motion.Paddle);
        for (int i = 0; i < 6; ++i)
        {
            var tip = new Vector3(side * (2.7f - i * 0.23f), -0.16f + i * 0.05f, 0.1f + i * 0.48f);
            var blade = Pivot(baseJoint, tip * 0.5f);
            blade.Quaternion = new Quaternion(Vector3.Right, tip.Normalized());
            Oval(blade, Vector3.Zero, new Vector3(tip.Length() * 0.56f, 0.095f, 0.39f),
                colour.Lightened(i * 0.065f));
            Segment(baseJoint, Vector3.Up * 0.05f, tip, 0.045f, colour.Darkened(0.12f));
        }
    }

    private void Leg(Node3D root, float height, Color colour, float side, float phase)
    {
        var hip = Hinge(root, Vector3.Zero, Vector3.Right * 0.56f, phase, Motion.Stride);
        float h = Math.Max(0.8f, height - 0.15f);
        var bend = new Vector3(side * 0.57f, -h * 0.48f, -0.36f);
        Segment(hip, Vector3.Zero, bend, 0.48f, colour);
        var knee = Hinge(hip, bend, Vector3.Left * 0.78f, phase, Motion.Knee);
        var ankle = new Vector3(side * 0.12f, -h * 0.52f, 0.44f);
        Segment(knee, Vector3.Zero, ankle, 0.29f, colour.Darkened(0.12f));
        Oval(knee, ankle + Vector3.Forward * 0.26f, new Vector3(0.39f, 0.18f, 0.65f), colour);
        for (int i = -1; i <= 1; ++i)
            Segment(knee, ankle, ankle + new Vector3(i * 0.36f, 0, -1), 0.11f, colour.Lightened(0.35f));
    }

    private void Arm(Node3D root, float r, Color colour, float side, float phase)
    {
        var shoulder = Hinge(root, Vector3.Right * (r * side * 0.55f), Vector3.Right * 0.44f, phase, Motion.Feel);
        var elbow = new Vector3(side * 1.22f, -0.76f, 0.14f);
        var wrist = elbow + new Vector3(side * 0.6f, -0.42f, -1.35f);
        Segment(shoulder, Vector3.Zero, elbow, 0.34f, colour);
        Segment(shoulder, elbow, wrist, 0.29f, colour.Lightened(0.12f));
        for (int i = -1; i <= 1; i += 2)
        {
            var claw = Hinge(shoulder, wrist, Vector3.Up * (i * 0.24f), 0, Motion.Feel);
            var tip = new Vector3(i * 0.32f, 0, -0.52f);
            Segment(claw, Vector3.Zero, tip, 0.17f, colour);
            Segment(claw, tip, new Vector3(i * 0.15f, 0, -0.92f), 0.11f, colour.Lightened(0.37f));
        }
    }

    private void Tentacle(Node3D root, float r, Color colour, float side, float phase)
    {
        var anchor = Pivot(root, Vector3.Right * (side * 0.6f * r));
        anchor.Rotation = new Vector3(-0.38f, -side * 0.86f, 0);
        for (int i = 0; i < 8; ++i)
        {
            anchor = Hinge(anchor, Vector3.Forward * 0.45f, new Vector3(0.29f, 0.24f * side, 0),
                phase - i * 0.53f, Motion.Feel);
            float radius = 0.35f - i * 0.036f;
            Oval(anchor, Vector3.Zero, new Vector3(radius, radius, 0.44f), colour.Lightened(i * 0.05f));
            Oval(anchor, Vector3.Down * radius, Vector3.One * (radius * 0.51f), new Color("ffe0ae"));
        }
    }

    private void Gills(Node3D root, float r, Color colour)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var fan = Hinge(root, Vector3.Right * (r * side * 0.7f), Vector3.Up * 0.17f, 0, Motion.Feel);
            for (int i = -1; i <= 1; ++i)
            {
                Segment(fan, Vector3.Zero, new Vector3(0.73f * side, 0.59f * i, 0.85f), 0.14f,
                    colour.Lerp(new Color("ff8589"), 0.76f));
            }
        }
    }

    private readonly record struct Joint(Node3D Pivot, Vector3 Rest, Vector3 Axis, float Phase, Motion Kind);
}
