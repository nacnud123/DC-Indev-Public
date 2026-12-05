using System.Diagnostics;
using DCI.Core;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Saving;
using DCI.Terrain.Blocks;
using DCI.Terrain.Infinite;


namespace DCI.Terrain;

public partial class World
{
    public void Render(Camera camera)
    {
        mFrustum.Update(camera.GetViewMatrix() * camera.GetProjectionMatrix());
        RenderChunks(camera, static chunk => chunk.Render());
    }

    public void RenderTransparent(Camera camera)
    {
        RenderChunks(camera, static chunk => chunk.RenderTransparent());
    }

    public void RenderLava(Camera camera)
    {
        RenderChunks(camera, static chunk => chunk.RenderLava());
    }

    private void RenderChunks(Camera camera, Action<Chunk> renderAction)
    {
        float renderDistSq = camera.RenderDistance * camera.RenderDistance;

        foreach (var chunk in mChunkStreamer.LoadedChunks)
        {
            float cx = chunk.ChunkX * Chunk.WIDTH + Chunk.WIDTH * 0.5f;
            float cz = chunk.ChunkZ * Chunk.DEPTH + Chunk.DEPTH * 0.5f;
            float dx = cx - camera.Position.X;
            float dz = cz - camera.Position.Z;

            if (dx * dx + dz * dz > renderDistSq)
                continue;

            Vector3 min = new(chunk.ChunkX * Chunk.WIDTH, 0, chunk.ChunkZ * Chunk.DEPTH);
            Vector3 max = new(min.X + Chunk.WIDTH, Chunk.HEIGHT, min.Z + Chunk.DEPTH);

            if (mFrustum.IsBoxVisible(min, max))
            {
                renderAction(chunk);
            }
        }
    }

    public void RenderAll()
    {
        foreach (var chunk in mChunkStreamer.LoadedChunks)
        {
            chunk.Render();
        }
    }

    public void RenderAllTransparent()
    {
        foreach (var chunk in mChunkStreamer.LoadedChunks)
        {
            chunk.RenderTransparent();
        }
    }

    public void RenderAllLava()
    {
        foreach (var chunk in mChunkStreamer.LoadedChunks)
        {
            chunk.RenderLava();
        }
    }
}
