using System;
using Godot;
using static LifeClassroom;

/// <summary>
///   A shallow-water plant generation descended from the player's multicellular design.
///   The ancestor stays paused and can still be edited when the player returns.
/// </summary>
public partial class PlantHabitat : CanvasLayer
{
    private const string SavePath = "user://classroom_plant.cfg";
    private const int MaxLeaves = 7;
    private const int MaxRoots = 5;

#pragma warning disable CA2213
    private readonly PlantGarden garden = new();
    private readonly Label resources = MakeLabel(19, new Color("ffde95"));
    private readonly Label rate = MakeLabel(17, new Color("99f0db"));
    private readonly Label hint = MakeLabel(18, Colors.White);
    private readonly Label family = MakeLabel(18, new Color("a7d8dc"));
    private Button shade = null!;
    private Button spread = null!;
#pragma warning restore CA2213

    private int generation;
    private int green;
    private int cells;
    private int types;
    private int leaves = 2;
    private int roots = 1;
    private float sugar = 6;
    private float minerals = 3;
    private bool covered;
    private bool daughter;
    private float time;
    private float feedback;

    public event Action? Leave;

    public static bool HasSave => FileAccess.FileExists(SavePath);

    public bool Observing { get; set; }

    public string Observation => string.Join(" ", family.Text, resources.Text, rate.Text, hint.Text);

    private float NetSugar => (covered ? 0 : leaves * (0.42f + 0.4f * green / cells)) - 0.08f * (roots + leaves);
    private float Uptake => roots * 0.32f;

    public void Start(ClassroomGrowth? plan, int parentGeneration, string? slotPath = null)
    {
        generation = parentGeneration + 1;
        if (plan != null)
        {
            green = plan.Green;
            cells = plan.Count;
            types = plan.Types;
            return;
        }

        using var file = new ConfigFile();
        if (file.Load(slotPath ?? SavePath) != Error.Ok || !file.HasSectionKey("plant", "cells"))
            throw new System.IO.InvalidDataException("Invalid water plant record");

        int Read(string key, int min, int max) => Math.Clamp(file.GetValue("plant", key, min).AsInt32(), min, max);
        cells = Read("cells", ClassroomGrowth.Size, 100000);
        green = Read("green", ClassroomGrowth.GreenMinimum, cells);
        types = Read("types", ClassroomGrowth.TypeMinimum, cells);
        generation = Read("generation", 1, 1000000);
        leaves = Read("leaves", 2, MaxLeaves);
        roots = Read("roots", 1, MaxRoots);
        sugar = Math.Clamp(file.GetValue("plant", "sugar", 0).AsSingle(), 0, 50);
        minerals = Math.Clamp(file.GetValue("plant", "minerals", 0).AsSingle(), 0, 50);
        covered = file.GetValue("plant", "covered", false).AsBool();
        daughter = file.GetValue("plant", "daughter", false).AsBool();
    }

    public void Save()
    {
        if (!SaveTo(SavePath))
            Tell("PLANT_SAVE_FAILED");
    }

    public bool SaveTo(string path)
    {
        using var file = new ConfigFile();
        file.SetValue("plant", "generation", generation);
        file.SetValue("plant", "green", green);
        file.SetValue("plant", "cells", cells);
        file.SetValue("plant", "types", types);
        file.SetValue("plant", "leaves", leaves);
        file.SetValue("plant", "roots", roots);
        file.SetValue("plant", "sugar", sugar);
        file.SetValue("plant", "minerals", minerals);
        file.SetValue("plant", "covered", covered);
        file.SetValue("plant", "daughter", daughter);
        return file.Save(path) == Error.Ok;
    }

    public override void _Ready()
    {
        base._Ready();
        Layer = 112;
        ProcessMode = ProcessModeEnum.Always;
        var screen = new Control();
        AddChild(screen);
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        screen.AddChild(garden);
        garden.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer();
        screen.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide);
        panel.OffsetRight = 364;
        var box = new StyleBoxFlat
        {
            BgColor = new Color("062235ef"),
            ContentMarginLeft = 24,
            ContentMarginRight = 24,
            ContentMarginTop = 12,
            ContentMarginBottom = 12,
        };
        panel.AddThemeStyleboxOverride("panel", box);
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 9);
        panel.AddChild(column);
        var title = MakeLabel(28, new Color("6cffd8"));
        title.Text = "PLANT_TITLE";
        column.AddChild(title);
        column.AddChild(family);
        column.AddChild(resources);
        column.AddChild(rate);
        column.AddChild(new HSeparator());

        Button Choice(string key, Action action)
        {
            var button = MakeButton(false);
            button.Text = key;
            button.CustomMinimumSize = new Vector2(0, 44);
            button.AddThemeFontSizeOverride("font_size", 18);
            button.Pressed += action;
            column.AddChild(button);
            return button;
        }

        var leaf = Choice("PLANT_LEAF", () => Grow(true));
        Choice("PLANT_ROOT", () => Grow(false));
        shade = Choice("PLANT_SHADE", ToggleShade);
        spread = Choice("PLANT_RUNNER", Reproduce);
        Choice("SLOT_PLANT_MENU", () => ClassroomSlots.Open(this, true));
        Choice("PLANT_BACK", () => Leave?.Invoke());
        column.AddChild(hint);
        hint.CustomMinimumSize = new Vector2(0, 100);
        var help = MakeLabel(17, new Color("ccffef"));
        help.Text = ClassroomPad.UsingPad ? "PLANT_PAD" : "PLANT_KEYS";
        screen.AddChild(help);
        help.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        help.OffsetLeft = 392;
        help.OffsetTop = 22;
        help.MouseFilter = Control.MouseFilterEnum.Ignore;
        Redraw();
        leaf.GrabFocus();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Observing || ClassroomSlots.Active)
            return;

        var step = (float)Math.Min(delta, 0.25);
        sugar = Math.Clamp(sugar + step * NetSugar, 0, 50);
        minerals = Math.Min(50, minerals + step * Uptake);
        garden.Animate(step, covered);
        time += step;
        feedback -= step;
        if (time > 0.2f)
        {
            time = 0;
            UpdateReadings();
        }
    }

    private void Grow(bool leaf)
    {
        if (leaf ? leaves >= MaxLeaves : roots >= MaxRoots)
        {
            Tell("PLANT_FULL");
            return;
        }

        if (!Spend(leaf ? 6 : 4, leaf ? 3 : 1))
            return;

        if (leaf)
            ++leaves;
        else
            ++roots;

        Redraw();
    }

    private bool Spend(int cost, int salts)
    {
        if (sugar < cost || minerals < salts)
        {
            Tell(covered && sugar < cost ? "PLANT_DARK" : sugar < cost ? "PLANT_WAIT" : "PLANT_WAIT_ROOT");
            return false;
        }

        sugar -= cost;
        minerals -= salts;
        return true;
    }

    private void ToggleShade()
    {
        covered = !covered;
        UpdateReadings();
        Tell(covered ? "PLANT_DARK" : "PLANT_LESSON");
        Save();
    }

    private void Reproduce()
    {
        if (daughter)
        {
            ++generation;
            leaves = 2;
            roots = 1;
            sugar = 6;
            minerals = 3;
            daughter = false;
        }
        else
        {
            if (leaves < 4 || roots < 3)
            {
                Tell("PLANT_GOAL");
                return;
            }

            if (!Spend(12, 4))
                return;

            daughter = true;
        }

        Redraw();
    }

    private void Redraw()
    {
        feedback = 0;
        garden.Grow(leaves, roots, daughter, types, (float)green / cells);
        spread.Text = daughter ? "PLANT_CHILD" : "PLANT_RUNNER";
        family.Text = Tr("PLANT_FAMILY").FormatSafe(generation, green, cells);
        UpdateReadings();
        Save();
    }

    private void UpdateReadings()
    {
        resources.Text = Tr("PLANT_STOCK").FormatSafe(leaves, roots, (int)sugar, (int)minerals);
        rate.Text = Tr(covered ? "PLANT_LOSS" : "PLANT_GAIN").FormatSafe(Math.Abs(NetSugar).ToString("F2"),
            Uptake.ToString("F2"));
        shade.Text = covered ? "PLANT_SUN" : "PLANT_SHADE";
        if (feedback <= 0)
        {
            hint.Text = Tr(daughter ? "PLANT_SUCCESS" : covered ? "PLANT_DARK" :
                leaves >= 4 && roots >= 3 ? "PLANT_SPREAD" : "PLANT_GOAL");
        }
    }

    private void Tell(string key)
    {
        feedback = 4;
        hint.Text = Tr(key);
    }
}
