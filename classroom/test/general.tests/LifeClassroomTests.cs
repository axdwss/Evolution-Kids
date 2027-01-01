using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

/// <summary>
///   Checks the classroom's two prediction paths and the initial conditions for a new explorer.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class LifeClassroomTests
{
    [TestCase]
    public void FieldBookCanOpenAFlagellumCardAndResume()
    {
        var classroom = new LifeClassroom();
        try
        {
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(classroom);
            var guide = classroom.GetChildren().OfType<ClassroomGuide>().Single();
            var wasPaused = PauseManager.Instance.Paused;
            AssertThat(guide.ToggleGuide()).IsTrue();
            AssertThat(PauseManager.Instance.Paused).IsTrue();
            var buttons = guide.FindChildren("*", "Button", owned: false).Cast<Button>();
            buttons.Single(b => b.Text == "GUIDE_ALBUM").EmitSignal(Button.SignalName.Pressed);
            var parts = guide.FindChildren("*", "GridContainer", owned: false).Single().GetChildren().OfType<Button>();
            var flagellum = SimulationParameters.Instance.GetOrganelleType("flagellum");
            parts.Single(b => b.Text.EndsWith(flagellum.NameWithoutSpecialCharacters, System.StringComparison.Ordinal))
                .EmitSignal(Button.SignalName.Pressed);
            var labels = guide.FindChildren("*", "Label", owned: false).Cast<Label>();
            AssertThat(labels.Any(l => l.Text == guide.Tr("CARD_FLAGELLUM"))).IsTrue();
            AssertThat(guide.CancelGuide()).IsTrue();
            AssertThat(PauseManager.Instance.Paused).IsEqual(wasPaused);
        }
        finally
        {
            classroom.Free();
        }
    }

    [TestCase]
    public void BothAnswersAllowExplorationAndBacktracking()
    {
        var classroom = new LifeClassroom();
        try
        {
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(classroom);
            var buttons = classroom.FindChildren("*", "Button", owned: false).Cast<Button>().ToArray();
            var text = GD.Load<Translation>("res://locale/classroom/zh_CN.po");

            void Press(string key)
            {
                var button = buttons.Single(b => b.Visible && b.Text == key);
                AssertThat(text.GetMessage(key).ToString()).IsNotEmpty();
                button.EmitSignal(Button.SignalName.Pressed);
            }

            Press("LESSON_BEGIN");
            Press("LESSON_BIRTH_NEXT");
            Press("LESSON_DIVE");

            foreach (var answer in new[] { "LESSON_SUN", "LESSON_CHEMICAL" })
            {
                Press(answer);
                Press("LESSON_LOOK");
                AssertThat(buttons.Any(b => b.Visible && b.Text == "LESSON_PLAY")).IsTrue();
                Press("LESSON_BACK");
                AssertThat(buttons.Any(b => b.Visible && b.Text == "LESSON_LOOK")).IsTrue();
                Press("LESSON_BACK");
            }

            AssertThat(classroom.GoBack()).IsTrue();
            AssertThat(classroom.GoBack()).IsTrue();
            AssertThat(classroom.GoBack()).IsTrue();
            AssertThat(classroom.GoBack()).IsFalse();
        }
        finally
        {
            classroom.Free();
        }
    }

    [TestCase]
    public void FirstDiveUsesTheGuidedVentWorld()
    {
        var game = LifeClassroom.CreateLessonGame();
        var settings = game.GameWorld.WorldSettings;
        AssertThat(game.TutorialState.Enabled).IsTrue();
        AssertThat(game.TutorialState.MicrobeStageWelcome.HasBeenShown).IsFalse();
        AssertThat(settings.Origin).IsEqual(WorldGenerationSettings.LifeOrigin.Vent);
        AssertThat(settings.DayNightCycleEnabled).IsFalse();
        AssertThat(settings.GlucoseLevel).IsEqual(WorldGenerationSettings.CompoundLevel.High);
        AssertThat(settings.AmmoniaLevel).IsEqual(WorldGenerationSettings.CompoundLevel.High);
        AssertThat(settings.PhosphatesLevel).IsEqual(WorldGenerationSettings.CompoundLevel.High);
        AssertThat(settings.HydrogenSulfideLevel).IsEqual(WorldGenerationSettings.CompoundLevel.Low);
    }
}
