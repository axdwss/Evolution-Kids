using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

/// <summary>
///   Browse previously evolved animals in a rotating 3D view and branch from any of them.
/// </summary>
public partial class AnimalAlbum : PanelContainer
{
    private readonly List<string> paths = new();

#pragma warning disable CA2213
    private readonly Label description = LifeClassroom.MakeLabel(18, new Color("c9eee7"));
    private readonly Label selection = LifeClassroom.MakeLabel(26, Colors.White);
    private readonly Button play = LifeClassroom.MakeButton(true);
    private readonly Node3D turntable = new();
    private readonly Camera3D camera = new();
    private MacroscopicConvolutionDisplayer display = null!;
#pragma warning restore CA2213

    private GameProperties? chosen;
    private bool entering;

    public event Action? Back;

    internal string Observation => Tr(selection.Text) + description.Text + Tr("ANIMAL_ALBUM_NOTE");

    public override void _Ready()
    {
        base._Ready();
        AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color("071b2b") });
        var margin = new MarginContainer();
        foreach (var edge in new[] { "top", "left", "right", "bottom" })
            margin.AddThemeConstantOverride("margin_" + edge, 42);

        AddChild(margin);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 38);
        margin.AddChild(row);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(352, 0) };
        column.AddThemeConstantOverride("separation", 13);
        row.AddChild(column);
        var title = LifeClassroom.MakeLabel(34, new Color("8af1d1"));
        title.Text = "ANIMAL_ALBUM";
        column.AddChild(title);
        var note = LifeClassroom.MakeLabel(17, Colors.White);
        note.Text = "ANIMAL_ALBUM_NOTE";
        column.AddChild(note);
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        column.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 7);
        scroll.AddChild(list);
        var starter = LifeClassroom.MakeButton(false);
        starter.Text = "ANIMAL_STARTER";
        starter.Pressed += () => Choose(null);
        list.AddChild(starter);
        var example = LifeClassroom.MakeButton(false);
        example.Text = "ANIMAL_EXAMPLE";
        example.Pressed += () => Choose(null, true);
        list.AddChild(example);
        paths.AddRange(AnimalCollection.Entries());
        foreach (var path in paths)
        {
            var option = LifeClassroom.MakeButton(false);
            var date = File.GetLastWriteTime(path);
            var generation = Path.GetFileNameWithoutExtension(path).Split('-').Last();
            option.Text = Tr("ANIMAL_ENTRY").FormatSafe(generation, date.ToString("MM-dd  HH:mm:ss"));
            option.AddThemeFontSizeOverride("font_size", 18);
            option.Pressed += () => Choose(path);
            list.AddChild(option);
        }

        var back = LifeClassroom.MakeButton(false);
        back.Text = "LESSON_BACK";
        back.Pressed += () => Back?.Invoke();
        column.AddChild(back);

        var card = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeConstantOverride("separation", 15);
        row.AddChild(card);
        card.AddChild(selection);
        var surface = new SubViewportContainer { Stretch = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        card.AddChild(surface);
        var view = new SubViewport { OwnWorld3D = true, TransparentBg = true };
        surface.AddChild(view);
        view.AddChild(camera);
        camera.Current = true;
        camera.Fov = 42;
        view.AddChild(new DirectionalLight3D
        {
            Rotation = new Vector3(-0.74f, -0.56f, 0), LightEnergy = 1.45f,
        });
        view.AddChild(new DirectionalLight3D
        {
            Rotation = new Vector3(0.24f, 2.21f, 0), LightColor = new Color("98eaff"), LightEnergy = 0.87f,
        });
        view.AddChild(turntable);
        display = GD.Load<PackedScene>("res://src/macroscopic_stage/MacroscopicConvolutionDisplayer.tscn")
            .Instantiate<MacroscopicConvolutionDisplayer>();
        turntable.AddChild(display);
        card.AddChild(description);
        play.Text = "ANIMAL_BRANCH";
        play.Pressed += Begin;
        card.AddChild(play);
        Choose(paths.FirstOrDefault());
        play.GrabFocus();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        turntable.RotateY((float)delta * 0.42f);
    }

    private void Choose(string? path, bool showManyLimbs = false)
    {
        if (entering)
            return;

        try
        {
            chosen = path == null ? AnimalBody.CreateTrial(showManyLimbs) : AnimalCollection.Restore(path);
            var species = (MacroscopicSpecies)chosen.GameWorld.PlayerSpecies;
            var layout = species.ModifiableBodyLayout.AsModifiable();
            var body = new AnimalBody(layout);
            display.DisplayFromLayout(layout);
            display.Texturize(layout, species.SkinType);
            display.Show();
            turntable.Rotation = new Vector3(0, 2.12f, 0);
            float height = layout.Average(b => b.Position.Y);
            float span = layout.Max(b => b.Position.Y + b.Radius);
            float distance = Math.Max(5, Math.Max(span * 1.8f, body.Extent * 2.18f));
            camera.Position = new Vector3(0, height + 0.38f * body.Extent, distance);
            camera.LookAt(Vector3.Up * height);
            selection.Text = showManyLimbs ? Tr("ANIMAL_FANTASY") :
                Tr("ANIMAL_VIEW").FormatSafe(species.Generation,
                    Tr(species.ReproductionLocation == ReproductionLocation.Land ? "ANIMAL_LAND" : "ANIMAL_SEA"));
            description.Text = body.Describe() + "\n" + Tr("ANIMAL_DRAFT").FormatSafe(
                body.Speed(true, species.MuscularPower), body.Speed(false, species.MuscularPower), body.Reach,
                species.BrainPower, Constants.BRAIN_POWER_REQUIRED_FOR_AWAKENING);
            play.Disabled = false;
        }
        catch (Exception e)
        {
            GD.PrintErr("Could not preview classroom animal: ", e.Message);
            chosen = null;
            display.Hide();
            selection.Text = "ANIMAL_LOAD_FAILED";
            description.Text = string.Empty;
            play.Disabled = true;
        }
    }

    private void Begin()
    {
        if (chosen == null || entering)
            return;

        entering = true;
        TransitionManager.Instance.AddSequence(TransitionManager.Instance.CreateScreenFade(
            ScreenFade.FadeType.FadeOut, 0.3f), () =>
        {
            MainMenu.OnEnteringGame(true, false);
            var stage = (MacroscopicStage)SceneManager.Instance.LoadScene(MainGameState.MacroscopicStage).Instantiate();
            stage.CurrentGame = chosen;
            SceneManager.Instance.SwitchToScene(stage);
        });
    }
}
