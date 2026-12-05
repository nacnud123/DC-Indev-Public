using Silk.NET.OpenGL;
using DCI.BlockEntities;
using DCI.Terrain;

namespace DCI.Rendering;

/// <summary>Draws every sign board (post and board, or a wall board) with sign.png, apart from the chunk mesh.</summary>
public class SignBlockRenderer : IDisposable
{
    private Texture mTexture = null!;
    private uint mVao, mVbo;
    private bool mIsInitialized;
    private int mVertexCount;
    private readonly List<ChunkVertex> mScratch = new();

    /// <summary>Sign.png is 64x32 with the board planks top left and the post bottom left; v0 is the top of a face, so larger</summary>
    private const float TEX_W = 64f, TEX_H = 32f;
    private static readonly (float u0, float v0, float u1, float v1) PostUv = (0f / TEX_W, 16f / TEX_H, 8f / TEX_W, 2f / TEX_H);

    private static readonly (float u0, float v0, float u1, float v1) BoardUv = (3f / TEX_W, 32f / TEX_H, 25f / TEX_W, 22f / TEX_H);

    private static readonly (float u0, float v0, float u1, float v1) EndUv = (3f / TEX_W, 32f / TEX_H, 6f / TEX_W, 22f / TEX_H);

    public void Init()
    {
        mTexture = Texture.LoadFromFile("Resources/Items/sign.png");
    }

    public void Render(World world, Shader worldShader, Texture worldTexture)
    {
        mScratch.Clear();

        foreach (var sign in BlockEntityManager.AllSigns)
        {
            var pos = sign.Position;
            var blockType = world.GetBlock(pos.X, pos.Y, pos.Z);
            int meta = world.GetMetadata(pos.X, pos.Y, pos.Z);
            var light = FaceLight.Of(world.GetSkyLight(pos.X, pos.Y, pos.Z), world.GetBlockLightR(pos.X, pos.Y, pos.Z),
                world.GetBlockLightG(pos.X, pos.Y, pos.Z), world.GetBlockLightB(pos.X, pos.Y, pos.Z));

            if (blockType == BlockType.WallSign)
            {
                ChunkMeshBuilder.AddWallSign(mScratch, pos.X, pos.Y, pos.Z, meta, light,
                    BoardUv.u0, BoardUv.v0, BoardUv.u1, BoardUv.v1,
                    EndUv.u0, EndUv.v0, EndUv.u1, EndUv.v1);
            }
            else
            {
                ChunkMeshBuilder.AddSign(mScratch, pos.X, pos.Y, pos.Z, meta, light,
                    PostUv.u0, PostUv.v0, PostUv.u1, PostUv.v1,
                    BoardUv.u0, BoardUv.v0, BoardUv.u1, BoardUv.v1,
                    EndUv.u0, EndUv.v0, EndUv.u1, EndUv.v1);
            }
        }

        if (mScratch.Count == 0)
            return;

        RenderBackend.Current.UploadChunkMesh(ref mVao, ref mVbo, ref mIsInitialized, mScratch);
        mVertexCount = mScratch.Count;

        var gl = GlContext.Gl;
        gl.ActiveTexture(TextureUnit.Texture0);
        mTexture.Use(TextureUnit.Texture0);

        worldShader.SetInt("disableAtlasEffects", 1);
        RenderBackend.Current.DrawChunkMesh(mVao, mVertexCount);
        worldShader.SetInt("disableAtlasEffects", 0);

        gl.ActiveTexture(TextureUnit.Texture0);
        worldTexture.Use(TextureUnit.Texture0);
    }

    public void Dispose()
    {
        if (mIsInitialized)
        {
            RenderBackend.Current.DeleteChunkMesh(mVao, mVbo);
        }
        mTexture?.Dispose();
    }
}
