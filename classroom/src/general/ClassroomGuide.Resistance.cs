using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class ClassroomGuide
{
    // The scene tree owns the controls.
#pragma warning disable CA2213
    private readonly VBoxContainer resistanceChoices = new();
    private ClassroomPartMarker? partMarker;
#pragma warning restore CA2213

    internal void ShowResistance(bool uv, string summary, string explanation,
        List<(string Text, Action Locate)> choices, string note)
    {
        Open();
        Page(uv ? "UV_PROTECTION" : "OXYGEN_RESISTANCE", "RESIST_PREVIEW");
        questions.Hide();
        options.Hide();
        details.Text = summary;
        description.Text = explanation;
        source.Text = note;
        snapshot["lesson"] = heading.Text + "。" + summary + "。" + explanation + "。" +
            string.Join("。", choices.Select(c => c.Text.TrimEnd('›', '　', ' '))) + "。" + note;

        foreach (var child in resistanceChoices.GetChildren())
        {
            resistanceChoices.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var (text, locate) in choices)
        {
            var button = MakeButton(text, () =>
            {
                Close();
                locate();
            });
            button.AddThemeColorOverride("font_color", new Color(0.58f, 1, 0.89f));
            resistanceChoices.AddChild(button);
        }

        resistanceChoices.Visible = choices.Count > 0;
        closeButton.GrabFocus();
    }

    internal void MarkPart(CellEditorComponent cell, MicrobePartSelection? tile, OrganelleDefinition part, bool remove)
    {
        if (IsInstanceValid(partMarker))
            partMarker!.QueueFree();

        partMarker = new ClassroomPartMarker();
        AddChild(partMarker);
        partMarker.Start(cell, tile, part, remove);
    }
}
