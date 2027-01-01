using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
///   A snapshot of the tissues actually placed on a creature. Unused types confer no abilities.
/// </summary>
public sealed class AnimalBody
{
    private readonly Dictionary<string, int> counts = new();

    public AnimalBody(IReadOnlyList<MacroscopicMetaball> layout)
    {
        foreach (var ball in layout)
        {
            Extent = Math.Max(Extent, ball.Position.Length() + ball.Radius);
            Volume += ball.GetVolume(1);
            foreach (var organelle in ball.ModifiableCellType.Organelles)
            {
                var id = organelle.Definition.InternalName;
                if (id.StartsWith("tissue", StringComparison.Ordinal) ||
                    id is "axon" or "myofibril" or "chemoreceptor" or "flagellum" or "cilia")
                {
                    counts[id] = Count(id) + 1;
                }
            }
        }
    }

    public float Extent { get; }
    public float Volume { get; }
    public IEnumerable<string> Parts => counts.Keys;
    public int Required => 3 + Math.Min(5, (int)MathF.Sqrt(Volume / 5));
    public float Reach => 1.7f + Math.Min(2, Extent * 0.23f) + Math.Min(3, Count("tissueArm") * 0.8f +
        Count("tissueTentacle") * 1.1f + Count("tissueJaw") * 0.44f);
    public float Sight => 11 + Math.Min(24, 8 * Count("tissueEye") + 3 * Count("chemoreceptor"));
    public float SwimTurn => 4 + Math.Min(5, Count("tissueFin") + Count("cilia") * 0.2f);
    public float LandTurn => 4 + Math.Min(5, Count("tissueLongTail") * 1.5f);
    public float Lift => Math.Min(1.1f, Count("tissueLeg") * 0.4f);

    /// <summary>
    ///   The optional quick start uses the same editable cell types, placement and species as a normal game.
    /// </summary>
    public static GameProperties CreateTrial(bool showManyLimbs = false)
    {
        var game = GameProperties.StartNewMacroscopicGame(new WorldGenerationSettings
        {
            Difficulty = SimulationParameters.Instance.GetDifficultyPreset("very_easy"),
            Origin = WorldGenerationSettings.LifeOrigin.Pond,
            LAWK = true,
            DayNightCycleEnabled = false,
        });

        game.GameWorld.UnlockProgress.UnlockAll = true;
        var species = (MacroscopicSpecies)game.GameWorld.PlayerSpecies;
        var core = species.ModifiableCellTypes[0];
        species.ModifiableBodyLayout.Clear();
        species.ModifiableCellTypes.Clear();
        core.Colour = new Color(0.1f, 0.62f, 0.64f);
        core.CellTypeName = Localization.Translate("ANIMAL_CORE");
        species.ModifiableCellTypes.Add(core);
        var face = WithPart("tissueHead", new Color(0.16f, 0.72f, 0.68f));
        AddPart(face, "tissueEye");
        if (showManyLimbs)
        {
            // This album example has no special species rules. All the pieces remain editable.
            core.Colour = new Color("31768d");
            face.Colour = new Color("5bbeb8");
            AddPart(face, "axon");
            var hand = WithPart("tissueArm", new Color("e89564"));
            var leg = WithPart("tissueLeg", new Color("6abb9e"));
            var tail = WithPart("tissueLongTail", new Color("478984"));
            var shoulders = Place(core, 1.84f, null, Vector3.Zero);
            var waist = Place(core, 1.54f, shoulders, Vector3.Down);
            var hips = Place(core, 1.39f, waist, Vector3.Down);
            Place(tail, 0.87f, hips, Vector3.Back);
            Place(face, 1.48f, shoulders, new Vector3(0, 1, -0.24f));
            for (int side = -1; side <= 1; side += 2)
            {
                Place(face, 1.27f, shoulders, new Vector3(side, 0.52f, -0.18f));
                Place(hand, 1.08f, shoulders, new Vector3(side, -0.28f, 0));
                Place(hand, 0.96f, waist, Vector3.Right * side);
                Place(hand, 0.82f, hips, new Vector3(side, 0.14f, 0));
                Place(leg, 1.13f, hips, new Vector3(side * 0.62f, -1, 0));
            }

            species.ReproductionLocation = ReproductionLocation.Land;
        }
        else
        {
            var fin = WithPart("tissueFin", new Color(0.97f, 0.54f, 0.25f));
            var tail = WithPart("tissueTail", new Color(0.15f, 0.52f, 0.65f));
            var body = Place(core, 1.85f, null, Vector3.Zero);
            Place(face, 1.24f, body, Vector3.Forward);
            Place(fin, 0.62f, body, Vector3.Right);
            Place(fin, 0.62f, body, Vector3.Left);
            Place(tail, 0.95f, body, Vector3.Back);
        }

        species.OnEdited();
        species.KeepPlayerInAwareStage();
        return game;

        CellType WithPart(string key, Color colour)
        {
            var type = (CellType)core.Clone();
            type.CellTypeName = SimulationParameters.Instance.GetOrganelleType(key).Name;
            type.Colour = colour;
            AddPart(type, key);
            species.ModifiableCellTypes.Add(type);
            return type;
        }

        MacroscopicMetaball Place(CellType type, float size, MacroscopicMetaball? parent, Vector3 direction)
        {
            var ball = new MacroscopicMetaball(type) { ModifiableParent = parent, Size = size };
            if (parent != null)
                ball.Position = parent.Position + direction * (ball.Radius + parent.Radius);

            species.ModifiableBodyLayout.Add(ball);
            return ball;
        }
    }

    public int Count(string key) => counts.GetValueOrDefault(key);

    public float Speed(bool swimming, float muscle)
    {
        float thrust = swimming ?
            Count("tissueTail") * 1.8f + Count("tissueFin") * 0.85f + Count("flagellum") * 0.15f +
            Count("tissueLongTail") * 0.9f :
            Count("tissueLeg") * 1.45f + Count("tissueTentacle") * 0.38f;
        float drag = Math.Min(2, MathF.Sqrt(Volume) * 0.12f);
        return Math.Clamp((swimming ? 4.3f : 3.2f) + Math.Min(4.5f, thrust) +
            Math.Min(2.5f, MathF.Sqrt(muscle)) - drag, 2.5f, 11);
    }

    public string Describe()
    {
        return string.Join("  ", counts.Select(pair =>
        {
            int quantity = pair.Key == "tissueEye" ? pair.Value * 2 : pair.Value;
            return SimulationParameters.Instance.GetOrganelleType(pair.Key).Name + " ×" + quantity;
        }));
    }

    internal static void AddPart(CellType type, string key)
    {
        var first = new List<Hex>();
        var second = new List<Hex>();
        var definition = SimulationParameters.Instance.GetOrganelleType(key);
        for (int r = 0; r > -1000; --r)
        {
            var organelle = new OrganelleTemplate(definition, new Hex(0, r), 0);
            if (!type.ModifiableOrganelles.CanPlaceAndIsTouching(organelle, false, first, second, false))
                continue;

            type.ModifiableOrganelles.AddFast(organelle, first, second);
            type.RepositionToOrigin();
            return;
        }

        throw new InvalidOperationException("No connected location for " + key);
    }
}
