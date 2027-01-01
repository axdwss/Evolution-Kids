using System;
using Godot;

/// <summary>
///   Illustrated introduction to the origin of life, followed by a guided microbe game.
/// </summary>
public partial class LifeClassroom : Control
{
    private static readonly Color Mint = new(0.45f, 1.0f, 0.86f);
    private static readonly Color Ink = new(0.02f, 0.1f, 0.16f);

    private readonly ClassroomSpeaker narration = new();

#pragma warning disable CA2213
    private readonly TextureRect artwork = new()
    {
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
    };

    private readonly Label chapter = MakeLabel(18, Mint);
    private readonly Label heading = MakeLabel(44, Colors.White);
    private readonly Label story = MakeLabel(23, new Color(0.89f, 0.95f, 1));
    private readonly Label question = MakeLabel(20, new Color(1, 0.86f, 0.55f));
    private readonly Button next = MakeButton(false);
    private readonly Button other = MakeButton(false);
    private readonly Button back = MakeButton(false);
    private readonly VentDiagram vent = new() { CustomMinimumSize = new Vector2(568, 520) };
    private readonly PlanetBirth planet = new() { CustomMinimumSize = new Vector2(568, 520) };
    private readonly Button listen = MakeButton(false);
    private readonly Button animals = MakeButton(false);
    private readonly Button plant = MakeButton(false);
    private readonly Button filmButton = MakeButton(false);
    private readonly Label hint = new();
    private AnimalAlbum? album;
    private ColorRect? theatre;
    private VideoStreamPlayer? movie;
#pragma warning restore CA2213

    private Page current;
    private Page feedback;
    private bool starting;
    private bool hasSaves;

    public event Action? LoadRequested;
    public event Action? QuitRequested;

    private enum Page
    {
        Home,
        Birth,
        Ocean,
        Vent,
        Chemistry,
        Sunlight,
        Cell,
    }

    internal bool ViewingAnimals => album != null;

    internal bool ViewingFilm => theatre != null;

    public override void _Ready()
    {
        base._Ready();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(artwork);
        artwork.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var gradient = new Gradient();
        gradient.SetColor(0, Ink);
        gradient.AddPoint(0.35f, new Color(Ink, 0.94f));
        gradient.SetColor(gradient.GetPointCount() - 1, new Color(Ink, 0.03f));
        var shade = new TextureRect
        {
            Texture = new GradientTexture2D { Gradient = gradient, FillTo = Vector2.Right },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var illustration = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(illustration);
        illustration.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        illustration.AnchorLeft = 0.46f;
        illustration.AddChild(vent);
        illustration.AddChild(planet);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 62);
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var column = new VBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            CustomMinimumSize = new Vector2(482, 0),
        };
        column.AddThemeConstantOverride("separation", 16);
        margin.AddChild(column);
        column.AddChild(chapter);
        column.AddChild(heading);
        column.AddChild(story);
        column.AddChild(question);
        column.AddChild(next);
        filmButton.Text = "LESSON_TRAILER";
        filmButton.Pressed += PlayTrailer;
        column.AddChild(filmButton);
        column.AddChild(other);
        column.AddChild(back);
        next.Connect(Button.SignalName.Pressed, Callable.From(Advance));
        other.Connect(Button.SignalName.Pressed, Callable.From(ChooseAlternative));
        back.Connect(Button.SignalName.Pressed, Callable.From(ReturnOrQuit));
        var tools = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(tools);
        tools.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        tools.AddThemeConstantOverride("margin_top", 16);
        tools.AddThemeConstantOverride("margin_right", 24);
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        tools.AddChild(row);
        hint.Text = ClassroomPad.UsingPad ? "PAD_TOOLS" : "LESSON_TOOL_HINT";
        animals.Text = "ANIMAL_ALBUM";
        animals.CustomMinimumSize = new Vector2(132, 40);
        animals.AddThemeFontSizeOverride("font_size", 16);
        animals.Pressed += OpenAnimals;
        row.AddChild(animals);
        plant.Text = "PLANT_RESUME";
        plant.CustomMinimumSize = new Vector2(106, 40);
        plant.AddThemeFontSizeOverride("font_size", 16);
        row.AddChild(plant);
        hint.AddThemeFontSizeOverride("font_size", 16);
        row.AddChild(hint);
        listen.CustomMinimumSize = new Vector2(118, 40);
        listen.AddThemeFontSizeOverride("font_size", 16);
        listen.Connect(Button.SignalName.Pressed, Callable.From(ToggleNarration));
        row.AddChild(listen);
        var guide = new ClassroomGuide();
        AddChild(guide);
        plant.Pressed += () =>
        {
            narration.Stop();
            guide.OpenPlant(null);
        };
        ShowHome();
        if (System.Environment.GetEnvironmentVariable("THRIVE_TRAILER") == "1")
        {
            System.Environment.SetEnvironmentVariable("THRIVE_TRAILER", null);
            Invoke.Instance.QueueForObject(PlayTrailer, this);
        }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        var hintKey = ClassroomPad.UsingPad ? "PAD_TOOLS" : "LESSON_TOOL_HINT";
        if (hint.Text != hintKey)
            hint.Text = hintKey;

        narration.Poll();
        if (!narration.Busy && listen.Text != "LESSON_SPEAK")
            listen.Text = "LESSON_SPEAK";
    }

    public override void _ExitTree()
    {
        if (movie != null)
            movie.Stop();

        narration.Stop();
        base._ExitTree();
    }

    /// <summary>
    ///   Interrupt narration before using the microphone and supply the visible lesson as context.
    /// </summary>
    public string StopAndDescribe()
    {
        narration.Stop();
        if (album != null)
            return album.Observation;

        return Tr(heading.Text) + "。" + Tr(story.Text) + Tr(question.Text);
    }

    /// <summary>
    ///   Restore the lesson selection after browsing saved games.
    /// </summary>
    public void ShowHome()
    {
        hasSaves = ClassroomSlot.Any || SaveHelper.CreateListOfSaves().Count > 0;
        Show();
        Display(Page.Home);
    }

    /// <summary>
    ///   Follow the child's path back to the question or the previous illustration.
    /// </summary>
    public bool GoBack()
    {
        if (ViewingFilm)
        {
            EndTrailer();
            return true;
        }

        if (album != null)
        {
            CloseAnimals();
            return true;
        }

        if (starting || current == Page.Home)
            return false;

        Display(current switch
        {
            Page.Birth => Page.Home,
            Page.Ocean => Page.Birth,
            Page.Vent => Page.Ocean,
            Page.Cell => feedback,
            _ => Page.Vent,
        });
        return true;
    }

    /// <summary>
    ///   Starts each lesson with fresh tutorial progress, irrespective of the regular game's preferences.
    /// </summary>
    internal static GameProperties CreateLessonGame()
    {
        var settings = new WorldGenerationSettings
        {
            Difficulty = SimulationParameters.Instance.GetDifficultyPreset("very_easy"),
            Origin = WorldGenerationSettings.LifeOrigin.Vent,
            LAWK = true,
            DayNightCycleEnabled = false,
            EasterEggs = false,
            HydrogenSulfideLevel = WorldGenerationSettings.CompoundLevel.Low,
            GlucoseLevel = WorldGenerationSettings.CompoundLevel.High,
            AmmoniaLevel = WorldGenerationSettings.CompoundLevel.High,
            PhosphatesLevel = WorldGenerationSettings.CompoundLevel.High,
        };
        var game = GameProperties.StartNewMicrobeGame(settings);
        game.TutorialState.OnTutorialEnabled();
        return game;
    }

    internal static Label MakeLabel(int size, Color color)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeConstantOverride("line_spacing", 6);
        return label;
    }

    internal static Button MakeButton(bool primary)
    {
        var button = new Button { CustomMinimumSize = new Vector2(0, 52) };
        var foreground = primary ? Ink : Colors.White;
        button.AddThemeFontSizeOverride("font_size", 21);
        button.AddThemeColorOverride("font_color", foreground);
        button.AddThemeColorOverride("font_hover_color", foreground);
        button.AddThemeColorOverride("font_focus_color", Ink);
        button.AddThemeColorOverride("font_pressed_color", foreground);
        button.AddThemeStyleboxOverride("normal", MakeBox(primary ? Mint : new Color(0.09f, 0.22f, 0.3f)));
        button.AddThemeStyleboxOverride("hover", MakeBox(primary ? Colors.White : new Color(0.11f, 0.34f, 0.42f)));
        button.AddThemeStyleboxOverride("pressed", MakeBox(primary ? Mint : Ink));
        var focus = MakeBox(Mint);
        focus.BorderColor = Colors.White;
        focus.SetBorderWidthAll(2);
        button.AddThemeStyleboxOverride("focus", focus);
        return button;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            narration.Dispose();

        base.Dispose(disposing);
    }

    private static StyleBoxFlat MakeBox(Color color)
    {
        var box = new StyleBoxFlat { BgColor = color };
        box.SetCornerRadiusAll(12);
        return box;
    }

    private static void StartLesson()
    {
        MainMenu.OnEnteringGame(false, false);
        var stage = (MicrobeStage)SceneManager.Instance.LoadScene(MainGameState.MicrobeStage).Instantiate();
        stage.CurrentGame = CreateLessonGame();
        SceneManager.Instance.SwitchToScene(stage);
    }

    private void PlayTrailer()
    {
        if (starting || ViewingFilm || album != null || current != Page.Home)
            return;

        var stream = GD.Load<VideoStream>("res://assets/videos/classroom-life.ogv");
        if (stream == null)
        {
            question.Text = "LESSON_FILM_ERROR";
            return;
        }

        narration.Stop();
        Jukebox.Instance.Pause();
        theatre = new ColorRect { Color = Colors.Black };
        AddChild(theatre);
        theatre.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var frame = new AspectRatioContainer { Ratio = 16.0f / 9, MouseFilter = MouseFilterEnum.Ignore };
        theatre.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        movie = new VideoStreamPlayer
        {
            Stream = stream, Expand = true, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.Fill, SizeFlagsVertical = SizeFlags.Fill,
        };
        frame.AddChild(movie);
        movie.Finished += EndTrailer;

        var controls = new HBoxContainer();
        theatre.AddChild(controls);
        controls.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        controls.GrowHorizontal = GrowDirection.Begin;
        controls.OffsetTop = 14;
        controls.OffsetRight = -18;
        var pause = MakeButton(false);
        var done = MakeButton(false);
        foreach (var button in new[] { pause, done })
        {
            button.CustomMinimumSize = new Vector2(108, 36);
            button.AddThemeFontSizeOverride("font_size", 16);
            controls.AddChild(button);
        }

        pause.Text = "LESSON_FILM_PAUSE";
        done.Text = "LESSON_FILM_EXIT";
        pause.Pressed += () =>
        {
            if (movie == null)
                return;

            movie.Paused = !movie.Paused;
            pause.Text = movie.Paused ? "LESSON_FILM_RESUME" : "LESSON_FILM_PAUSE";
        };
        done.Pressed += EndTrailer;
        pause.FocusNeighborLeft = pause.GetPathTo(done);
        pause.FocusNeighborRight = pause.GetPathTo(done);
        done.FocusNeighborLeft = done.GetPathTo(pause);
        done.FocusNeighborRight = done.GetPathTo(pause);
        pause.FocusNeighborBottom = pause.GetPathTo(pause);
        done.FocusNeighborBottom = done.GetPathTo(done);
        pause.GrabFocus();
        movie.Play();
    }

    private void EndTrailer()
    {
        if (movie == null || theatre == null)
            return;

        movie.Finished -= EndTrailer;
        movie.Stop();
        movie = null;
        theatre.QueueFree();
        theatre = null;
        Jukebox.Instance.Resume(true);
        next.GrabFocus();
    }

    private void OpenAnimals()
    {
        if (album != null || starting || ViewingFilm)
            return;

        narration.Stop();
        album = new AnimalAlbum();
        album.Back += CloseAnimals;
        AddChild(album);
        album.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    private void CloseAnimals()
    {
        album?.QueueFree();
        album = null;
        next.GrabFocus();
    }

    private void ToggleNarration()
    {
        if (narration.Busy)
        {
            narration.Stop();
            return;
        }

        narration.Start("read", StopAndDescribe());
        listen.Text = "LESSON_SILENT";
    }

    private void Display(Page page)
    {
        current = page;
        var (image, section, title, body, prompt, action) = page switch
        {
            Page.Home => ("concept_art/cell-gang-clean.jpg", "LESSON_HOME", "LESSON_TITLE", "LESSON_INVITATION",
                "LESSON_GOAL", "LESSON_BEGIN"),
            Page.Birth => ("concept_art/shining-planet.jpg", "LESSON_BIRTH_STEP", "LESSON_BIRTH_TITLE",
                "LESSON_BIRTH_TEXT", "LESSON_BIRTH_PROMPT", "LESSON_BIRTH_NEXT"),
            Page.Ocean => ("concept_art/shining-planet.jpg", "LESSON_ONE", "LESSON_OCEAN", "LESSON_OCEAN_BODY",
                "LESSON_OCEAN_PROMPT", "LESSON_DIVE"),
            Page.Vent => ("textures/background/panoramas/HydrothermalVents.png", "LESSON_TWO", "LESSON_VENT",
                "LESSON_VENT_BODY", "LESSON_QUESTION", "LESSON_SUN"),
            Page.Chemistry or Page.Sunlight => ("textures/background/panoramas/HydrothermalVents.png", "LESSON_TWO",
                page == Page.Chemistry ? "LESSON_CORRECT" : "LESSON_TRY", "LESSON_EXPLAIN",
                "LESSON_EVIDENCE", "LESSON_LOOK"),
            _ => ("concept_art/cells2.jpg", "LESSON_THREE", "LESSON_CELL", "LESSON_CELL_BODY",
                "LESSON_CELL_PROMPT", "LESSON_PLAY"),
        };

        artwork.Texture = GD.Load<Texture2D>("res://assets/" + image);
        vent.Visible = page is Page.Vent or Page.Chemistry or Page.Sunlight;
        planet.Visible = page == Page.Birth;
        if (planet.Visible)
            planet.Restart();

        if (page is Page.Chemistry or Page.Sunlight)
            feedback = page;

        chapter.Text = section;
        heading.Text = title;
        story.Text = body;
        question.Text = prompt;
        next.Text = action;
        animals.Visible = page == Page.Home;
        plant.Visible = page == Page.Home && PlantHabitat.HasSave;
        filmButton.Visible = page == Page.Home;
        other.Visible = page == Page.Vent || (page == Page.Home && hasSaves);
        other.Text = page == Page.Home ? "LESSON_LOAD" : "LESSON_CHEMICAL";
        back.Text = page == Page.Home ? "LESSON_QUIT" : "LESSON_BACK";
        next.GrabFocus();
        narration.Stop();
        listen.Text = "LESSON_SPEAK";
        if (page != Page.Home)
        {
            narration.Start("auto", StopAndDescribe());
            listen.Text = "LESSON_SILENT";
        }
    }

    private void ReturnOrQuit()
    {
        if (!starting && !GoBack())
            QuitRequested?.Invoke();
    }

    private void ChooseAlternative()
    {
        if (current == Page.Home)
        {
            narration.Stop();
            ClassroomSlots.Open(this, false, () => LoadRequested?.Invoke());
        }
        else
        {
            Display(Page.Chemistry);
        }
    }

    private void Advance()
    {
        if (starting || ViewingFilm)
            return;

        GUICommon.Instance.PlayButtonPressSound();
        if (current == Page.Cell)
        {
            starting = true;
            narration.Stop();
            Jukebox.Instance.Stop(true);
            TransitionManager.Instance.AddSequence(
                TransitionManager.Instance.CreateScreenFade(ScreenFade.FadeType.FadeOut, 0.3f), StartLesson);
            return;
        }

        Display(current switch
        {
            Page.Home => Page.Birth,
            Page.Birth => Page.Ocean,
            Page.Ocean => Page.Vent,
            Page.Vent => Page.Sunlight,
            _ => Page.Cell,
        });
    }
}
