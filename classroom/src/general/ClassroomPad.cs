using System;
using Godot;

/// <summary>
///   Classroom shortcuts and a right-stick pointer. The left stick can still select menu buttons.
///   Outside gameplay the normal focus navigation and accept/cancel actions remain available.
/// </summary>
public partial class ClassroomPad : NodeWithInput
{
    private const string CaptureLock = "ClassroomPointer";

    private static Vector2 stick;
    private static Vector2 menuStick;
    private static bool navigating;

#pragma warning disable CA2213
    private static ClassroomPad? instance;
    private readonly ClassroomPager pager = new();

    private readonly TextureRect confirm = new()
    {
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        MouseFilter = Control.MouseFilterEnum.Ignore,
        Size = new Vector2(26, 26),
        Visible = false,
    };

    private readonly Label tip = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };
#pragma warning restore CA2213

    private ulong sceneId;
    private bool ascending;
    private bool descending;
    private bool clicking;
    private bool connected;
    private bool captureReleased;
    private float hintTime;
    private string? menuDirection;
    private double repeatDelay;

    public static bool SelectingButton => UsingPad && navigating;
    public static bool UsingPad { get; private set; }

    private bool InMenu => GetTree().CurrentScene is MainMenu or IEditorReportData ||
        PauseManager.Instance.Paused || ModalManager.Instance.IsTopMostPopupExclusive || ClassroomSlots.Active;

    public static bool HandleButton(InputEventJoypadButton button)
    {
        if (instance == null || !UsingPad || !button.Pressed || button.ButtonIndex is not
            (JoyButton.DpadUp or JoyButton.DpadDown or JoyButton.DpadLeft or JoyButton.DpadRight))
        {
            return false;
        }

        var scene = instance.GetTree().CurrentScene;
        if (instance.InMenu)
            navigating = true;

        if (ClassroomSlots.Active || ModalManager.Instance.IsTopMostPopupExclusive ||
            ClassroomGuide.CurrentGuide?.Reading == true || ClassroomGuide.PlantActive)
        {
            return false;
        }

        if (button.ButtonIndex is JoyButton.DpadUp or JoyButton.DpadDown)
        {
            if ((scene is IEditorReportData || PauseMenu.Instance.IsOpen || scene is MainMenu) &&
                instance.pager.Turn(button.ButtonIndex == JoyButton.DpadDown))
            {
                navigating = false;
                return true;
            }

            return false;
        }

        if (PauseManager.Instance.Paused || instance.GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit)
            return false;

        bool undo = button.ButtonIndex == JoyButton.DpadLeft;
        switch (scene)
        {
            case MicrobeEditor { EditorReady: true } cell:
                Change(cell.Undo, cell.Redo);
                break;
            case MulticellularEditor { EditorReady: true } colony:
                Change(colony.Undo, colony.Redo);
                break;
            case MacroscopicEditor { EditorReady: true } body:
                Change(body.Undo, body.Redo);
                break;
            default:
                return false;
        }

        return true;

        void Change(Action back, Action forward)
        {
            if (undo)
                back();
            else
                forward();
        }
    }

    public static bool HandleStickMotion(InputEventJoypadMotion motion)
    {
        // Keep the original movement events intact. Only menus use the sampled left stick.
        if (UsingPad && motion.Axis == JoyAxis.LeftX)
            menuStick.X = motion.AxisValue;
        else if (UsingPad && motion.Axis == JoyAxis.LeftY)
            menuStick.Y = motion.AxisValue;

        if (!UsingPad || motion.Axis is not (JoyAxis.RightX or JoyAxis.RightY))
            return false;

        if (motion.Axis == JoyAxis.RightX)
            stick.X = motion.AxisValue;
        else
            stick.Y = motion.AxisValue;

        if (stick.LengthSquared() > 0.05f)
            navigating = false;

        // Still pass neutral events to the camera so it can release a held direction.
        return Math.Abs(motion.AxisValue) > 0.12f;
    }

    public override void _Ready()
    {
        base._Ready();
        instance = this;
        AddChild(pager);
        ProcessMode = ProcessModeEnum.Always;
        var layer = new CanvasLayer { Layer = 98 };
        AddChild(layer);
        var focusLayer = new CanvasLayer { Layer = 129 };
        AddChild(focusLayer);
        focusLayer.AddChild(confirm);
        UpdateConfirmIcon(null, EventArgs.Empty);
        KeyPromptHelper.ControllerTypeChanged += UpdateConfirmIcon;
        layer.AddChild(tip);
        tip.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        tip.OffsetTop = -112;
        tip.OffsetBottom = -78;
        tip.AddThemeFontSizeOverride("font_size", 17);
        tip.AddThemeConstantOverride("outline_size", 7);
        tip.AddThemeColorOverride("font_outline_color", new Color("062439"));
        tip.Hide();
        Input.Singleton.JoyConnectionChanged += OnConnection;
        connected = Input.GetConnectedJoypads().Count > 0;
        UsingPad = connected;
    }

    public override void _ExitTree()
    {
        Input.Singleton.JoyConnectionChanged -= OnConnection;
        KeyPromptHelper.ControllerTypeChanged -= UpdateConfirmIcon;
        ResetControls();
        instance = null;
        UsingPad = false;
        base._ExitTree();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
            ResetControls();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        var scene = GetTree().CurrentScene;
        ulong id = scene?.GetInstanceId() ?? 0;
        if (sceneId != id)
        {
            ResetControls();
            sceneId = id;
            hintTime = 9;
        }

        if (!connected || scene == null || InputManager.PerformingRebind)
        {
            tip.Hide();
            confirm.Hide();
            return;
        }

        if (!captureReleased && GetWindow().HasFocus())
        {
            MouseCaptureManager.ReportOpenCapturePrevention(CaptureLock);
            captureReleased = true;
        }

        if (InMenu && GetWindow().HasFocus())
        {
            NavigateMenu(delta);
        }
        else
        {
            navigating = false;
            menuStick = Vector2.Zero;
            menuDirection = null;
        }

        UpdateFocusHint(scene);
        hintTime -= (float)delta;
        tip.OffsetTop = -112;
        tip.OffsetBottom = -78;
        tip.Text = scene is IEditorReportData ? "PAD_EDITOR" :
            scene is MacroscopicStage ? "PAD_CURSOR_ANIMAL" : "PAD_CURSOR";
        tip.Visible = hintTime > 0 && !PauseManager.Instance.Paused && scene is not MainMenu;
        if (GetWindow().HasFocus())
            MovePointer((float)delta);

        if (PauseManager.Instance.Paused || ModalManager.Instance.IsTopMostPopupExclusive)
        {
            ascending = descending = false;
            tip.Hide();
            return;
        }

        if (scene is MacroscopicStage { Player: { } player, MovingToEditor: false } animal)
        {
            if (GetWindow().HasFocus())
            {
                float turn = Input.GetActionStrength("ui_right") - Input.GetActionStrength("ui_left");
                animal.RotateCamera(-turn * (float)delta * 1.9f, 0);
            }

            if (ascending)
                player.SwimUpOrJump(delta);
            else if (descending && player.MovementMode == MovementMode.Swimming)
                player.SwimDownOrCrouch(delta);
        }
    }

    [RunOnKeyChange("classroom_pad_a", OnlyUnhandled = false, RunWhilePaused = true, Priority = 1100)]
    public bool Accept(bool down)
    {
        bool useFocus = InMenu && navigating && GetViewport().GuiGetFocusOwner() is { } focused &&
            focused.IsVisibleInTree();
        if (clicking || (UsingPad && down && !useFocus))
        {
            Click(down);
            return true;
        }

        return false;
    }

    [RunOnKeyChange("classroom_pad_up", OnlyUnhandled = false, Priority = 1000)]
    public bool Rise(bool down)
    {
        if (!CanPlay() || GetTree().CurrentScene is not MacroscopicStage)
            return false;

        ascending = down;
        return true;
    }

    [RunOnKeyChange("classroom_pad_down", OnlyUnhandled = false, Priority = 1000)]
    public bool Dive(bool down)
    {
        if (!CanPlay() || GetTree().CurrentScene is not MacroscopicStage)
            return false;

        descending = down;
        return true;
    }

    [RunOnKeyDown("classroom_pad_x", OnlyUnhandled = false, Priority = 800)]
    public bool Interact()
    {
        if (!CanPlay())
            return false;

        if (GetTree().CurrentScene is MicrobeStage stage)
        {
            stage.GetNode<PlayerMicrobeInput>("PlayerMicrobeInput").ToggleEngulf();
            return true;
        }

        if (GetTree().CurrentScene is MacroscopicStage { Player: { } animal } world &&
            animal.Species.MacroscopicType == MacroscopicSpeciesType.Awakened)
        {
            world.AttemptPlayerWorldInteraction();
            return true;
        }

        return false;
    }

    [RunOnKeyDown("classroom_pad_y", OnlyUnhandled = false, Priority = 800)]
    public bool Reproduce()
    {
        if (!CanPlay())
            return false;

        switch (GetTree().CurrentScene)
        {
            case MicrobeStage { HasAlivePlayer: true, MovingToEditor: false } cell:
                if (cell.HUD.Growth != null && !cell.HUD.CanEditBody)
                    ClassroomGuide.CurrentGuide?.ShowGrowth();
                else
                    cell.HUD.EditorButtonPressed();

                return true;
            case MacroscopicStage { Player: { } player, MovingToEditor: false } animal:
                if (player.CanReproduce)
                    animal.HUD.EditorButtonPressed();
                else
                    SaveStatusOverlay.Instance.ShowMessage(Tr("ANIMAL_NUTRIENTS"));

                return true;
            default:
                return false;
        }
    }

    [RunOnKeyDown("classroom_pad_pause", OnlyUnhandled = false, RunWhilePaused = true, Priority = 800)]
    public bool Pause()
    {
        navigating = true;
        if (GetTree().CurrentScene is MicrobeStage { HUD.Paused: true } cell && !PauseMenu.Instance.IsOpen)
        {
            cell.HUD.PauseButtonPressed(false);
            return true;
        }

        if (PauseManager.Instance.Paused && !PauseMenu.Instance.IsOpen)
            return false;

        return PauseMenu.Instance.EscapeKeyPressed();
    }

    private static bool CanPlay()
    {
        return !PauseManager.Instance.Paused && !ModalManager.Instance.IsTopMostPopupExclusive && !ClassroomSlots.Active;
    }

    private void NavigateMenu(double delta)
    {
        // Separate activation and release thresholds prevent stick drift from repeating a step.
        float x = Math.Abs(menuStick.X);
        float y = Math.Abs(menuStick.Y);
        float strength = Math.Max(x, y);
        if (strength < 0.32f)
            menuDirection = null;

        if (strength < 0.58f)
            return;

        navigating = true;
        bool horizontal = x > y;
        if (menuDirection != null && Math.Abs(x - y) < 0.2f)
            horizontal = menuDirection is "ui_left" or "ui_right";

        string direction = horizontal ? (menuStick.X < 0 ? "ui_left" : "ui_right") :
            (menuStick.Y < 0 ? "ui_up" : "ui_down");
        bool repeat = menuDirection == direction;
        if (repeat && (repeatDelay -= delta) > 0)
            return;

        menuDirection = direction;
        repeatDelay = repeat ? 0.16 : 0.45;

        // Use UI actions rather than D-pad buttons, which also trigger classroom shortcuts.
        var view = GetViewport();
        using var step = new InputEventAction { Action = direction, Pressed = true, Strength = 1 };
        view.PushInput(step, true);
        using var release = new InputEventAction { Action = direction, Pressed = false };
        view.PushInput(release, true);
    }

    private void UpdateConfirmIcon(object? sender, EventArgs args)
    {
        confirm.Texture = GD.Load<Texture2D>(KeyPromptHelper.GetPathForControllerButton(JoyButton.A));
    }

    private void UpdateFocusHint(Node scene)
    {
        if (!navigating || (scene is MicrobeStage or MacroscopicStage && CanPlay()) ||
            GetViewport().GuiGetFocusOwner() is not BaseButton { Disabled: false } button ||
            !button.IsVisibleInTree() || button is Button { Text: "PAD_SEND" })
        {
            confirm.Hide();
            return;
        }

        var rect = button.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, button.Size);
        var area = GetViewport().GetVisibleRect();
        var left = rect.Position.X - confirm.Size.X - 3;
        var target = new Vector2(left < 0 ? rect.End.X + 3 : left, rect.GetCenter().Y - confirm.Size.Y / 2);
        confirm.Position = target.Clamp(Vector2.Zero, area.Size - confirm.Size).Round();
        confirm.Show();
    }

    private void OnConnection(long device, bool added)
    {
        if (!added)
            ResetControls();

        connected = added || Input.GetConnectedJoypads().Count > 0;

        UsingPad = connected;
        hintTime = 9;
    }

    private void MovePointer(float delta)
    {
        float force = Math.Clamp((stick.Length() - 0.2f) / 0.8f, 0, 1);
        if (force <= 0 || MouseCaptureManager.Captured)
            return;

        var view = GetViewport();
        var size = view.GetVisibleRect().Size;
        var step = stick.Normalized() * (force * force * size.X * 0.85f * Math.Min(delta, 0.05f));
        var point = (view.GetMousePosition() + step).Clamp(Vector2.One, size - Vector2.One);
        view.WarpMouse(point);
    }

    private void Click(bool down)
    {
        clicking = down;
        var view = GetViewport();
        var point = view.GetMousePosition();
        var click = new InputEventMouseButton
        {
            Position = point,
            GlobalPosition = point,
            ButtonIndex = MouseButton.Left,
            ButtonMask = down ? MouseButtonMask.Left : 0,
            Pressed = down,
        };
        Invoke.Instance.Queue(() =>
        {
            using (click)
            {
                if (IsInstanceValid(view))
                    view.PushInput(click, true);
            }
        });
    }

    private void ResetControls()
    {
        ascending = descending = false;
        if (clicking)
            Click(false);

        if (captureReleased)
            MouseCaptureManager.ReportClosedCapturePrevention(CaptureLock);

        captureReleased = false;
        navigating = false;
        stick = Vector2.Zero;
        menuStick = Vector2.Zero;
        menuDirection = null;
    }
}
