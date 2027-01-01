using System.Collections.Generic;
using Godot;

/// <summary>
///   Creates a visual skeleton based on a metaball layout
/// </summary>
public partial class MetaballHierarchyLines : MultiMeshInstance3D
{
    public void UpdateLines(IReadOnlyCollection<MacroscopicMetaball> layout)
    {
        var mesh = Multimesh;

        int instances = layout.Count - 1;
        mesh.InstanceCount = instances;

        if (instances < 1)
        {
            return;
        }

        int i = 0;

        foreach (var metaball in layout)
        {
            if (metaball.Parent == null)
                continue;

            var axis = metaball.Parent.Position - metaball.Position;

            // A limb directly below its parent has no unique up vector. Pick a stable perpendicular.
            var up = System.MathF.Abs(axis.Normalized().Y) > 0.999f ? Vector3.Right : Vector3.Up;
            var basis = axis.IsZeroApprox() ? Basis.Identity :
                Basis.LookingAt(axis, up).ScaledLocal(new Vector3(1, 1, axis.Length()));

            mesh.SetInstanceTransform(i,
                new Transform3D(basis, (metaball.Position + metaball.Parent.Position) * 0.5f));

            ++i;
        }
    }
}
