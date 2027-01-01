using System;
using System.Collections.Generic;
using System.Linq;
using Arch.Core.Extensions;
using Components;
using Godot;

/// <summary>
///   A pauseable pocket microscope, field notebook and question panel. The stage and editor
///   each own one instance so that we never keep a player entity alive across scene changes.
/// </summary>
public partial class ClassroomGuide : CanvasLayer
{
    private const string PauseLock = "classroomObservation";
    private const string CollectionFile = "user://classroom_discoveries.cfg";
    private const string VoiceFile = "user://classroom_voice.cfg";

    private static int answerSpeed = 150;

    private readonly ClassroomDictation dictation = new();
    private readonly HashSet<string> discoveries = new();
    private readonly HashSet<string> lastParts = new();
    private readonly ClassroomSpeaker speaker = new();

#pragma warning disable CA2213
    private readonly ColorRect cover = new()
    {
        Color = new Color(0.01f, 0.04f, 0.09f, 0.22f),
        Visible = false,
    };

    private readonly VBoxContainer body = new();
    private readonly Label heading = LabelFor(24);
    private readonly Label description = LabelFor(19);
    private readonly Label details = LabelFor(16);
    private readonly Label source = LabelFor(15);
    private readonly LineEdit input = new() { MaxLength = 120, PlaceholderText = "GUIDE_TYPE" };
    private readonly TextureRect illustration = new()
    {
        CustomMinimumSize = new Vector2(56, 56),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
    };

    private readonly HBoxContainer actions = new();
    private readonly OptionButton speed = new();
    private readonly CheckBox includePicture = new() { Text = "GUIDE_SCREENSHOT", ButtonPressed = true };
    private readonly HBoxContainer questions = new();
    private readonly ScrollContainer shelf = new() { CustomMinimumSize = new Vector2(0, 176) };
    private readonly GridContainer catalogue = new()
    {
        Columns = 2,
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
    };
    private MicrobeStage? stage;
    private Button observeButton = null!;
    private MicrobeEditor? editor;
    private Button shield = null!;
    private Button experiment = null!;
    private Button? toolbar;
    private Button askButton = null!;
    private Button sendButton = null!;
    private Button closeButton = null!;
    private Control? previousFocus;
    private bool showingPadHints;
#pragma warning restore CA2213

    private Dictionary<string, object> snapshot = new();
    private byte[]? picture;
    private string? lastGoal;
    private int generation = -1;
    private int? startingSugar;
    private int startingEnergy;
    private float? originalHeight;
    private bool previousCameraMode;
    private bool awaitingAnswer;
    private bool composing;
    private bool displayingReply;
    private bool ownsLock;
    private double reviewDelay;

    /// <summary>
    ///   Shared by successive generations, restricted to the classroom process.
    /// </summary>
    public static bool SafeExploration { get; private set; } = true;

    public override void _EnterTree()
    {
        base._EnterTree();
        CurrentGuide = this;
        InputManager.RegisterReceiver(this);
        reviewDelay = 1;
    }

    public override void _ExitTree()
    {
        StopPlant();
        if (CurrentGuide == this)
            CurrentGuide = null;

        Close();
        InputManager.UnregisterReceiver(this);
        base._ExitTree();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
            dictation.End();
    }

    public override void _Ready()
    {
        base._Ready();
        Layer = 95;
        ProcessMode = ProcessModeEnum.Always;
        stage = GetParent() as MicrobeStage;
        editor = GetParent() as MicrobeEditor;
        speaker.Message += OnMessage;
        using var file = new ConfigFile();
        if (file.Load(CollectionFile) == Error.Ok && file.HasSection("parts"))
            discoveries.UnionWith(file.GetSectionKeys("parts"));

        if (stage != null || GetParent() is MulticellularEditor)
        {
            var top = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            top.AddThemeConstantOverride("margin_top", stage != null ? 38 : 82);
            AddChild(top);
            top.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
            toolbar = MakeButton("GUIDE_OPEN", OpenBook);
            toolbar.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
            toolbar.AddThemeFontSizeOverride("font_size", 15);
            top.AddChild(toolbar);
        }

        AddChild(cover);
        cover.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var space = new MarginContainer();
        space.AddThemeConstantOverride("margin_right", 20);
        cover.AddChild(space);
        space.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer
        {
            Theme = GD.Load<Theme>("res://src/gui_common/thrive_theme.tres"),
            CustomMinimumSize = new Vector2(482, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        var style = new StyleBoxFlat { BgColor = new Color(0.025f, 0.115f, 0.17f, 0.99f) };
        style.SetCornerRadiusAll(18);
        style.SetContentMarginAll(18);
        style.SetBorderWidthAll(2);
        style.BorderColor = new Color(0.27f, 0.76f, 0.74f);
        panel.AddThemeStyleboxOverride("panel", style);
        space.AddChild(panel);
        panel.AddChild(body);
        body.AddThemeConstantOverride("separation", 10);

        var nav = new HBoxContainer();
        body.AddChild(nav);
        observeButton = MakeButton("GUIDE_OBSERVE", Observe);
        nav.AddChild(observeButton);
        nav.AddChild(MakeButton("GUIDE_ALBUM", Album));
        askButton = MakeButton("GUIDE_ASK", Compose);
        closeButton = MakeButton("GUIDE_CLOSE", Close);
        nav.AddChild(askButton);
        nav.AddChild(closeButton);
        var title = new HBoxContainer();
        title.AddChild(illustration);
        heading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        title.AddChild(heading);
        body.AddChild(title);
        MakeGrowthButtons();
        heading.AddThemeColorOverride("font_color", new Color(0.53f, 1, 0.88f));
        details.AddThemeColorOverride("font_color", new Color(1, 0.84f, 0.51f));
        body.AddChild(details);
        body.AddChild(description);
        body.AddChild(resistanceChoices);
        resistanceChoices.Hide();
        body.AddChild(shelf);
        shelf.AddChild(catalogue);
        body.AddChild(actions);
        actions.AddChild(MakeButton("GUIDE_READ", Read));
        shield = MakeButton("GUIDE_SAFE", ToggleProtection);
        experiment = MakeButton("GUIDE_START_TEST", Record);
        actions.AddChild(shield);
        actions.AddChild(experiment);
        body.AddChild(questions);
        input.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        input.TextSubmitted += Ask;
        questions.AddChild(input);
        sendButton = MakeButton("GUIDE_SEND", () => Ask(input.Text));
        questions.AddChild(sendButton);
        body.AddChild(options);
        options.AddChild(MakeButton("GUIDE_OFFLINE", Listen));
        includePicture.AddThemeFontSizeOverride("font_size", 16);
        options.AddChild(includePicture);
        speed.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        options.AddChild(speed);
        using var settings = new ConfigFile();
        if (settings.Load(VoiceFile) == Error.Ok)
            answerSpeed = settings.GetValue("speech", "percent", 150).AsInt32();

        foreach (var percent in new[] { 75, 100, 125, 150, 175, 200 })
            speed.AddItem(Tr("GUIDE_SPEED").FormatSafe(percent / 100.0), percent);

        if (speed.GetItemIndex(answerSpeed) < 0)
            answerSpeed = 150;

        speed.Select(speed.GetItemIndex(answerSpeed));
        speed.ItemSelected += SetSpeed;
        source.AddThemeColorOverride("font_color", new Color(0.66f, 0.82f, 0.9f));
        body.AddChild(source);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (showingPadHints != ClassroomPad.UsingPad)
        {
            showingPadHints = ClassroomPad.UsingPad;
            if (toolbar != null)
                toolbar.Text = showingPadHints ? "PAD_OPEN" : "GUIDE_OPEN";

            askButton.Text = showingPadHints ? "PAD_ASK" : "GUIDE_ASK";
            sendButton.Text = showingPadHints ? "PAD_SEND" : "GUIDE_SEND";
            closeButton.Text = showingPadHints ? "PAD_CLOSE" : "GUIDE_CLOSE";
            if (composing)
                description.Text = Tr(showingPadHints ? "PAD_IME" : "GUIDE_IME");
        }

        dictation.Tick(input, delta);
        speaker.Poll();
        UpdateGrowthHint();
        if (awaitingAnswer && !speaker.Busy)
            OnMessage("error", Tr("GUIDE_UNAVAILABLE"));

        if (GetParent() is MacroscopicStage { Player: { Anatomy: { } animal } player } &&
            !cover.Visible && generation != player.Species.Generation)
        {
            var gain = generation < 0 ? null : animal.Parts.FirstOrDefault(p => !lastParts.Contains(p));
            generation = player.Species.Generation;
            lastParts.Clear();
            lastParts.UnionWith(animal.Parts);
            SaveDiscoveries();
            if (gain != null && !speaker.Busy)
            {
                var part = SimulationParameters.Instance.GetOrganelleType(gain);
                speaker.Start("auto", part.NameWithoutSpecialCharacters + "。" + Tr("CARD_" + part.UntranslatedName));
            }
        }

        if (stage == null || cover.Visible || plantWorld != null || stage.CurrentGame == null || !stage.HasAlivePlayer ||
            stage.MovingToEditor)
        {
            return;
        }

        reviewDelay -= delta;
        if (reviewDelay > 0)
            return;

        reviewDelay = 0.5;
        if (stage.GameWorld.PlayerSpecies is MicrobeSpecies species && generation != species.Generation)
        {
            var returning = generation >= 0;
            generation = species.Generation;
            var parts = species.Organelles.Organelles.Select(p => p.Definition).Distinct().ToList();
            var gained = parts.Where(p => !lastParts.Contains(p.InternalName)).ToList();
            lastParts.Clear();
            lastParts.UnionWith(parts.Select(p => p.InternalName));
            SaveDiscoveries();

            if (returning)
            {
                Open();
                if (gained.Count > 0)
                {
                    Card(gained[0]);
                    details.Text = Tr("GUIDE_GAINED") + string.Join("、", gained.Select(p => p.Name));
                }
                else
                {
                    Page("GUIDE_GENERATION", "GUIDE_COMPARE");
                    details.Text = Tr("GUIDE_TRY");
                }

                speaker.Start("auto", details.Text + "。" + description.Text);
                return;
            }
        }

        var goal = stage.HUD.LessonGoal;
        if (goal != null && goal != lastGoal && !speaker.Busy)
        {
            lastGoal = goal;
            speaker.Start("auto", Tr(goal));
        }
    }

    [RunOnKeyDown("classroom_pad_guide", OnlyUnhandled = false, Priority = 500)]
    public bool PadGuide()
    {
        return GetParent() is MicrobeStage or MacroscopicStage && ToggleGuide();
    }

    [RunOnKeyDown("classroom_guide", RunWhilePaused = true, OnlyUnhandled = false, Priority = 500)]
    public bool ToggleGuide()
    {
        if (ClassroomSlots.Active)
            return true;

        if (GetParent() is LifeClassroom { Visible: false } or LifeClassroom { ViewingFilm: true })
            return false;

        if (cover.Visible)
        {
            Close();
        }
        else
        {
            OpenBook();
        }

        return true;
    }

    [RunOnKeyChange("classroom_question", RunWhilePaused = true, OnlyUnhandled = false, Priority = 500)]
    public bool AskByVoice(bool down)
    {
        if (ClassroomSlots.Active)
            return true;

        if (!down)
        {
            dictation.End();
            return false;
        }

        if (GetParent() is LifeClassroom { Visible: false } or LifeClassroom { ViewingFilm: true })
            return false;

        Compose();
        dictation.Begin();
        return true;
    }

    [RunOnKeyDown("classroom_pad_a", RunWhilePaused = true, OnlyUnhandled = false, Priority = 1050)]
    public bool SendFromController()
    {
        if (!composing || !input.HasFocus() || !ClassroomPad.SelectingButton)
            return false;

        Ask(input.Text);
        return true;
    }

    [RunOnKeyDown("ui_cancel", RunWhilePaused = true, OnlyUnhandled = false, Priority = 1000)]
    public bool CancelGuide()
    {
        if (!cover.Visible && plantWorld != null)
        {
            LeavePlant();
            return true;
        }

        if (!cover.Visible)
            return false;

        Close();
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            speaker.Dispose();

        base.Dispose(disposing);
    }

    private static Label LabelFor(int size)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeConstantOverride("line_spacing", 4);
        return label;
    }

    private static Button MakeButton(string key, Action pressed)
    {
        var button = new Button
        {
            Text = key,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 38),
        };
        button.AddThemeFontSizeOverride("font_size", 17);
        button.Connect(Button.SignalName.Pressed, Callable.From(pressed));
        return button;
    }

    private static int Percent(float value, float capacity)
    {
        return capacity <= 0 ? 0 : Math.Clamp((int)Math.Round(100 * value / capacity), 0, 100);
    }

    private void SaveDiscoveries()
    {
        if (lastParts.IsSubsetOf(discoveries))
            return;

        discoveries.UnionWith(lastParts);
        using var file = new ConfigFile();
        foreach (var part in discoveries)
            file.SetValue("parts", part, true);

        if (file.Save(CollectionFile) != Error.Ok)
            GD.PrintErr("Could not save classroom discoveries");
    }

    private void Open()
    {
        if (cover.Visible)
            return;

        if (plantWorld != null)
            plantWorld.Observing = true;

        // Read the rendered game only, before showing any question text. Reuse this frame while paused.
        picture = CapturePicture();
        previousFocus = GetViewport().GuiGetFocusOwner();
        includePicture.Disabled = picture == null;
        includePicture.Text = picture == null ? "GUIDE_NO_SCREENSHOT" : "GUIDE_SCREENSHOT";
        snapshot = Capture();

        // Tutorial dialogs live on layer 126. Only the open guide should draw above them.
        Layer = 127;
        cover.Show();
        observeButton.GrabFocus();
        toolbar?.Hide();
        input.Clear();
        PauseManager.Instance.AddPause(PauseLock);
        ownsLock = true;
    }

    private void OpenBook()
    {
        Open();
        Observe();
    }

    private void Close()
    {
        if (plantWorld != null)
            plantWorld.Observing = false;

        growthPlan = null;
        picture = null;
        dictation.End();
        composing = false;
        displayingReply = false;
        speaker.Stop();
        awaitingAnswer = false;
        cover.Hide();
        Layer = 95;
        toolbar?.Show();
        if (IsInstanceValid(previousFocus) && previousFocus!.IsVisibleInTree() && IsInsideTree())
            previousFocus.GrabFocus();

        previousFocus = null;
        RestoreZoom();
        if (ownsLock && PauseManager.Instance.HasLock(PauseLock))
            PauseManager.Instance.Resume(PauseLock);

        ownsLock = false;
    }

    private void RestoreZoom()
    {
        if (stage != null && originalHeight.HasValue)
        {
            stage.Camera.CameraHeight = originalHeight.Value;
            stage.Camera.AutoProcessWhilePaused = previousCameraMode;
            originalHeight = null;
        }
    }

    private byte[]? CapturePicture()
    {
        try
        {
            using var frame = GetViewport().GetTexture().GetImage();
            if (frame == null || frame.IsEmpty())
                return null;

            int width = frame.GetWidth();
            int height = frame.GetHeight();
            double scale = Math.Min(1600.0 / width, 1000.0 / height);
            if (scale < 1)
                frame.Resize(Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)));

            frame.Convert(Image.Format.Rgb8);
            var jpeg = frame.SaveJpgToBuffer(0.88f);
            return jpeg.Length > 0 ? jpeg : null;
        }
        catch (Exception e)
        {
            GD.PrintErr("Classroom frame unavailable: ", e.GetType().Name);
            return null;
        }
    }

    private Dictionary<string, object> Capture()
    {
        var data = new Dictionary<string, object>();
        var parent = GetParent();
        data["pad"] = ClassroomPad.UsingPad;
        var view = GetViewport();
        var cursor = view.GetMousePosition() / view.GetVisibleRect().Size * 100;
        data["cursor"] = new[] { (int)cursor.X, (int)cursor.Y };

        if (plantWorld != null)
        {
            data["page"] = "Plant";
            data["stage"] = Tr("PLANT_TITLE");
            data["lesson"] = plantWorld.Observation;
            return data;
        }

        if (parent is IEditorReportData currentEditor)
        {
            if (parent.FindChild("Report", true, false) is MicrobeEditorReportComponent report &&
                report.IsVisibleInTree())
            {
                data["page"] = report.ClassroomPage;
                data["report"] = report.ClassroomSummary;
            }
            else if (parent.FindChild("PatchMap", true, false) is Control map && map.IsVisibleInTree())
            {
                data["page"] = "PatchMap";
                data["patch"] = (currentEditor.SelectedPatch ?? currentEditor.CurrentPatch).Name.ToString();
            }
            else if (parent.FindChild("CellEditor", true, false) is Control cell && cell.IsVisibleInTree())
            {
                data["page"] = "CellEditor";
            }
            else
            {
                data["page"] = parent is MulticellularEditor ? "ColonyEditor" : "BodyEditor";
            }

            if (parent is MulticellularEditor colonyEditor)
            {
                data["stage"] = Tr("GUIDE_COLONY_EDITOR");
                if (colonyEditor.ReadGrowthPlan() is { } draft)
                {
                    data["growth"] = draft.Explain(0);
                    data["nextPlant"] = draft.Next(true);
                    data["nextAnimal"] = draft.Next(false);
                }

                return data;
            }
        }

        if (GetParent() is MacroscopicStage { Player: { Anatomy: { } body } player } animals)
        {
            data["page"] = "Animal";
            bool water = player.MovementMode == MovementMode.Swimming;
            data["stage"] = Tr(water ? "ANIMAL_SEA" : "ANIMAL_LAND");
            data["animal"] = true;
            data["parts"] = body.Parts.ToArray();
            data["generation"] = player.Species.Generation;
            data["atp"] = (int)player.ProcessCompoundStorage.GetCompoundAmount(Compound.ATP);
            var moves = ClassroomPad.UsingPad ? (water ? "PAD_WATER" : "PAD_LAND") :
                (water ? "ANIMAL_MOVES" : "ANIMAL_LAND_MOVES");
            data["lesson"] = string.Join("\n", Tr(moves),
                player.CanReproduce ? Tr(ClassroomPad.UsingPad ? "PAD_GROWN" : "ANIMAL_GROWN") : Tr("ANIMAL_NUTRIENTS"),
                Tr(ClassroomPad.UsingPad ? "PAD_PANEL" : "ANIMAL_PANEL").FormatSafe(
                    player.Species.Generation, player.NitrogenCollected,
                    player.PhosphorusCollected, body.Required, data["atp"]),
                Tr("ANIMAL_STATS").FormatSafe(body.Speed(true, player.Species.MuscularPower),
                    body.Speed(false, player.Species.MuscularPower), body.Reach, body.Sight, player.Species.BrainPower,
                    Constants.BRAIN_POWER_REQUIRED_FOR_AWAKENING, body.Describe()), animals.ClassroomComparison);
            return data;
        }

        if (GetParent() is MacroscopicEditor bodyEditor)
        {
            data["stage"] = Tr("ANIMAL_EDITOR");
            data["animal"] = true;
            data["lesson"] = Tr("ANIMAL_HELP") + "\n\n" + Tr("ANIMAL_SCIENCE");
            if (bodyEditor.ClassroomBody is { } draft)
            {
                data["parts"] = draft.Parts.ToArray();
                data["lesson"] += "\n" + draft.Describe();
            }

            if (bodyEditor.ClassroomSelection is { } choice && SimulationParameters.Instance.DoesOrganelleExist(choice))
                data["part"] = choice;

            return data;
        }

        if (GetParent() is LifeClassroom introduction)
        {
            data["page"] = introduction.ViewingAnimals ? "Album" : "Intro";
            if (introduction.ViewingAnimals)
                data["animal"] = true;

            data["stage"] = Tr(introduction.ViewingAnimals ? "ANIMAL_ALBUM" : "LESSON_HOME");
            data["lesson"] = introduction.StopAndDescribe();
            return data;
        }

        if (editor != null)
        {
            data["stage"] = Tr("GUIDE_EDITOR");
            if (editor.ClassroomSelection is { } selected &&
                SimulationParameters.Instance.DoesOrganelleExist(selected))
            {
                data["part"] = selected;
            }

            return data;
        }

        if (stage?.CurrentGame == null || !stage.HasAlivePlayer)
            return data;

        data["stage"] = Tr("GUIDE_WATER");
        data["page"] = "Microbe";
        if (stage.HUD.Growth is { } growth)
        {
            data["page"] = "Colony";
            data["stage"] = Tr("GROW_STAGE");
            data["growth"] = growth.Explain(stage.HUD.LiveCells);
            data["editReady"] = stage.HUD.CanEditBody;
            string ready = Tr(ClassroomPad.UsingPad ? "GROW_READY_PAD" : "GROW_READY");
            string finish = stage.HUD.LiveCells >= ClassroomGrowth.Size ? ready : Tr("GROW_SWIM");
            string prefix = stage.HUD.CanEditBody ? string.Empty : Tr("GROW_FIRST");
            data["nextPlant"] = growth.PlantReady ? finish : prefix + growth.Next(true);
            data["nextAnimal"] = growth.AnimalReady ? finish : prefix + growth.Next(false);
        }

        data["actions"] = stage.HUD.GetNode("ScrollContainer/HotBar").GetChildren()
            .OfType<ActionButton>().Where(b => b.IsVisibleInTree()).Select(b => b.ActionName).ToArray();
        data["generation"] = stage.GameWorld.PlayerSpecies.Generation;
        data["parts"] = lastParts.ToArray();
        data["hover"] = stage.HoverInfo.HoveredCompounds.Where(p => p.Value > 0)
            .OrderByDescending(p => p.Value).Select(p => p.Key.InternalName).ToArray();
        if (stage.HUD.LessonGoal is { } goal)
            data["lesson"] = Tr(goal);

        data["light"] = stage.Camera.LightLevel;
        var compounds = stage.Player.Get<CompoundStorage>().Compounds;
        data["sugar"] = Percent(compounds.GetCompoundAmount(Compound.Glucose),
            compounds.GetCapacityForCompound(Compound.Glucose));
        data["atp"] = Percent(compounds.GetCompoundAmount(Compound.ATP),
            compounds.GetCapacityForCompound(Compound.ATP));
        ref var health = ref stage.Player.Get<Health>();
        data["health"] = Percent(health.CurrentHealth, health.MaxHealth);
        return data;
    }

    private void Page(string titleKey, string bodyKey)
    {
        dictation.End();
        composing = false;
        displayingReply = false;
        speaker.Stop();
        awaitingAnswer = false;
        RestoreZoom();
        shelf.Hide();
        resistanceChoices.Hide();
        routes.Hide();
        launch.Hide();
        options.Show();
        illustration.Hide();
        heading.Text = Tr(titleKey);
        description.Text = Tr(bodyKey);
        details.Text = string.Empty;
        description.AddThemeFontSizeOverride("font_size", 19);
        source.Text = Tr("GUIDE_NOTE");
        shield.Visible = false;
        experiment.Visible = false;
        actions.Show();
        questions.Show();
    }

    private void Observe()
    {
        snapshot = Capture();
        if (plantWorld != null)
        {
            Page("PLANT_TITLE", "PLANT_LESSON");
            details.Text = plantWorld.Observation;
            return;
        }

        if (stage?.HUD.Growth != null || GetParent() is MulticellularEditor)
        {
            ShowGrowth();
            return;
        }

        if (snapshot.TryGetValue("part", out var chosen))
        {
            Card(SimulationParameters.Instance.GetOrganelleType((string)chosen));
            return;
        }

        Page("GUIDE_LENS", ClassroomPad.UsingPad ? "PAD_EXPERIMENT" : "GUIDE_EXPERIMENT");
        if (snapshot.ContainsKey("animal"))
        {
            heading.Text = (string)snapshot["stage"];
            description.Text = (string)snapshot["lesson"];
            return;
        }

        if (GetParent() is LifeClassroom)
        {
            heading.Text = Tr("LESSON_HOME");
            description.Text = (string)snapshot["lesson"];
            return;
        }

        if (editor != null || GetParent() is MulticellularEditor)
        {
            description.Text = Tr(ClassroomPad.UsingPad ? "PAD_EDITOR_TIP" : "GUIDE_EDITOR_TIP");
            return;
        }

        if (stage == null || !snapshot.ContainsKey("sugar"))
        {
            description.Text = Tr("GUIDE_WAIT");
            return;
        }

        originalHeight = stage.Camera.CameraHeight;
        previousCameraMode = stage.Camera.AutoProcessWhilePaused;
        stage.Camera.AutoProcessWhilePaused = true;
        stage.Camera.CameraHeight = stage.Camera.MinCameraHeight;
        details.Text = string.Format(Tr("GUIDE_STATS"), snapshot["sugar"], snapshot["atp"], snapshot["health"]);
        shield.Show();
        shield.Text = SafeExploration ? "GUIDE_SAFE" : "GUIDE_NORMAL";
        experiment.Show();
        if (startingSugar.HasValue)
        {
            description.Text = string.Format(Tr("GUIDE_RESULT"), startingSugar, snapshot["sugar"],
                startingEnergy, snapshot["atp"]);
        }

        source.Text = Tr("GUIDE_SHIELD_TIP");
    }

    private void ToggleProtection()
    {
        SafeExploration = !SafeExploration;
        shield.Text = SafeExploration ? "GUIDE_SAFE" : "GUIDE_NORMAL";
    }

    private void Record()
    {
        startingSugar = (int)snapshot["sugar"];
        startingEnergy = (int)snapshot["atp"];
        lastGoal = stage?.HUD.LessonGoal;
        Close();
    }

    private void Album()
    {
        Page("GUIDE_ALBUM", "GUIDE_COLLECT");
        shelf.Show();
        foreach (var child in catalogue.GetChildren())
        {
            catalogue.RemoveChild(child);
            child.QueueFree();
        }

        var parts = SimulationParameters.Instance.GetAllOrganelles().ToList();
        details.Text = string.Format(Tr("GUIDE_COUNT"), discoveries.Count, parts.Count);
        foreach (var part in parts.OrderByDescending(p => discoveries.Contains(p.InternalName)))
        {
            var prefix = discoveries.Contains(part.InternalName) ? Tr("GUIDE_FOUND") : string.Empty;
            var button = MakeButton(prefix + part.NameWithoutSpecialCharacters, () => Card(part));
            button.Icon = part.LoadedIcon;
            button.ExpandIcon = true;
            button.ClipText = true;
            button.AddThemeConstantOverride("icon_max_width", 28);
            catalogue.AddChild(button);
        }

        snapshot.Remove("part");
    }

    private void Card(OrganelleDefinition part)
    {
        Page("GUIDE_ALBUM", "CARD_" + part.UntranslatedName);
        snapshot["part"] = part.InternalName;
        heading.Text = part.NameWithoutSpecialCharacters;
        details.Text = Tr(discoveries.Contains(part.InternalName) ? "GUIDE_OWNED" : "GUIDE_PREVIEW");
        illustration.Texture = part.LoadedIcon;
        illustration.Show();
    }

    private void Read()
    {
        if (displayingReply)
        {
            snapshot["answerSpeed"] = answerSpeed;
            speaker.Start("repeat", description.Text, snapshot);
        }
        else if (resistanceChoices.Visible)
        {
            speaker.Start("read", (string)snapshot["lesson"]);
        }
        else
        {
            speaker.Start("read", heading.Text + "。" + details.Text + "。" + description.Text);
        }
    }

    private void Compose()
    {
        Open();
        if (!composing)
        {
            Page(askButton.Text, ClassroomPad.UsingPad ? "PAD_IME" : "GUIDE_IME");
            input.Clear();
            composing = true;
            actions.Hide();
        }

        input.GrabFocus();
        input.CaretColumn = input.Text.Length;
    }

    private void SetSpeed(long index)
    {
        answerSpeed = speed.GetItemId((int)index);
        using var settings = new ConfigFile();
        settings.SetValue("speech", "percent", answerSpeed);
        if (settings.Save(VoiceFile) != Error.Ok)
            GD.PrintErr("Could not save classroom speech rate");

        if (displayingReply)
            Read();
    }

    private void Listen()
    {
        Open();
        Page(askButton.Text, "GUIDE_LOADING");
        actions.Hide();
        awaitingAnswer = true;
        snapshot["answerSpeed"] = answerSpeed;
        speaker.Start("listen", string.Empty, snapshot, includePicture.ButtonPressed ? picture : null);
    }

    private void Ask(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        Page(askButton.Text, "GUIDE_THINKING");
        actions.Hide();
        awaitingAnswer = true;
        snapshot["answerSpeed"] = answerSpeed;
        speaker.Start("ask", text, snapshot, includePicture.ButtonPressed ? picture : null);
    }

    private void OnMessage(string kind, string value)
    {
        switch (kind)
        {
            case "listen":
                description.Text = value;
                break;
            case "question":
                input.Text = value;
                description.Text = Tr("GUIDE_THINKING");
                break;
            case "source":
            case "audio":
                source.Text = value;
                break;
            case "reply":
            case "error":
            {
                awaitingAnswer = false;
                displayingReply = kind == "reply";
                description.AddThemeFontSizeOverride("font_size", value.Length > 95 ? 16 : 19);
                description.Text = value;
                actions.Show();
                break;
            }
        }
    }
}
