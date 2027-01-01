using System;
using Godot;
using Newtonsoft.Json;

/// <summary>
///   Shows a key prompt that reacts to being pressed down
/// </summary>
/// <remarks>
///   <para>
///     This is a <see cref="CenterContainer"/> so that this can show two images layered on top of each other
///   </para>
/// </remarks>
public partial class KeyPrompt : CenterContainer
{
    /// <summary>
    ///   If true reacts when the user presses the key
    /// </summary>
    [Export]
    public bool ShowPress = true;

    /// <summary>
    ///   Colour modulation when unpressed
    /// </summary>
    [Export]
    public Color UnpressedColour = new(1, 1, 1, 1);

    /// <summary>
    ///   Colour modulation when pressed
    /// </summary>
    [Export]
    public Color PressedColour = new(0.7f, 0.7f, 0.7f, 1);

#pragma warning disable CA2213
    protected TextureRect? primaryIcon;
    protected TextureRect secondaryIcon = null!;
#pragma warning restore CA2213

    private const float SmallPrimaryIconScale = 0.45f;

#pragma warning disable CA2213
    private Label? controllerBadge;
#pragma warning restore CA2213

    private string actionName = string.Empty;
    private StringName? resolvedActionName;

    private bool dirty;
    private bool useSmallPrimaryIcon;

    /// <summary>
    ///   Name of the action this key prompt shows
    /// </summary>
    [Export]
    public string ActionName
    {
        get => actionName;
        set
        {
            if (value == actionName)
                return;

            actionName = value;
            dirty = true;

            if (!string.IsNullOrEmpty(value))
            {
                resolvedActionName = new StringName(value);
            }
            else
            {
                resolvedActionName?.Dispose();
                resolvedActionName = null;
            }
        }
    }

    [JsonIgnore]
    public StringName? ResolvedAction => resolvedActionName;

    public override void _Ready()
    {
        base._Ready();

        primaryIcon = GetNode<TextureRect>("Primary");
        secondaryIcon = GetNode<TextureRect>("Secondary");

        dirty = true;
    }

    public override void _EnterTree()
    {
        base._EnterTree();

        // TODO: should this rather happen in _Ready and unregister happen in dispose? (seems to perform fine enough
        // currently)
        KeyPromptHelper.IconsChanged += OnIconsChanged;
        InputDataList.InputsRemapped += OnIconsChanged;
        dirty = true;
    }

    public override void _ExitTree()
    {
        base._ExitTree();

        KeyPromptHelper.IconsChanged -= OnIconsChanged;
        InputDataList.InputsRemapped -= OnIconsChanged;
    }

    public override void _Process(double delta)
    {
        // Skip processing when not visible to save quite a bit of processing time from any existing prompts
        // Note this doesn't use IsVisibleInTree as that is also a processing intensive method. Instead, this relies on
        // the tutorial etc. to set this hidden itself.
        if (!Visible)
            return;

        if (dirty)
            Refresh();

        if (!ShowPress)
        {
            // TODO: reset the pressed status colour if it was previously pressed?
            return;
        }

        if (resolvedActionName == null || !Input.IsActionPressed(resolvedActionName))
        {
            primaryIcon!.SelfModulate = UnpressedColour;
        }
        else
        {
            primaryIcon!.SelfModulate = PressedColour;
        }
    }

    public override void _Notification(int what)
    {
        base._Notification(what);

        if (what == NotificationResized)
        {
            ApplySize();
        }
    }

    protected virtual void ApplySize()
    {
        if (primaryIcon == null)
            return;

        var size = Size;
        primaryIcon.CustomMinimumSize = useSmallPrimaryIcon ? size * SmallPrimaryIconScale : size;
        secondaryIcon.CustomMinimumSize = size;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            resolvedActionName?.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>
    ///   Refreshes this buttons icon. Automatically called after being marked dirty on the next process this is
    ///   visible.
    /// </summary>
    private void Refresh()
    {
        dirty = false;

        if (primaryIcon == null)
            return;

        if (controllerBadge != null)
            controllerBadge.Hide();

        primaryIcon.Show();
        ApplySize();

        if (string.IsNullOrEmpty(ActionName))
        {
            useSmallPrimaryIcon = false;
            ApplySize();

            primaryIcon.Texture = null;
            secondaryIcon.Visible = false;
        }
        else
        {
            if (LaunchOptions.Classroom && KeyPromptHelper.InputMethod == ActiveInputMethod.Controller &&
                GetParent()?.GetParent()?.GetParent() is ActionButton && TryShowControllerBadge())
            {
                return;
            }

            var (primaryTexture, secondaryTexture, smallPrimaryIcon) =
                KeyPromptHelper.GetTextureForActionWithDisplayOptions(ActionName);

            primaryIcon.Texture = primaryTexture;
            useSmallPrimaryIcon = secondaryTexture != null && smallPrimaryIcon;
            ApplySize();

            if (secondaryTexture != null)
            {
                secondaryIcon.Texture = secondaryTexture;
                secondaryIcon.Visible = true;
            }
            else
            {
                secondaryIcon.Visible = false;
            }
        }
    }

    // Shoulder and trigger textures lose their lettering when reduced to a 26-pixel square.
    private bool TryShowControllerBadge()
    {
        bool playStation = KeyPromptHelper.ActiveControllerType is ControllerType.PlayStation3 or
            ControllerType.PlayStation4 or ControllerType.PlayStation5;
        string? caption = null;
        foreach (var input in InputMap.ActionGetEvents(ActionName))
        {
            if (input is not (InputEventJoypadMotion or InputEventJoypadButton))
                continue;

            caption = input switch
            {
                InputEventJoypadButton { ButtonIndex: JoyButton.LeftShoulder } => playStation ? "L1" : "LB",
                InputEventJoypadButton { ButtonIndex: JoyButton.RightShoulder } => playStation ? "R1" : "RB",
                InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft } => playStation ? "L2" : "LT",
                InputEventJoypadMotion { Axis: JoyAxis.TriggerRight } => playStation ? "R2" : "RT",
                _ => null,
            };
            if (caption == null)
                return false;

            break;
        }

        if (caption == null && ActionName == "g_interact")
            return false;

        if (controllerBadge == null)
        {
            controllerBadge = new Label { MouseFilter = MouseFilterEnum.Ignore };
            controllerBadge.AddThemeFontSizeOverride("font_size", 14);
            controllerBadge.AddThemeColorOverride("font_color", Colors.White);
            var style = new StyleBoxFlat { BgColor = new Color("092336"), BorderColor = new Color("77ebdf") };
            style.SetBorderWidthAll(1);
            style.SetCornerRadiusAll(5);
            style.SetContentMarginAll(2);
            controllerBadge.AddThemeStyleboxOverride("normal", style);
            AddChild(controllerBadge);
        }

        controllerBadge.Text = caption ?? Tr("PAD_CLICK");
        controllerBadge.Show();
        primaryIcon!.Hide();
        secondaryIcon.Hide();
        return true;
    }

    private void OnIconsChanged(object? sender, EventArgs args)
    {
        dirty = true;
    }
}
