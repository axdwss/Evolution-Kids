using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using static LifeClassroom;

/// <summary>
///   A shared, keyboard-free save picker. The underlying pause, plant or home screen stays in place.
/// </summary>
public partial class ClassroomSlots : CanvasLayer
{
    private readonly List<Button> buttons = new();
#pragma warning disable CA2213
    private readonly Label title = MakeLabel(27, new Color("76ffdb"));
    private readonly Label message = MakeLabel(17, new Color("ffde99"));
    private readonly VBoxContainer choices = new();
    private readonly HBoxContainer confirmation = new();
    private Button cancel = null!;
    private Button accept = null!;
    private Control? originalFocus;
#pragma warning restore CA2213

    private Action? oldMenu;
    private Action? onReturn;
    private Action<string>? saveNative;
    private ClassroomSlot? pending;
    private bool writing;
    private bool closed;

    public static bool Active { get; private set; }

    public static void Open(Node host, bool save, Action? legacy = null, Action? back = null,
        Action<string>? saveAction = null)
    {
        if (Active)
            return;

        var picker = new ClassroomSlots
        {
            writing = save,
            oldMenu = legacy,
            onReturn = back,
            saveNative = saveAction,
            originalFocus = host.GetViewport().GuiGetFocusOwner(),
            Layer = 128,
            ProcessMode = ProcessModeEnum.Always,
        };
        host.AddChild(picker);
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        Active = true;
        InputManager.RegisterReceiver(this);
    }

    public override void _ExitTree()
    {
        InputManager.UnregisterReceiver(this);
        if (!closed)
            Active = false;

        base._ExitTree();
    }

    public override void _Ready()
    {
        base._Ready();
        var screen = new ColorRect { Color = new Color("031520d9") };
        AddChild(screen);
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var center = new CenterContainer();
        screen.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(610, 0) };
        center.AddChild(panel);
        var style = new StyleBoxFlat { BgColor = new Color("082832"), BorderColor = new Color("34b8ae") };
        style.SetBorderWidthAll(2);
        style.SetContentMarginAll(22);
        style.SetCornerRadiusAll(16);
        panel.AddThemeStyleboxOverride("panel", style);
        var column = new VBoxContainer();
        panel.AddChild(column);
        column.AddThemeConstantOverride("separation", 10);
        column.AddChild(title);
        column.AddChild(message);
        column.AddChild(choices);
        choices.AddThemeConstantOverride("separation", 7);
        for (int i = 1; i <= ClassroomSlot.Count; ++i)
        {
            int index = i;
            buttons.Add(Choice(choices, string.Empty, () => Pick(new ClassroomSlot(index))));
        }

        var footer = new HBoxContainer();
        choices.AddChild(footer);
        if (oldMenu != null && (!writing || ClassroomSlot.CurrentKind(GetTree().CurrentScene)
            is not (ClassroomSlot.Animal or ClassroomSlot.Draft)))
        {
            Choice(footer, writing ? "SLOT_CUSTOM" : "SLOT_OTHERS", () =>
            {
                Dismiss();
                oldMenu();
            });
        }

        if (GetParent() is PlantHabitat)
        {
            var toggle = Choice(footer, "SLOT_READ", () => { });
            toggle.Pressed += () =>
            {
                writing = !writing;
                toggle.Text = writing ? "SLOT_READ" : "SLOT_WRITE";
                Refresh();
            };
        }

        Choice(footer, "SLOT_BACK", () => Back());
        column.AddChild(confirmation);
        cancel = Choice(confirmation, "SLOT_CANCEL", () => Back());
        accept = Choice(confirmation, "SLOT_REPLACE", Confirm);
        var help = MakeLabel(16, new Color("a4cdd0"));
        help.Text = ClassroomPad.UsingPad ? "SLOT_PAD" : "SLOT_KEYS";
        column.AddChild(help);
        Refresh();
    }

    [RunOnKeyDown("ui_cancel", RunWhilePaused = true, OnlyUnhandled = false, Priority = 1060)]
    [RunOnKeyDown("classroom_pad_pause", RunWhilePaused = true, OnlyUnhandled = false, Priority = 1060)]
    public bool Back()
    {
        if (closed)
            return false;

        if (pending != null)
            Refresh(pending.Index);
        else
            Dismiss();

        return true;
    }

    private static Button Choice(Container row, string text, Action action)
    {
        var button = MakeButton(false);
        button.Text = text;
        button.CustomMinimumSize = new Vector2(0, 48);
        button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        button.AddThemeFontSizeOverride("font_size", 18);
        button.Pressed += action;
        row.AddChild(button);
        return button;
    }

    private void Refresh(int selected = 0)
    {
        pending = null;
        choices.Show();
        confirmation.Hide();
        title.Text = writing ? "SLOT_WRITE" : "SLOT_READ";
        var kind = ClassroomSlot.CurrentKind(GetTree().CurrentScene);
        message.Text = Tr(writing ? kind switch
        {
            ClassroomSlot.Animal => "SLOT_ANIMAL_INFO",
            ClassroomSlot.Draft => "SLOT_DRAFT_INFO",
            ClassroomSlot.Plant => "SLOT_PLANT_INFO",
            _ => "SLOT_INFO",
        } : "SLOT_PICK");

        var slots = Enumerable.Range(1, ClassroomSlot.Count).Select(i => new ClassroomSlot(i)).ToList();
        var newest = slots.Where(s => s.Kind != null).MaxBy(s => s.Date);
        foreach (var slot in slots)
        {
            var button = buttons[slot.Index - 1];
            var info = slot.Kind == null ? Tr("SLOT_EMPTY") :
                Tr(slot.Kind) + "　　" + slot.Date.ToLocalTime().ToString("yyyy-MM-dd  HH:mm");
            button.Text = Tr("SLOT_ROW").FormatSafe(slot.Index, info) +
                (slot == newest ? Tr("SLOT_NEW") : string.Empty);
        }

        if (selected == 0)
        {
            selected = writing ? slots.FirstOrDefault(s => s.Kind == null)?.Index ?? 1 : newest?.Index ?? 1;
        }

        buttons[selected - 1].GrabFocus();
    }

    private void Pick(ClassroomSlot slot)
    {
        if (closed || InProgressLoad.IsLoading || InProgressSave.IsSaving)
            return;

        if (slot.Kind == null && !writing)
        {
            message.Text = "SLOT_NONE";
            return;
        }

        pending = slot;
        if (writing && slot.Kind == null)
        {
            Confirm();
            return;
        }

        choices.Hide();
        confirmation.Show();
        title.Text = Tr(writing ? "SLOT_OVERWRITE" : "SLOT_OPEN").FormatSafe(slot.Index);
        string note = writing ? "SLOT_WARNING" : slot.Kind switch
        {
            ClassroomSlot.Animal => "SLOT_ANIMAL_INFO",
            ClassroomSlot.Draft => "SLOT_DRAFT_INFO",
            ClassroomSlot.Plant => "SLOT_PLANT_LOAD",
            _ => "SLOT_UNSAVED",
        };
        message.Text = buttons[slot.Index - 1].Text + "\n" + Tr(note);
        accept.Text = writing ? "SLOT_REPLACE" : "SLOT_GO";
        (writing ? cancel : accept).GrabFocus();
    }

    private void Confirm()
    {
        if (pending == null || closed || InProgressLoad.IsLoading || InProgressSave.IsSaving)
            return;

        try
        {
            if (writing)
                Store(pending);
            else
                Restore(pending);
        }
        catch (Exception e)
        {
            GD.PrintErr("Manual slot failed: ", e.Message);
            if (!closed)
            {
                Refresh();
                message.Text = writing ? "SLOT_FAILED" : "SLOT_BROKEN";
            }
        }
    }

    private void Store(ClassroomSlot slot)
    {
        var scene = GetTree().CurrentScene;
        var kind = ClassroomSlot.CurrentKind(scene) ?? throw new InvalidOperationException();
        if (kind is not (ClassroomSlot.Animal or ClassroomSlot.Draft or ClassroomSlot.Plant))
        {
            var save = saveNative ?? throw new InvalidOperationException();
            Dismiss();
            save(slot.RelativePath(kind));
            return;
        }

        slot.Publish(kind, path =>
        {
            bool saved = kind switch
            {
                ClassroomSlot.Plant => ClassroomGuide.CurrentGuide?.ActivePlant?.SaveTo(path) == true,
                ClassroomSlot.Draft => ((MacroscopicEditor)scene).SaveDraft(path),
                _ => scene is MacroscopicStage { Player: { Dead: false } player } &&
                    AnimalCollection.Remember(player.Species, path, player),
            };
            if (!saved)
                throw new IOException("Cannot save this stage now");
        });

        if (kind != ClassroomSlot.Plant)
            SaveHelper.MarkLastSaveToCurrentTime();

        Refresh(slot.Index);
        message.Text = Tr("SLOT_OK").FormatSafe(slot.Index);
    }

    private void Restore(ClassroomSlot slot)
    {
        var guide = ClassroomGuide.CurrentGuide;
        if (slot.Kind == ClassroomSlot.Plant)
        {
            if (guide == null)
                throw new InvalidOperationException();

            var plant = new PlantHabitat();
            try
            {
                plant.Start(null, 1, slot.Location);
            }
            catch
            {
                plant.Free();
                throw;
            }

            Dismiss();
            PauseMenu.Instance.Close(false);
            guide.EnterPlant(plant);
            return;
        }

        if (slot.Kind is ClassroomSlot.Animal or ClassroomSlot.Draft)
        {
            var game = AnimalCollection.Restore(slot.Location, out var progress);
            var state = slot.Kind == ClassroomSlot.Draft ? MainGameState.MacroscopicEditor :
                MainGameState.MacroscopicStage;
            var root = SceneManager.Instance.LoadScene(state).Instantiate();
            if (root is MacroscopicEditor editor)
            {
                editor.CurrentGame = game;
                editor.LoadingDraft = true;
            }
            else
            {
                var stage = (MacroscopicStage)root;
                stage.CurrentGame = game;
                stage.SlotProgress = progress;
            }

            Dismiss();
            guide?.StopPlant();
            PauseMenu.Instance.Close(false);
            PauseMenu.Instance.ReportStageTransition();
            MainMenu.OnEnteringGame(true, false);
            SceneManager.Instance.SwitchToScene(root);
            return;
        }

        var info = Save.LoadJustInfoFromSave(slot.Name);
        if (VersionUtils.Compare(info.ThriveVersion, Constants.Version) != 0)
        {
            Refresh(slot.Index);
            message.Text = "SLOT_VERSION";
            return;
        }

        Dismiss();
        guide?.StopPlant();
        SaveHelper.LoadSave(slot.Name);
    }

    private void Dismiss()
    {
        closed = true;
        Active = false;
        Hide();
        onReturn?.Invoke();
        if (IsInstanceValid(originalFocus) && originalFocus!.IsVisibleInTree())
            originalFocus.GrabFocus();

        QueueFree();
    }
}
