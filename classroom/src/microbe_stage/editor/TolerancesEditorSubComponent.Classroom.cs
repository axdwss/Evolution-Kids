using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class TolerancesEditorSubComponent
{
    internal void LinkResistanceWarnings(ToleranceWarningsPanel warnings, Action showTab)
    {
        Link(warnings.OxygenConditionContainer, false);
        Link(warnings.UVConditionContainer, true);

        void Link(HBoxContainer row, bool uv)
        {
            if (row.HasMeta("classroom_resistance"))
                return;

            row.SetMeta("classroom_resistance", true);
            row.MouseFilter = MouseFilterEnum.Stop;
            row.MouseDefaultCursorShape = CursorShape.PointingHand;
            foreach (var item in row.GetChildren().OfType<Control>())
                item.MouseFilter = MouseFilterEnum.Ignore;

            row.GuiInput += input =>
            {
                if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
                    return;

                row.AcceptEvent();
                showTab();
                if (IsVisibleInTree())
                    ExplainResistance(uv);
            };
        }
    }

    private static float Effect(OrganelleDefinition part, bool uv)
    {
        return uv ? part.ToleranceModifierUV - Constants.TOLERANCE_UV_HEX_DEBUFF * part.HexCount :
            part.ToleranceModifierOxygen;
    }

    // Use the actual specialization and size calculations on a temporary list. No placement or MP transaction.
    private static float SimulateResistance(IReadOnlyList<OrganelleTemplate> parts, bool uv)
    {
        var bonus = MicrobeInternalCalculations.CalculateSpecializationBonus(parts,
            new Dictionary<OrganelleDefinition, int>());
        var values = MicrobeEnvironmentalToleranceCalculations.ToleranceValues.MakeEmpty();
        MicrobeEnvironmentalToleranceCalculations.ApplyOrganelleEffectsOnTolerances(parts, bonus, ref values);
        return uv ? values.UVResistance : values.OxygenResistance;
    }

    private void AddResistanceHelp(HBoxContainer row, bool uv)
    {
        var icon = row.GetNode<TextureRect>("TextureRect").Texture;
        foreach (var child in row.GetChildren().OfType<Control>())
            child.Hide();

        var button = new Button
        {
            Text = uv ? "RESIST_UV_HELP" : "RESIST_OXYGEN_HELP",
            Icon = icon,
            ExpandIcon = true,
            CustomMinimumSize = new Vector2(0, 35),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        button.AddThemeConstantOverride("icon_max_width", 24);
        button.AddThemeFontSizeOverride("font_size", 17);
        button.Pressed += () => ExplainResistance(uv);
        row.AddChild(button);
    }

    private void ExplainResistance(bool uv)
    {
        var guide = ClassroomGuide.CurrentGuide;
        if (guide == null)
            return;

        CalculateOrganelleModifiers();
        var biome = Editor.CurrentPatch.Biome;
        var target = uv ? biome.CalculateUVFactor() : biome.CalculateOxygenResistanceFactor();
        var slider = uv ? uvResistanceSlider : oxygenResistanceSlider;
        var knob = uv ? CurrentTolerances.UVResistance : CurrentTolerances.OxygenResistance;
        var modifier = uv ? organelleModifiers.UVResistance : organelleModifiers.OxygenResistance;
        var baseline = uv ? Constants.TOLERANCE_UV_DEFAULT_VALUE : 0;
        var total = Math.Max(0, baseline + knob + modifier);
        var enough = total + 0.00001f >= target;
        var summary = string.Format(Tr(enough ? "RESIST_OK" : "RESIST_GAP"),
            total * 100, target * 100, (target - total) * 100);

        // The displayed total is clamped at zero. A negative modifier still has to be offset in full.
        var needed = target - baseline - modifier;
        var step = uv ? Constants.TOLERANCE_UV_STEP : Constants.TOLERANCE_OXYGEN_STEP;
        var explanation = ExplainParts(uv) + "\n" +
            string.Format(Tr("RESIST_PARTS"), modifier * 100, knob * 100, slider.MaxValue * 100) + "\n";
        if (!enough && baseline + knob + modifier < 0)
            explanation += Tr("RESIST_OFFSET");

        if (enough)
            explanation += Tr("RESIST_KEEP");
        else if (needed <= slider.MaxValue + 0.00001)
            explanation += string.Format(Tr("RESIST_SLIDE"), Math.Ceiling((needed - 0.00001) / step) * step * 100);
        else
            explanation += string.Format(Tr("RESIST_MORE"), (needed - slider.MaxValue) * 100);

        var choices = new List<(string Text, Action Locate)>();
        string note;
        if (Editor is MicrobeEditor microbe)
        {
            var organelles = microbe.EditedCellOrganelles;
            AddPartChoices(uv, organelles, microbe.ClassroomCell.CanLocatePart, () => microbe.ClassroomCell, choices);
            var best = SimulationParameters.Instance.GetOrganelleType(uv ? "melanosome" : "bioluminescentVacuole");
            note = Tr("RESIST_PREVIEW");
            if (!enough && !microbe.ClassroomCell.CanLocatePart(best))
            {
                if (!microbe.ClassroomCell.HasNucleus)
                    note = string.Format(Tr("RESIST_NUCLEUS"), best.NameWithoutSpecialCharacters);
                else if (uv)
                    note = Tr("RESIST_MELANIN");
            }
        }
        else if (Editor is MulticellularEditor multi)
        {
            // Changes to one cell type affect every copy in the body. Prefer a common type with a drawback.
            var cells = multi.ClassroomCells;
            var type = Enumerable.Range(0, cells.Count).GroupBy(i => cells[i].Data!.ModifiableCellType)
                .OrderByDescending(g => g.Count() *
                    g.Key.ModifiableOrganelles.Sum(o => Math.Max(0, -Effect(o.Definition, uv))))
                .ThenByDescending(g => g.Count()).FirstOrDefault()?.Key;
            if (type != null)
            {
                var hasNucleus = type.ModifiableOrganelles.Any(o => o.Definition.InternalName == "nucleus");
                AddPartChoices(uv, type.ModifiableOrganelles, part =>
                    (!part.RequiresNucleus || hasNucleus) &&
                    part.IncompatibleMembraneNames?.Contains(type.MembraneType.InternalName) != true &&
                    multi.CurrentGame.GameWorld.UnlockProgress.IsUnlocked(part, Editor.UnlocksDataSource,
                        multi.CurrentGame, false), () => multi.OpenClassroomCell(type), choices);
            }

            note = type == null ? Tr("RESIST_HABITAT") : string.Format(Tr("RESIST_MULTI"), type.CellTypeName);
        }
        else
        {
            note = Tr("RESIST_HABITAT");
        }

        if (choices.Count == 0 && !enough && needed > slider.MaxValue)
            note = Tr("RESIST_HABITAT");

        guide.ShowResistance(uv, summary, explanation, choices, note);
    }

    private string ExplainParts(bool uv)
    {
        if (Editor is not MicrobeEditor microbe)
            return Tr(uv ? "RESIST_UV_WHY" : "RESIST_OXYGEN_WHY");

        var parts = microbe.EditedCellOrganelles;
        if (uv)
        {
            return string.Format(Tr("RESIST_UV_SIZE"), parts.Sum(o => o.Definition.HexCount),
                Constants.TOLERANCE_UV_HEX_DEBUFF * 100);
        }

        var sensitive = parts.Where(o => o.Definition.ToleranceModifierOxygen < 0)
            .GroupBy(o => o.Definition).OrderBy(g => g.Count() * g.Key.ToleranceModifierOxygen).FirstOrDefault();
        return sensitive == null ? Tr("RESIST_OXYGEN_WHY") :
            string.Format(Tr("RESIST_SENSITIVE"), sensitive.Count(), sensitive.Key.NameWithoutSpecialCharacters,
                -sensitive.Count() * sensitive.Key.ToleranceModifierOxygen * 100);
    }

    private void AddPartChoices(bool uv, IReadOnlyList<OrganelleTemplate> parts,
        Func<OrganelleDefinition, bool> available, Func<CellEditorComponent> open,
        List<(string Text, Action Locate)> choices)
    {
        var single = Editor is MicrobeEditor;
        var before = single ? SimulateResistance(parts, uv) : 0;
        var additions = SimulationParameters.Instance.GetAllOrganelles()
            .Where(p => !p.Unimplemented && Effect(p, uv) > 0 && available(p))
            .Select(p => (Part: p, Gain: single ?
                SimulateResistance(parts.Append(new OrganelleTemplate(p, default, 0)).ToList(), uv) - before :
                Effect(p, uv)))
            .Where(p => p.Gain > 0.0001f).OrderByDescending(p => p.Gain).Take(3);
        foreach (var (part, gain) in additions)
        {
            var caption = string.Format(Tr(single ? "RESIST_ADD" : "RESIST_ADD_MULTI"),
                part.NameWithoutSpecialCharacters, gain * 100);
            choices.Add((caption, () => open().LocateClassroomPart(part, false)));
        }

        if (parts.Count < 2)
            return;

        // Never direct a child to delete the nucleus or the bond holding a multicellular organism together.
        foreach (var group in parts.GroupBy(o => o.Definition)
                     .Where(g => g.Key.InternalName is not ("nucleus" or "bindingAgent") && Effect(g.Key, uv) < 0)
                     .OrderBy(g => g.Count() * Effect(g.Key, uv)))
        {
            var part = group.Key;
            var gain = 0.0f;
            if (single)
            {
                var remaining = parts.ToList();
                remaining.Remove(group.First());
                gain = SimulateResistance(remaining, uv) - before;
                if (gain <= 0.0001f)
                    continue;
            }

            var caption = string.Format(Tr(single ? "RESIST_REMOVE" : "RESIST_REMOVE_MULTI"),
                part.NameWithoutSpecialCharacters, group.Count(), gain * 100);
            choices.Add((caption, () => open().LocateClassroomPart(part, true)));
            break;
        }
    }
}
