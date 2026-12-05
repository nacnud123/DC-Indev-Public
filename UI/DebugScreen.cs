using System.Numerics;
using ImGuiNET;
using DCI.Core;
using DCI.GameEntity;
using DCI.Terrain;

namespace DCI.UI;

/// <summary>F3 debug overlay: position, facing, biome, light, and the block under the crosshair.</summary>
public class DebugScreen
{
    public void Render(World world, Player player, long seed, int fps, int tps,
        (float stormBlend, int checkedCols, int drawnCols, int precipMisses, int roofedMisses) weatherDebug,
        bool showWeatherButtons)
    {
        var pos = player.Position;
        int bx = (int)MathF.Floor(pos.X), by = (int)MathF.Floor(pos.Y), bz = (int)MathF.Floor(pos.Z);
        int chunkX = bx >> 4, chunkZ = bz >> 4;
        int localX = bx & 15, localZ = bz & 15;

        var chunk = world.GetChunk(chunkX, chunkZ);
        string biomeName = "?";
        if (chunk != null)
            biomeName = ((BiomeType)chunk.Biomes[localX + localZ * Chunk.WIDTH]).ToString();

        int skyLight = world.GetSkyLight(bx, by, bz);
        int blockLight = world.GetBlockLight(bx, by, bz);
        int blR = world.GetBlockLightR(bx, by, bz), blG = world.GetBlockLightG(bx, by, bz), blB = world.GetBlockLightB(bx, by, bz);

        var camera = player.Camera;
        string facing = FacingName(camera.Yaw);

        var hit = world.Raycast(camera.Position, camera.Front);
        string looking = hit.Type == RaycastHitType.Block
            ? $"{hit.BlockPos.X}, {hit.BlockPos.Y}, {hit.BlockPos.Z} ({world.GetBlock(hit.BlockPos)})"
            : "none";
        string lookingLight = hit.Type == RaycastHitType.Block
            ? $"R{world.GetBlockLightR(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z)} G{world.GetBlockLightG(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z)} B{world.GetBlockLightB(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z)}"
            : "n/a";

        var lines = new[]
        {
            "DuncanCraft Indev",
            $"FPS: {fps}  TPS: {tps}",
            $"XYZ: {pos.X:F3} / {pos.Y:F3} / {pos.Z:F3}",
            $"Block: {bx}, {by}, {bz}",
            $"Chunk: {chunkX}, {chunkZ} (local {localX}, {localZ})",
            $"Facing: {facing} (yaw {camera.Yaw:F1}, pitch {camera.Pitch:F1})",
            $"Biome: {biomeName}",
            $"Light: {Math.Max(skyLight, blockLight)} (sky {skyLight}, block {blockLight} = R{blR} G{blG} B{blB})",
            $"Looking at: {looking}",
            $"Looking-at light: {lookingLight}",
            $"Seed: {seed}",
            $"Weather: {WeatherSystem.State} (blend {weatherDebug.stormBlend:F2})",
            $"Rain/snow: {weatherDebug.drawnCols}/{weatherDebug.checkedCols} cols drawn (dry/clear {weatherDebug.precipMisses}, roofed {weatherDebug.roofedMisses})",
        };

        var drawList = ImGui.GetBackgroundDrawList();
        float scale = UIHelper.UI_SCALE;
        float x = 4f * scale, y = 4f * scale, lineHeight = ImGui.GetTextLineHeight();

        foreach (var line in lines)
        {
            var textPos = new Vector2(x, y);
            drawList.AddText(textPos + new Vector2(1, 1), 0xCC000000, line);
            drawList.AddText(textPos, 0xFFFFFFFF, line);
            y += lineHeight;
        }

        if (showWeatherButtons)
        {
            RenderWeatherDebug(y + lineHeight);
        }
    }

    private static void RenderWeatherDebug(float y)
    {
        ImGui.SetNextWindowPos(new Vector2(4f * UIHelper.UI_SCALE, y), ImGuiCond.Always);
        ImGui.Begin("Weather Debug", ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysAutoResize);

        ImGui.Text($"Weather: {WeatherSystem.State}");
        if (ImGui.Button("Clear"))
        {
            WeatherSystem.DebugSetState(WeatherState.Clear);
        }
        ImGui.SameLine();
        if (ImGui.Button("Rain"))
        {
            WeatherSystem.DebugSetState(WeatherState.Rain);
        }
        ImGui.SameLine();
        if (ImGui.Button("Thunder"))
        {
            WeatherSystem.DebugSetState(WeatherState.Thunder);
        }

        ImGui.End();
    }

    private static string FacingName(float yaw)
    {
        float y = ((yaw % 360f) + 360f) % 360f;
        return y switch
        {
            >= 315 or < 45 => "East (+X)",
            >= 45 and < 135 => "South (+Z)",
            >= 135 and < 225 => "West (-X)",
            _ => "North (-Z)",
        };
    }
}
