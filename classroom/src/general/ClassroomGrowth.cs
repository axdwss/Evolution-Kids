using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
///   A snapshot of the current body plan. Actual growth is checked separately in the water.
/// </summary>
public sealed class ClassroomGrowth
{
    public const int Size = Constants.COLONY_SIZE_REQUIRED_FOR_MACROSCOPIC;
    public const int GreenMinimum = 3;
    public const int TypeMinimum = 2;

    private readonly List<(bool Passed, string Text)> animal = new();
    private readonly List<(bool Passed, string Text)> plant = new();

    public ClassroomGrowth(IReadOnlyList<HexWithData<CellTemplate>> cells, MulticellularReproductionMethod method)
    {
        CellBodyPlanInternalCalculations.CalculateMacroscopicConditions(cells, method, animal);
        var types = new HashSet<string>();
        bool cellulose = cells.Count > 0;

        foreach (var hex in cells)
        {
            var cell = hex.Data!;
            var type = cell.ModifiableCellType;
            types.Add(cell.ReadableName);
            if (type.ModifiableOrganelles.Any(o => o.Definition.InternalName is "chloroplast" or "chromatophore"))
                ++Green;

            if (type.MembraneType.InternalName != "cellulose")
                cellulose = false;
        }

        Count = cells.Count;
        Types = types.Count;
        plant.Add(animal[0]);
        plant.Add((Types >= TypeMinimum, T("GROW_TYPES").FormatSafe(Types, TypeMinimum)));
        plant.Add((Green >= GreenMinimum, T("GROW_GREEN").FormatSafe(Green, GreenMinimum)));
        plant.Add((cellulose, T("GROW_WALL")));
    }

    public int Count { get; }
    public int Types { get; }
    public int Green { get; }
    public bool PlantReady => plant.All(c => c.Passed);
    public bool AnimalReady => animal.All(c => c.Passed);

    public string Summary(bool forPlant)
    {
        var list = forPlant ? plant : animal;
        return string.Join("\n", list.Select(c => T(c.Passed ? "GROW_DONE" : "GROW_TODO") + c.Text));
    }

    public string Next(bool forPlant)
    {
        if (forPlant)
        {
            if (!plant[2].Passed)
                return T("GROW_ADD_GREEN");
            if (!plant[1].Passed)
                return T("GROW_ADD_TYPES");
            if (!plant[0].Passed)
                return T("GROW_ADD_CELLS");
            if (!plant[3].Passed)
                return T("GROW_ADD_WALL");
        }
        else
        {
            if (!animal[2].Passed)
                return T("GROW_ADD_TYPES");
            if (!animal[0].Passed)
                return T("GROW_ADD_CELLS");
            if (!animal[1].Passed)
                return T("GROW_BUD");
            if (!animal[4].Passed)
                return T("GROW_NEIGHBOURS");
            if (!animal[3].Passed)
                return T("GROW_SPECIALIZE");
        }

        return T("GROW_FINISH_PLAN");
    }

    public string Explain(int live)
    {
        var location = live > 0 ? T("GROW_LIVE").FormatSafe(live, Size) : T("GROW_DRAFT");
        return string.Join("\n", location, T("GROW_ANIMAL"), Summary(false), Next(false),
            T("GROW_PLANT"), Summary(true), Next(true));
    }

    private static string T(string key)
    {
        return Localization.Translate(key);
    }
}
