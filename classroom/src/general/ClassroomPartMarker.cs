using Godot;

/// <summary>
///   A short-lived, click-through guide. Follow the camera while the player looks for existing parts.
/// </summary>
public partial class ClassroomPartMarker : Control
{
    private readonly Color gold = new(1, 0.84f, 0.32f);

    // Borrowed from the active editor.
#pragma warning disable CA2213
    private CellEditorComponent cell = null!;
    private MicrobePartSelection? tile;
    private OrganelleDefinition part = null!;
    private ScrollContainer? scroll;
#pragma warning restore CA2213
    private double elapsed;

    public override void _Process(double delta)
    {
        elapsed += delta;
        if (elapsed > 7 || !IsInstanceValid(cell) || !cell.ShowingClassroomParts ||
            (tile != null && (!IsInstanceValid(tile) || cell.ActiveActionName != part.InternalName)))
        {
            QueueFree();
            return;
        }

        // The collapsible group may still be growing on the first layout pass.
        if (tile != null && scroll != null && elapsed < 0.5)
            scroll.EnsureControlVisible(tile);

        QueueRedraw();
    }

    public override void _Draw()
    {
        if (tile != null)
        {
            if (!IsInstanceValid(tile) || !tile.IsVisibleInTree())
                return;

            var rect = tile.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, tile.Size);
            if (scroll != null)
                rect = rect.Intersection(scroll.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, scroll.Size));

            if (rect.HasArea())
                DrawRect(rect.Grow(-2), gold, false, 4);
            return;
        }

        var camera = GetViewport().GetCamera3D();
        if (camera == null || !IsInstanceValid(cell))
            return;

        foreach (var organelle in cell.GetLatestEditedOrganelles())
        {
            if (organelle.Definition != part)
                continue;

            var point = Hex.AxialToCartesian(organelle.Position);
            var center = camera.UnprojectPosition(point);
            var radius = center.DistanceTo(camera.UnprojectPosition(point + Vector3.Right * 0.62f));
            DrawArc(center, radius, 0, Mathf.Tau, 40, Colors.Black, 6, true);
            DrawArc(center, radius, 0, Mathf.Tau, 40, gold, 3, true);
        }
    }

    internal void Start(CellEditorComponent editor, MicrobePartSelection? target, OrganelleDefinition definition,
        bool remove)
    {
        cell = editor;
        tile = target;
        part = definition;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        for (var parent = tile?.GetParent(); parent != null; parent = parent.GetParent())
        {
            if (parent is ScrollContainer container)
            {
                scroll = container;
                break;
            }
        }

        var hint = new Label
        {
            Text = string.Format(Tr(remove ? "RESIST_RING" : "RESIST_PLACE"), part.NameWithoutSpecialCharacters),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        hint.AddThemeFontSizeOverride("font_size", 18);
        hint.AddThemeColorOverride("font_color", gold);
        hint.AddThemeColorOverride("font_outline_color", Colors.Black);
        hint.AddThemeConstantOverride("outline_size", 6);
        AddChild(hint);
        hint.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        hint.Position += new Vector2(0, 35);
    }
}
