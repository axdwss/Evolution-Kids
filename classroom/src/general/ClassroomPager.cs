using System;
using System.Collections.Generic;
using Godot;

/// <summary>
///   Large page targets beside long panels. Keep the original scrollbar for fine movement.
/// </summary>
public partial class ClassroomPager : CanvasLayer
{
    private readonly List<PagePair> pairs = new();
    private double refresh;

    public override void _Ready()
    {
        base._Ready();
        Layer = 100;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        var scene = GetTree().CurrentScene;
        if (scene == null || ClassroomSlots.Active || ClassroomGuide.PlantActive ||
            ModalManager.Instance.IsTopMostPopupExclusive || ClassroomGuide.CurrentGuide?.Reading == true ||
            (scene is not (IEditorReportData or MainMenu) && !PauseMenu.Instance.IsOpen))
        {
            Hide();
            refresh = 0;
            return;
        }

        Show();
        refresh -= delta;
        if (refresh <= 0)
        {
            Collect(PauseMenu.Instance.IsOpen ? PauseMenu.Instance : scene);
            refresh = 0.28;
        }

        var area = GetViewport().GetVisibleRect();
        foreach (var pair in pairs)
            pair.Update(area);
    }

    public bool Turn(bool forward)
    {
        if (!Visible)
            return false;

        var view = GetViewport();
        var hovered = view.GuiGetHoveredControl();
        var focus = view.GuiGetFocusOwner();
        PagePair? best = null;
        int highest = 0;
        foreach (var pair in pairs)
        {
            int score = pair.Score(hovered, focus);
            if (score > highest)
            {
                best = pair;
                highest = score;
            }
        }

        if (best == null)
            return false;

        best.Turn(forward);
        return true;
    }

    private void Collect(Node root)
    {
        int count = 0;
        foreach (var node in root.FindChildren("*", "ScrollContainer", true, false))
        {
            if (node is not ScrollContainer scroll || !scroll.IsVisibleInTree() ||
                scroll.Size.Y < 134 || scroll.Size.X < 145 ||
                !scroll.GetVScrollBar().Visible || scroll.GetViewport() != GetViewport())
            {
                continue;
            }

            if (pairs.Count == count)
                pairs.Add(new PagePair(this));

            pairs[count++].Target = scroll;
        }

        while (count < pairs.Count)
            pairs[count++].Target = null;
    }

    // Godot owns the controls through the CanvasLayer.
#pragma warning disable CA1001
    private sealed class PagePair
#pragma warning restore CA1001
    {
        private const int Width = 76;
        private const int Height = 104;
        private readonly VBoxContainer panel = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
        private readonly Button up;
        private readonly Button down;

        public PagePair(CanvasLayer parent)
        {
            parent.AddChild(panel);
            up = Make("SLOT_UP", false);
            down = Make("SLOT_DOWN", true);
        }

        public ScrollContainer? Target { get; set; }

        public void Update(Rect2 area)
        {
            if (!IsInstanceValid(Target) || !Target!.IsVisibleInTree() || !Target.GetVScrollBar().Visible)
            {
                panel.Hide();
                return;
            }

            var rect = Target.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, Target.Size);
            var clipped = area.Intersection(rect);
            if (clipped.Size.Y < Height || clipped.Size.X < 100)
            {
                panel.Hide();
                return;
            }

            float x = rect.GetCenter().X < area.GetCenter().X ? rect.End.X + 10 : rect.Position.X - Width - 10;
            if (x < 0 || x + Width > area.End.X)
                x = rect.End.X - Width - 8;

            panel.Position = new Vector2(Math.Clamp(x, 0, area.End.X - Width), clipped.GetCenter().Y - Height / 2).Round();
            panel.Show();
            var bar = Target.GetVScrollBar();
            up.Disabled = bar.Value <= bar.MinValue + 0.5;
            down.Disabled = bar.Value + bar.Page >= bar.MaxValue - 0.5;
        }

        public int Score(Control? hovered, Control? focused)
        {
            if (!panel.Visible || !IsInstanceValid(Target) || !Target!.IsVisibleInTree())
                return 0;

            if (hovered != null && (hovered == Target || Target.IsAncestorOf(hovered) || panel.IsAncestorOf(hovered)))
                return 4;

            if (focused != null && Target.IsAncestorOf(focused))
                return 3;

            return Target.GetGlobalRect().Position.X < 150 ? 2 : 1;
        }

        public void Turn(bool forward)
        {
            if (!IsInstanceValid(Target) || !Target!.IsVisibleInTree())
                return;

            var bar = Target.GetVScrollBar();
            int amount = Math.Max(60, (int)(bar.Page * 0.82));
            Target.ScrollVertical = Math.Clamp(Target.ScrollVertical + (forward ? amount : -amount),
                0, Math.Max(0, (int)Math.Ceiling(bar.MaxValue - bar.Page)));
        }

        private Button Make(string key, bool forward)
        {
            var button = LifeClassroom.MakeButton(false);
            button.Text = key;
            button.CustomMinimumSize = new Vector2(Width, 48);
            button.AddThemeFontSizeOverride("font_size", 17);
            button.FocusMode = Control.FocusModeEnum.None;
            button.Pressed += () => Turn(forward);
            panel.AddChild(button);
            return button;
        }
    }
}
