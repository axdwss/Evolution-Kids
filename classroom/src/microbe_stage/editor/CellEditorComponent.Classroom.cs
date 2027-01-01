public partial class CellEditorComponent
{
    internal bool ShowingClassroomParts => structureTab.IsVisibleInTree();

    internal bool CanLocatePart(OrganelleDefinition part)
    {
        return placeablePartSelectionElements.TryGetValue(part, out var tile) &&
            tile.Visible && !tile.Locked && !tile.Undiscovered;
    }

    internal void LocateClassroomPart(OrganelleDefinition part, bool remove)
    {
        SetSelectionMenuTab(nameof(SelectionMenuTab.Structure));
        if (selectedSelectionMenuTab != SelectionMenuTab.Structure)
            return;

        if (remove)
        {
            DeselectOrganelleToPlace();
            ClassroomGuide.CurrentGuide?.MarkPart(this, null, part, true);
            return;
        }

        if (!CanLocatePart(part))
            return;

        var group = partsSelectionContainer.GetNode<CollapsibleList>(part.EditorButtonGroup.ToString());
        if (group.Collapsed)
            group.Collapsed = false;

        OnOrganelleToPlaceSelected(part.InternalName);
        ClassroomGuide.CurrentGuide?.MarkPart(this, placeablePartSelectionElements[part], part, false);
    }
}
