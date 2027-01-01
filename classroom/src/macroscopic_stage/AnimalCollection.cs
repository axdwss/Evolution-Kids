using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Saving.Serializers;
using SharedBase.Archive;

/// <summary>
///   Local, independent body plans. A copy starts a fresh world and never overwrites an earlier branch.
///   Cell definitions use the game's archive format, including organelle upgrades and colours.
/// </summary>
public static class AnimalCollection
{
    private const string Folder = "user://classroom_animals";
    private const string Signature = "thrive-classroom-animal-v1";
    private const string SlotSignature = "thrive-classroom-slot-v1";

    public static IEnumerable<string> Entries()
    {
        var folder = ProjectSettings.GlobalizePath(Folder);
        if (!Directory.Exists(folder))
            return Array.Empty<string>();

        return Directory.EnumerateFiles(folder, "*.animal").OrderDescending(StringComparer.Ordinal);
    }

    public static bool Remember(MacroscopicSpecies species, string? destination = null,
        MacroscopicCreature? player = null, IEnumerable<MacroscopicMetaball>? draft = null,
        CreatureSkinType? skin = null)
    {
        try
        {
            using var stream = new MemoryStream();
            var manager = new ThriveArchiveManager();
            using var output = new SArchiveMemoryWriter(stream, manager, false);
            ISArchiveWriter writer = output;
            manager.OnStartNewWrite(writer);
            writer.WriteArchiveHeader(ISArchiveWriter.ArchiveHeaderVersion,
                player == null ? Signature : SlotSignature, Constants.VersionFull);
            writer.Write(species.Genus);
            writer.Write(species.Epithet);
            writer.Write(species.Generation);
            writer.Write(species.Scale);
            writer.Write((int)(skin ?? species.SkinType));
            writer.Write(species.ReproductionLocation == ReproductionLocation.Land);
            writer.Write(species.MacroscopicType == MacroscopicSpeciesType.Awakened);

            var ordered = (draft ?? species.ModifiableBodyLayout.AsModifiable())
                .OrderBy(b => b.CalculateTreeDepth()).ToList();
            writer.Write(ordered.Count);
            var indices = new Dictionary<Metaball, int>(ReferenceEqualityComparer.Instance);
            foreach (var ball in ordered)
            {
                writer.WriteObject(ball.ModifiableCellType);
                writer.Write(ball.Position);
                writer.Write(ball.Size);
                writer.Write(ball.ModifiableParent == null ? -1 : indices[ball.ModifiableParent]);
                indices.Add(ball, indices.Count);
            }

            if (player != null)
            {
                writer.Write(player.Position);
                writer.Write(player.Rotation);
                writer.Write(player.NitrogenCollected);
                writer.Write(player.PhosphorusCollected);
                writer.Write(player.ProcessCompoundStorage.GetCompoundAmount(Compound.ATP));
                writer.Write(player.ProcessCompoundStorage.GetCompoundAmount(Compound.Glucose));
            }

            writer.WriteArchiveFooter();
            manager.OnFinishWrite(writer);
            if (destination != null)
            {
                File.WriteAllBytes(destination, stream.ToArray());
                return true;
            }

            var folder = ProjectSettings.GlobalizePath(Folder);
            Directory.CreateDirectory(folder);
            string filename = $"{DateTime.Now:yyyyMMdd-HHmmss-fffffff}-{species.Generation}.animal";
            var path = Path.Combine(folder, filename);
            File.WriteAllBytes(path + ".tmp", stream.ToArray());
            File.Move(path + ".tmp", path);
            return true;
        }
        catch (Exception e)
        {
            GD.PrintErr("Could not store classroom animal: ", e.Message);
            return false;
        }
    }

    public static GameProperties Restore(string path)
    {
        return Restore(path, out _);
    }

    internal static GameProperties Restore(string path, out AnimalProgress? progress)
    {
        progress = null;
        var data = File.ReadAllBytes(path);
        using var stream = new MemoryStream(data, 0, data.Length, false, true);
        var manager = new ThriveArchiveManager();
        using var input = new SArchiveMemoryReader(stream, manager, true);
        ISArchiveReader reader = input;
        manager.OnStartNewRead(reader);
        reader.ReadArchiveHeader(out var version, out var program, out _);
        if (program is not (Signature or SlotSignature) || version != ISArchiveWriter.ArchiveHeaderVersion)
            throw new InvalidDataException("Unsupported animal file");

        var game = AnimalBody.CreateTrial();
        var species = (MacroscopicSpecies)game.GameWorld.PlayerSpecies;
        species.Genus = reader.ReadString() ?? species.Genus;
        species.Epithet = reader.ReadString() ?? species.Epithet;
        species.Generation = reader.ReadInt32();
        species.Scale = reader.ReadFloat();
        species.SkinType = (CreatureSkinType)reader.ReadInt32();
        species.ReproductionLocation = reader.ReadBool() ? ReproductionLocation.Land : ReproductionLocation.Water;
        bool awakened = reader.ReadBool();
        int count = reader.ReadInt32();
        if (count is < 1 or > 10000)
            throw new InvalidDataException("Invalid body size");

        var layout = species.ModifiableBodyLayout.AsModifiable();
        layout.Clear();
        species.ModifiableCellTypes.Clear();
        for (int i = 0; i < count; ++i)
        {
            var cell = reader.ReadObject<CellType>();
            if (!species.ModifiableCellTypes.Any(c => ReferenceEquals(c, cell)))
                species.ModifiableCellTypes.Add(cell);

            var position = reader.ReadVector3();
            float size = reader.ReadFloat();
            int parent = reader.ReadInt32();
            if (!position.IsFinite() || !float.IsFinite(size) || size <= 0 ||
                (i == 0 ? parent != -1 : parent < 0 || parent >= i))
            {
                throw new InvalidDataException("Invalid tissue attachment");
            }

            layout.Add(new MacroscopicMetaball(cell)
            {
                ModifiableParent = parent < 0 ? null : layout[parent],
                Position = position,
                Size = size,
            });
        }

        if (program == SlotSignature)
        {
            progress = new AnimalProgress(reader.ReadVector3(), reader.ReadVector3(), reader.ReadFloat(),
                reader.ReadFloat(), reader.ReadFloat(), reader.ReadFloat());
        }

        reader.ReadArchiveFooter();
        manager.OnFinishRead(reader);
        species.OnEdited();
        if (awakened)
        {
            species.MovePlayerToAwakenedStatus();
            game.TechWeb.UnlockTechnology(SimulationParameters.Instance.GetTechnology("simpleStoneTools"));
            game.TechWeb.UnlockTechnology(SimulationParameters.Instance.GetTechnology("societyCenter"));
        }
        else
        {
            species.KeepPlayerInAwareStage();
        }

        return game;
    }

    internal sealed record AnimalProgress(Vector3 Position, Vector3 Rotation, float Nitrogen, float Phosphorus,
        float Atp, float Glucose);
}
