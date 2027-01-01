using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
///   Tissue shortcuts create ordinary editable types. They use the existing undo, cost and placement actions.
/// </summary>
public partial class MetaballBodyEditorComponent
{
    private readonly HashSet<CellType> quickTypes = new(ReferenceEqualityComparer.Instance);
    private readonly List<(MacroscopicMetaball Parent, Vector3 Point)> suggestions = new();
    private bool framedBody;
    private float suggestedSize;
    private float cameraTurn;

#pragma warning disable CA2213
    private Label? animalHint;
    private Label? animalStats;
    private Button? suggest;
    private Button? selectedPart;
    private DirectionalLight3D? fillLight;
#pragma warning restore CA2213

    internal string? AnimalSelection { get; private set; }

    internal AnimalBody DraftBody => new(editedMetaballs);

    internal bool SaveDraft(string path)
    {
        return editedMetaballs.Count > 0 && !HasIslands &&
            AnimalCollection.Remember(Editor.EditedSpecies, path, draft: editedMetaballs, skin: SkinType);
    }

    private void AddTissueShortcuts()
    {
        fillLight = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(24, -15, 0),
            LightColor = new Color("d4f5ff"),
            LightEnergy = 0.55f,
            Visible = false,
        };
        camera.AddChild(fillLight);
        var list = cellTypeSelectionList.GetParent();
        var box = new VBoxContainer();
        list.AddChild(box);
        list.MoveChild(box, 0);
        var title = new Label { Text = ClassroomPad.UsingPad ? "PAD_BODY_TOOLS" : "ANIMAL_TOOLS" };
        title.AddThemeColorOverride("font_color", new Color("95eed9"));
        title.AddThemeFontSizeOverride("font_size", 17);
        box.AddChild(title);
        var tools = new HBoxContainer();
        box.AddChild(tools);
        var frame = new Button
        {
            Text = "ANIMAL_FRAME",
            CustomMinimumSize = new Vector2(0, 35),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        frame.Pressed += FrameBody;
        tools.AddChild(frame);
        suggest = new Button
        {
            Text = "ANIMAL_ASSIST",
            Disabled = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        suggest.Pressed += PlaceSuggestion;
        tools.AddChild(suggest);
        AddViewControls(box);
        var previewFrame = new Button { Text = "ANIMAL_FRAME", CustomMinimumSize = new Vector2(0, 38) };
        previewFrame.Pressed += FrameBody;
        var appearance = creatureSkinTypeChoiceButton.GetParent().GetParent();
        appearance.AddChild(previewFrame);
        AddViewControls(appearance);
        var edit = new Button { Text = "ANIMAL_EDIT_BODY", CustomMinimumSize = new Vector2(0, 38) };
        edit.Pressed += () => SetSelectionMenuTab(nameof(SelectionMenuTab.Structure));
        appearance.AddChild(edit);
        var instructions = new Label { Text = "ANIMAL_PREVIEW", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        instructions.AddThemeFontSizeOverride("font_size", 16);
        appearance.AddChild(instructions);
        var grid = new GridContainer { Columns = 2 };
        box.AddChild(grid);
        foreach (var key in new[]
                 {
                     "tissueHead", "tissueEye", "tissueFin", "tissueTail", "tissueLeg", "tissueArm",
                     "tissueTentacle", "tissueGill", "tissueLongTail", "tissueJaw", "myofibril", "axon",
                 })
        {
            var part = SimulationParameters.Instance.GetOrganelleType(key);
            var button = new Button
            {
                Text = key switch
                {
                    "myofibril" => Tr("ANIMAL_MUSCLE"),
                    "axon" => Tr("ANIMAL_NERVE"),
                    _ => part.Name,
                },
                Icon = part.LoadedIcon,
                ExpandIcon = true,
                CustomMinimumSize = new Vector2(105, 39),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = Tr("CARD_" + part.UntranslatedName),
                Alignment = HorizontalAlignment.Left,
            };
            button.AddThemeFontSizeOverride("font_size", 16);
            button.AddThemeConstantOverride("icon_max_width", 26);
            button.Pressed += () =>
            {
                selectedPart = button;
                SelectTissue(key, button.Text);
            };
            grid.AddChild(button);
        }

        animalHint = new Label
        {
            Text = "ANIMAL_PLACE",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(205, 0),
        };
        animalHint.AddThemeFontSizeOverride("font_size", 15);
        box.AddChild(animalHint);
        animalStats = new Label();
        animalStats.AddThemeFontSizeOverride("font_size", 15);
        animalStats.AddThemeColorOverride("font_color", new Color("ffe2a5"));
        box.AddChild(animalStats);
    }

    private void FrameBody()
    {
        cameraTurn = 0;
        FitView();
    }

    private void AddViewControls(Node parent)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        foreach (int side in new[] { -1, 1 })
        {
            var turn = new Button
            {
                Text = side < 0 ? "ANIMAL_VIEW_LEFT" : "ANIMAL_VIEW_RIGHT",
                CustomMinimumSize = new Vector2(0, 32),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            turn.Pressed += () =>
            {
                cameraTurn += side * Mathf.Pi / 4;
                FitView();
            };
            row.AddChild(turn);
        }
    }

    private void FitView()
    {
        if (editedMetaballs.Count == 0 || !camera.Current)
            return;

        var first = editedMetaballs[0];
        var bounds = new Aabb(first.Position - Vector3.One * first.Radius, Vector3.One * first.Size);
        foreach (var ball in editedMetaballs)
        {
            float reach = ball.Radius;
            foreach (var part in ball.ModifiableCellType.Organelles)
            {
                float factor = part.Definition.InternalName switch
                {
                    "tissueLongTail" or "tissueTentacle" => 5.4f,
                    "tissueArm" or "tissueFin" or "tissueTail" => 3.1f,
                    "tissueLeg" or "tissueJaw" => 2.1f,
                    _ => 1,
                };
                reach = System.Math.Max(reach, ball.Radius * factor);
            }

            bounds = bounds.Expand(ball.Position - Vector3.One * reach).Expand(ball.Position + Vector3.One * reach);
        }

        float radius = System.Math.Max(1.25f, bounds.GetLongestAxisSize() * 0.5f);
        float distance = radius * 1.35f / Mathf.Sin(Mathf.DegToRad(camera.Fov / 2));
        camera.MaxDistance = System.Math.Max(camera.MaxDistance, distance * 2);
        camera.DefaultViewDistance = distance;
        camera.SidePresetViewDistances = distance;
        camera.DefaultXRotation = -0.28f;
        camera.DefaultYRotation = 2.16f + cameraTurn;
        camera.RotateAroundPoint = bounds.GetCenter() -
            Vector3.Right.Rotated(Vector3.Up, camera.DefaultYRotation) * (0.3f * radius);
        camera.ZoomSpeed = System.Math.Max(0.2f, distance * 0.065f);
        framedBody = camera.ResetCamera();
    }

    private void SelectTissue(string key, string name)
    {
        if (PreviewMode || MovingPlacedMetaball != null || !Editor.EditorReady)
        {
            animalHint!.Text = Tr("ANIMAL_END_PREVIEW");
            return;
        }

        var cells = Editor.EditedSpecies.ModifiableCellTypes;
        var match = cells.FirstOrDefault(type =>
        {
            var parts = GetEditedCellDataIfEdited(type).Organelles;
            return parts.Any(o => o.Definition.InternalName == key) && (key != "tissueEye" ||
                parts.All(o => o.Definition.InternalName != "tissueHead"));
        });
        if (match != null)
        {
            OnCellToPlaceSelected(match.CellTypeName);
        }
        else
        {
            // Prefer a general tissue so that a new foot does not inherit an unrelated head or fin.
            var source = cells.OrderBy(type => GetEditedCellDataIfEdited(type).Organelles.Count(o =>
                o.Definition.InternalName.StartsWith("tissue", System.StringComparison.Ordinal) ||
                o.Definition.InternalName is "axon" or "myofibril")).First();
            var tissue = (CellType)GetEditedCellDataIfEdited(source).Clone();
            tissue.SplitFromTypeName = source.CellTypeName;
            tissue.CellTypeName = name;
            tissue.Colour = tissue.Colour.Lerp(new Color(key switch
            {
                "tissueHead" => "e7a461",
                "tissueEye" => "69bce0",
                "tissueFin" => "51e0bd",
                "tissueTail" => "358db4",
                "tissueLeg" => "f8b66e",
                "tissueLongTail" => "55b49b",
                "tissueJaw" => "eea067",
                "tissueTentacle" => "c08ae6",
                "axon" => "eea3bf",
                _ => "f27f69",
            }), 0.62f);
            AnimalBody.AddPart(tissue, key);
            var data = new DuplicateDeleteCellTypeData(tissue, false);
            var action = new SingleEditorAction<DuplicateDeleteCellTypeData>(DuplicateCellType, DeleteCellType, data);
            EnqueueAction(new CombinedEditorAction(action));
            if (!cells.Any(t => ReferenceEquals(t, tissue)))
            {
                animalHint!.Text = Tr("ANIMAL_LOW_MP");
                return;
            }

            quickTypes.Add(tissue);
        }

        AnimalSelection = key;
        UpdateSuggestion();
        animalHint!.Text = Tr("ANIMAL_SELECTED").FormatSafe(name);
        if (ClassroomPad.SelectingButton)
        {
            suggest!.Disabled = false;
            suggest.GrabFocus();
        }
    }

    private void UpdateSuggestion()
    {
        suggestions.Clear();
        if (AnimalSelection == null || editedMetaballs.Count == 0)
            return;

        // Thrive's creatures face -Z. Find an exposed parent along the intended direction,
        // taking its radius into account even on a very uneven body.
        Vector3 direction = AnimalSelection switch
        {
            "tissueHead" => Vector3.Forward,
            "tissueEye" => new Vector3(0.63f, 0.35f, -1),
            "tissueJaw" => new Vector3(0, -0.38f, -1),
            "tissueTail" or "tissueLongTail" => Vector3.Back,
            "tissueLeg" => new Vector3(0.72f, -1, 0.18f),
            "tissueArm" or "tissueTentacle" => new Vector3(1, -0.24f, -0.52f),
            "tissueFin" => new Vector3(1, 0, 0.32f),
            "tissueGill" => new Vector3(1, 0.22f, -0.72f),
            _ => Vector3.Up,
        };
        float factor = AnimalSelection switch
        {
            "tissueHead" => 0.78f,
            "tissueEye" or "tissueGill" => 0.32f,
            "tissueTail" or "tissueLongTail" => 0.59f,
            _ => 0.47f,
        };
        suggestedSize = Mathf.Clamp(editedMetaballs.Max(b => b.Size) * factor,
            Constants.METABALL_MIN_SIZE, Constants.METABALL_MAX_SIZE);
        var body = editedMetaballs.Where(b => !b.ModifiableCellType.Organelles.Any(o =>
            o.Definition.InternalName is "tissueFin" or "tissueLeg" or "tissueArm" or "tissueEye" or
                "tissueGill" or "tissueTentacle" or "tissueJaw" or "tissueTail" or "tissueLongTail")).ToList();
        if (body.Count == 0)
            body.AddRange(editedMetaballs);

        Suggest(direction.Normalized());
        if (direction.X > 0)
            Suggest(direction.Normalized() * new Vector3(-1, 1, 1));

        suggest!.Text = suggestions.Count > 1 ? "ANIMAL_PAIR" : "ANIMAL_ASSIST";

        void Suggest(Vector3 axis)
        {
            var parent = body.MaxBy(b => b.Position.Dot(axis) + b.Radius)!;
            var point = parent.Position + axis * parent.Radius;

            // Avoid stacking another pair directly on top of a previous suggestion.
            for (int i = 0; i < 6; ++i)
            {
                var target = FinalMetaballPosition(point, parent, suggestedSize);
                if (editedMetaballs.All(b => b.Position.DistanceTo(target) >= 0.7f * (b.Radius + suggestedSize / 2)))
                    break;

                var turnAxis = Mathf.Abs(axis.X) < 0.05f ? Vector3.Up : Vector3.Right;
                point = parent.Position + axis.Rotated(turnAxis, (i % 2 == 0 ? 1 : -1) * (i / 2 + 1) * 0.5f) *
                    parent.Radius;
            }

            suggestions.Add((parent, point));
        }
    }

    private void ShowSuggestion()
    {
        var cell = CellTypeFromName(activeActionName!);
        isPlacementProbablyValid = true;
        foreach (var (parent, point) in suggestions)
            RenderHighlightedMetaball(point, parent, cell, suggestedSize);
    }

    private void PlaceSuggestion()
    {
        if (PreviewMode || AnimalSelection == null || activeActionName == null || !Editor.EditorReady ||
            MovingPlacedMetaball != null || editedMetaballs.Count == 0)
        {
            return;
        }

        UpdateSuggestion();
        var cell = CellTypeFromName(activeActionName);
        var placements = new List<EditorAction>();
        foreach (var (parent, point) in suggestions)
        {
            var action = CreatePlaceActionIfPossible(cell, point, suggestedSize, parent);
            if (action == null)
                return;

            placements.Add(action);
        }

        if (!EnqueueAction(new CombinedEditorAction(placements)))
        {
            animalHint!.Text = Tr("ANIMAL_LOW_MP");
            return;
        }

        ClearSelectedAction();
        animalHint!.Text = Tr("ANIMAL_ADDED");
        if (ClassroomPad.SelectingButton)
            selectedPart?.GrabFocus();

        framedBody = false;
    }

    private void RefreshAnimalStats()
    {
        if (animalStats == null || editedMetaballs == null)
            return;

        var body = DraftBody;
        float muscle = 0;
        float neural = 0;
        foreach (var ball in editedMetaballs)
        {
            if (ball.ModifiableCellType.IsMuscularTissueType())
                muscle += ball.GetVolume(Editor.EditedSpecies.Scale);

            if (ball.ModifiableCellType.IsBrainTissueType())
                neural += ball.GetVolume(Editor.EditedSpecies.Scale);
        }

        animalStats.Text = Tr("ANIMAL_DRAFT").FormatSafe(body.Speed(true, muscle), body.Speed(false, muscle),
            body.Reach, neural, Constants.BRAIN_POWER_REQUIRED_FOR_AWAKENING);
    }
}
