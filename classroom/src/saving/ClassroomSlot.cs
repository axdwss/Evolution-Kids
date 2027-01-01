using System;
using System.IO;
using System.Linq;
using Godot;

/// <summary>
///   Manual slots are separate from quick saves, autosaves and the animal album.
///   Only publish a replacement after the new file has closed successfully.
/// </summary>
internal sealed class ClassroomSlot
{
    public const int Count = 6;
    public const string Animal = "SLOT_ANIMAL";
    public const string Draft = "SLOT_DRAFT";
    public const string Plant = "SLOT_PLANT";

    private const string Folder = "slots/";
    private static readonly string[] Kinds =
    [
        "SLOT_CELL", "SLOT_COLONY", "SLOT_CELL_EDIT", "SLOT_COLONY_EDIT", Animal, Draft, Plant,
    ];

    public ClassroomSlot(int index)
    {
        Index = index;
        foreach (var kind in Kinds)
        {
            string path = AbsolutePath(kind);
            if (!File.Exists(path))
                continue;

            var date = File.GetLastWriteTimeUtc(path);
            if (Kind != null && date <= Date)
                continue;

            Kind = kind;
            Date = date;
        }
    }

    public static bool Any => Enumerable.Range(1, Count).Any(i => new ClassroomSlot(i).Kind != null);

    public int Index { get; }
    public string? Kind { get; }
    public DateTime Date { get; }
    public string Name => RelativePath(Kind!);
    public string Location => AbsolutePath(Kind!);

    public static string? CurrentKind(Node scene)
    {
        if (ClassroomGuide.PlantActive)
            return Plant;

        return scene switch
        {
            MicrobeStage stage => stage.GameWorld.PlayerSpecies is MulticellularSpecies ? "SLOT_COLONY" : "SLOT_CELL",
            MicrobeEditor => "SLOT_CELL_EDIT",
            MulticellularEditor => "SLOT_COLONY_EDIT",
            MacroscopicStage => Animal,
            MacroscopicEditor => Draft,
            _ => null,
        };
    }

    public static bool WriteNative(string name, Action<string> write)
    {
        if (!LaunchOptions.Classroom || !name.StartsWith(Folder, StringComparison.Ordinal))
            return false;

        for (int i = 1; i <= Count; ++i)
        {
            var slot = new ClassroomSlot(i);
            foreach (var kind in Kinds)
            {
                if (slot.RelativePath(kind) != name)
                    continue;

                slot.Publish(kind, write);
                return true;
            }
        }

        return false;
    }

    public string RelativePath(string kind)
    {
        var extension = kind switch
        {
            Animal or Draft => ".animal",
            Plant => ".cfg",
            _ => Constants.SAVE_EXTENSION_WITH_DOT,
        };
        return $"{Folder}{Index}-{kind}{extension}";
    }

    public void Publish(string kind, Action<string> write)
    {
        string path = AbsolutePath(kind);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        write(temporary);
        if (!File.Exists(temporary) || new FileInfo(temporary).Length == 0)
            throw new IOException("Empty classroom save");

        File.Move(temporary, path, true);
        if (Kind != null && Kind != kind)
            File.Delete(Location);
    }

    private string AbsolutePath(string kind)
    {
        return ProjectSettings.GlobalizePath(SaveFileInfo.SaveNameToPath(RelativePath(kind)));
    }
}
