using Godot;

/// <content>
///   Compare the live multicellular body with the design and explain both branches.
/// </content>
public partial class ClassroomGuide
{
    private const string PlantLock = "classroomPlant";

#pragma warning disable CA2213
    private readonly HBoxContainer routes = new();
    private readonly HBoxContainer options = new();
    private Button animalPath = null!;
    private Button plantPath = null!;
    private Button launch = null!;
    private PlantHabitat? plantWorld;
#pragma warning restore CA2213

    private ClassroomGrowth? growthPlan;
    private bool plantPathSelected;

    internal static bool PlantActive => PauseManager.Instance.HasLock(PlantLock);

    internal static ClassroomGuide? CurrentGuide { get; private set; }

    internal PlantHabitat? ActivePlant => plantWorld;

    internal bool Reading => cover.Visible;

    public void ShowGrowth()
    {
        if (plantWorld != null)
            return;

        Open();
        growthPlan = stage?.HUD.Growth ?? (GetParent() as MulticellularEditor)?.ReadGrowthPlan();
        if (growthPlan == null)
        {
            Page("GROW_TITLE", "GUIDE_WAIT");
            return;
        }

        if (growthPlan.PlantReady && !growthPlan.AnimalReady)
            plantPathSelected = true;
        else if (growthPlan.AnimalReady && !growthPlan.PlantReady)
            plantPathSelected = false;

        SelectRoute(plantPathSelected);
    }

    public void OpenPlant(ClassroomGrowth? plan)
    {
        if (plantWorld != null || (plan == null && !PlantHabitat.HasSave))
            return;

        if (plan != null && (stage?.HasAlivePlayer != true || stage.MovingToEditor ||
            stage.HUD.Growth != plan || !plan.PlantReady || stage.HUD.LiveCells < ClassroomGrowth.Size))
        {
            return;
        }

        var habitat = new PlantHabitat();
        try
        {
            habitat.Start(plan, stage?.GameWorld.PlayerSpecies.Generation ?? 1);
        }
        catch (System.IO.InvalidDataException)
        {
            habitat.Free();
            SaveStatusOverlay.Instance.ShowMessage(Tr("SLOT_BROKEN"));
            return;
        }

        EnterPlant(habitat);
    }

    internal void EnterPlant(PlantHabitat habitat)
    {
        StopPlant();
        PauseManager.Instance.AddPause(PlantLock);
        Close();
        toolbar?.Hide();
        plantWorld = habitat;
        plantWorld.Leave += LeavePlant;
        AddChild(plantWorld);
    }

    internal void StopPlant()
    {
        if (plantWorld == null)
            return;

        plantWorld.Leave -= LeavePlant;
        plantWorld.Save();
        plantWorld.QueueFree();
        plantWorld = null;
        if (PauseManager.Instance.HasLock(PlantLock))
            PauseManager.Instance.Resume(PlantLock);
    }

    private void LeavePlant()
    {
        StopPlant();
        if (GetParent() is LifeClassroom home && home.IsInsideTree())
            home.ShowHome();
    }

    private void MakeGrowthButtons()
    {
        body.AddChild(routes);
        routes.Hide();
        animalPath = MakeButton("GROW_ANIMAL", () => SelectRoute(false));
        plantPath = MakeButton("GROW_PLANT", () => SelectRoute(true));
        animalPath.ToggleMode = true;
        plantPath.ToggleMode = true;
        routes.AddChild(animalPath);
        routes.AddChild(plantPath);
        launch = MakeButton("GROW_CHOOSE", FollowRoute);
        actions.AddChild(launch);
        launch.Hide();
    }

    private void UpdateGrowthHint()
    {
        if (toolbar == null || cover.Visible)
            return;

        bool editing = GetParent() is MulticellularEditor;
        bool growing = editing || stage?.HUD.Growth != null;
        toolbar.Visible = plantWorld == null && (GetParent() is not MulticellularEditor multi || multi.ShowingBodyPlan);
        string key = growing ? (ClassroomPad.UsingPad && !editing ? "GROW_TOOLS_PAD" : "GROW_TOOLS") :
            (ClassroomPad.UsingPad ? "PAD_OPEN" : "GUIDE_OPEN");
        if (toolbar.Text != key)
            toolbar.Text = key;
    }

    private void SelectRoute(bool plant)
    {
        if (growthPlan == null)
            return;

        plantPathSelected = plant;
        Page("GROW_TITLE", "GROW_DRAFT");
        routes.Show();
        animalPath.SetPressedNoSignal(!plant);
        plantPath.SetPressedNoSignal(plant);
        questions.Hide();
        options.Hide();
        int live = stage?.HUD.LiveCells ?? 0;
        bool designReady = plant ? growthPlan.PlantReady : growthPlan.AnimalReady;
        bool canEnter = designReady && live >= ClassroomGrowth.Size;
        string next = growthPlan.Next(plant);
        if (stage != null)
        {
            if (canEnter)
                next = Tr(plant ? "GROW_PLANT_START" : "GROW_ANIMAL_START");
            else if (designReady)
                next = Tr("GROW_SWIM");
            else if (!stage.HUD.CanEditBody)
                next = Tr("GROW_FIRST") + next;
        }

        var location = stage == null ? Tr("GROW_DRAFT") : Tr("GROW_LIVE").FormatSafe(live, ClassroomGrowth.Size);
        details.Text = location + "\n" + Tr(plant ? "GROW_PLANT_GOAL" : "GROW_ANIMAL_GOAL");
        description.AddThemeFontSizeOverride("font_size", 17);
        description.Text = growthPlan.Summary(plant) + "\n\n" + Tr("GROW_NEXT") + next;
        source.Text = Tr("GROW_MODEL");
        launch.Text = canEnter ? (plant ? "GROW_TO_PLANT" : "GROW_TO_ANIMAL") :
            (stage == null ? "GROW_RETURN_EDIT" : stage.HUD.CanEditBody ?
                (stage.PlayerUsesSexualReproduction() ? "GROW_GAMETE" : "GROW_BODY") : "GROW_RETURN");
        launch.Show();
        (plant ? plantPath : animalPath).GrabFocus();
    }

    private void FollowRoute()
    {
        if (growthPlan == null)
            return;

        if (stage?.HasAlivePlayer != true || stage.MovingToEditor)
        {
            Close();
            return;
        }

        if (stage.HUD.LiveCells >= ClassroomGrowth.Size)
        {
            if (plantPathSelected && growthPlan.PlantReady)
            {
                OpenPlant(growthPlan);
                return;
            }

            if (!plantPathSelected && growthPlan.AnimalReady)
            {
                Close();
                stage.HUD.ConfirmAnimalRoute();
                return;
            }
        }

        bool edit = stage.HUD.CanEditBody;
        Close();
        if (edit)
            stage.HUD.EditorButtonPressed();
    }
}
