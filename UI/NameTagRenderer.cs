using ImGuiNET;
using DCI.GameEntity;

namespace DCI.UI;

public static class NameTagRenderer
{
    private const float MAX_DISTANCE = 64;
    private const float HEAD_HEIGHT = 2.1f;

    private const float ID_MAX_DISTANCE = 32f;
    private const float ID_ABOVE_HEAD = 0.3f;

    public static void Render(IEnumerable<RemotePlayerEntity> players, Camera camera, Vector2 screenSize)
    {
        var viewProj = camera.GetViewMatrix() * camera.GetProjectionMatrix();
        var drawList = ImGui.GetBackgroundDrawList();

        foreach (var p in players)
        {
            float distance = (p.Position - camera.Position).Length();
            if (distance > MAX_DISTANCE)
                continue;

            var at = p.Position + new Vector3(0f, HEAD_HEIGHT, 0f);
            DrawTag(drawList, viewProj, screenSize, at, p.Name, Math.Clamp(1f - distance / MAX_DISTANCE, .25f, 1f));
        }
    }

    public static void RenderEntityIds(IEnumerable<Entity> entities, Camera camera, Vector2 screenSize)
    {
        var viewProj = camera.GetViewMatrix() * camera.GetProjectionMatrix();
        var drawList = ImGui.GetBackgroundDrawList();

        foreach (var e in entities)
        {
            if (!e.IsAlive)
                continue;

            float distance = (e.Position - camera.Position).Length();
            if (distance > ID_MAX_DISTANCE)
                continue;

            // Players already have a name tag there, so their id goes above it
            float above = e is RemotePlayerEntity ? HEAD_HEIGHT + ID_ABOVE_HEAD : e.Height + ID_ABOVE_HEAD;
            var at = e.Position + new Vector3(0f, above, 0f);
            DrawTag(drawList, viewProj, screenSize, at, $"#{e.Id}", Math.Clamp(1f - distance / ID_MAX_DISTANCE, .25f, 1f));
        }
    }

    private static void DrawTag(ImDrawListPtr drawList, Matrix4x4 viewProj, Vector2 screenSize, Vector3 at, string text,
        float alpha)
    {
        var clip = Vector4.Transform(new Vector4(at, 1f), viewProj);

        if (clip.W <= .01f)
            return;

        var ndc = new Vector2(clip.X / clip.W, clip.Y / clip.W);
        var screen = new Vector2((ndc.X * .5f + .5f) * screenSize.X,
            (1f - (ndc.Y * .5f + .5f)) * screenSize.Y);

        var textSize = ImGui.CalcTextSize(text);
        var topleft = new Vector2(screen.X - textSize.X * .5f, screen.Y - textSize.Y * .5f);

        drawList.AddRectFilled(topleft - new Vector2(3f, 2f),
            topleft + textSize + new Vector2(3f, 2f),
            ImGui.GetColorU32(new Vector4(0f, 0f, 0f, .35f * alpha)), 2f);
        drawList.AddText(topleft, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, alpha)), text);
    }
}
