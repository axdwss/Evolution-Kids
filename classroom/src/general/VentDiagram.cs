using System;
using Godot;

/// <summary>
///   A cross-section showing the path of water through a hydrothermal vent.
/// </summary>
public partial class VentDiagram : Control
{
    public override void _Draw()
    {
        base._Draw();
        var cool = new Color(0.33f, 0.86f, 1);
        var hot = new Color(1, 0.62f, 0.3f);
        var stone = new Color(0.13f, 0.22f, 0.29f);
        var summit = new Vector2(368, 170);
        var font = GetThemeFont("font", "Label");

        // Light falls away towards the edge of the circular section.
        DrawCircle(new Vector2(284, 260), 254, new Color(0.03f, 0.14f, 0.21f));
        for (var i = 0; i < 8; ++i)
            DrawCircle(summit, 103 - i * 12, new Color(hot, 0.045f));

        // Fractured seabed and the mineral chimney.
        Vector2[] surface =
        [
            new(32, 272), new(90, 263), new(158, 286), new(206, 275), new(245, 295), new(292, 270),
            new(313, 232), new(331, 230), new(345, 172), new(388, 166), new(394, 196), new(413, 218),
            new(425, 259), new(460, 280), new(500, 262), new(536, 272),
        ];
        DrawColoredPolygon([.. surface, new(488, 387), new(397, 459), new(189, 457), new(96, 398)], stone);
        DrawPolyline(surface, new Color(0.42f, 0.63f, 0.66f), 3, true);
        Vector2[] heatedRock =
        [
            new(198, 457), new(247, 433), new(292, 445), new(335, 423), new(401, 461), new(360, 483), new(265, 498),
        ];
        DrawColoredPolygon(heatedRock, new Color(0.68f, 0.25f, 0.18f));
        DrawPolyline([new(203, 456), new(247, 433), new(292, 445), new(335, 423), new(399, 459)], hot, 5, true);

        DrawFlow([new(151, 192), new(151, 278), new(200, 324), new(193, 365)], cool);
        DrawFlow([new(195, 376), new(241, 400), new(302, 389), new(328, 362)], hot);
        DrawFlow([new(337, 353), new(356, 312), new(347, 273), new(368, 224), new(368, 129)], hot);

        // Suspended minerals in the rising plume.
        for (var i = 0; i < 27; ++i)
        {
            var spread = 10 + i * 1.42f;
            var centre = summit + new Vector2(MathF.Sin(i * 5) * spread, -8 - i * 3.9f);
            DrawCircle(centre, 2 + i % 3, new Color(hot, 0.9f - i * 0.025f));
        }

        DrawString(font, new Vector2(79, 167), Tr("LESSON_COOL"), fontSize: 21, modulate: cool);
        DrawString(font, new Vector2(210, 356), Tr("LESSON_HEAT"), fontSize: 21, modulate: hot);
        DrawString(font, new Vector2(169, 99), Tr("LESSON_PLUME"), fontSize: 21, modulate: hot);
        DrawArc(new Vector2(284, 260), 254, 0, MathF.Tau, 144, new Color(cool, 0.4f), 2, true);
    }

    private void DrawFlow(Vector2[] points, Color color)
    {
        DrawPolyline(points, new Color(color, 0.16f), 17, true);
        DrawPolyline(points, color, 5, true);
        var tip = points[^1];
        var direction = (tip - points[^2]).Normalized();
        var tail = tip - direction * 15;
        var wing = direction.Orthogonal() * 10;
        DrawColoredPolygon([tip, tail + wing, tail - wing], color);
    }
}
