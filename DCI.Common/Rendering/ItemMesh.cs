using DCI.Items;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Rendering;

/// <summary>The mesh for a stack outside the inventory: a block shape, or an extruded icon sprite.</summary>
public static class ItemMesh
{
    public const int VERTEX_STRIDE = 8;

    private const float THICK_DEPTH = 2f / 16f;

    public static bool IsCube(ItemStack stack)
    {
        if (!stack.IsBlock)
            return false;

        if (BlockRegistry.Get(stack.Block).UsesItemAtlas)
            return false;

        if (stack.Block == BlockType.Fence)
            return true;

        var block = BlockRegistry.Get(stack.Block);
        return HeldBlockShape.IsBoxShaped(block) || block.RenderType == RenderingType.Stair;
    }

    public static float[] Build(ItemStack stack)
    {
        if (IsCube(stack))
            return BuildCube(stack);

        bool useItemAtlas = !stack.IsBlock || BlockRegistry.Get(stack.Block).UsesItemAtlas;
        var atlas = RenderBackend.Current.GetAtlasAlpha(itemAtlas: useItemAtlas);
        if (atlas == null)
            return Array.Empty<float>();

        var uv = stack.IsBlock
            ? BlockRegistry.Get(stack.Block).GetIconTexture(stack.Metadata)
            : ItemRegistry.GetItemCoords(stack.Item);

        return BuildThickSprite(uv, atlas.Value);
    }

    private static float[] BuildCube(ItemStack stack)
    {
        var block = BlockRegistry.Get(stack.Block);
        var verts = new List<float>();

        if (block.RenderType == RenderingType.Stair)
        {
            AddBox(verts, block, new Vector3(0, 0, 0), new Vector3(1, 0.5f, 1));
            AddBox(verts, block, new Vector3(0, 0.5f, 0), new Vector3(1, 1f, 0.5f));
        }
        else if (block.Type == BlockType.Fence)
        {
            AddFenceBoxes(verts);
        }
        else if (block.Type == BlockType.Cactus)
        {
            foreach (var (faces, fMin, fMax) in HeldBlockShape.CactusFaces)
                AddBox(verts, fMin, fMax, block.TopTextureCoords, block.BottomTextureCoords, block.FrontTextureCoords,
                    block.BackTextureCoords, block.RightTextureCoords, block.LeftTextureCoords, faces);
        }
        else
        {
            var f = HeldBlockShape.FaceTextures(block, stack.Metadata);
            AddBox(verts, block.BoundsMin, block.BoundsMax, f.Top, f.Bottom, f.Front, f.Back, f.Right, f.Left);
        }

        return verts.ToArray();
    }

    /// <summary>Extrudes an inventory icon into a thin box, one small cube per opaque pixel.</summary>
    public static float[] BuildThickSprite(TextureCoords tileTex, (byte[,] Alpha, int TilePixels) atlas)
    {
        var (alpha, tp) = atlas;
        var verts = new List<float>();
        float ps = 1f / tp;
        float hd = THICK_DEPTH * 0.5f;
        float tps = (tileTex.BottomRight.X - tileTex.TopLeft.X) / tp;

        float uBase = tileTex.TopLeft.X;
        float vBase = tileTex.TopLeft.Y;

        for (int py = 0; py < tp; py++)
        {
            for (int px = 0; px < tp; px++)
            {
                int atlasCol = (int)(uBase / (1f / UvHelper.TILE_COUNT) * tp) + px;
                int atlasRow = (int)(vBase / (1f / UvHelper.TILE_COUNT) * tp) + py;

                if (alpha[atlasCol, atlasRow] < 10)
                    continue;

                float x0 = px * ps, x1 = (px + 1) * ps;
                float y0 = py * ps, y1 = (py + 1) * ps;
                float z0 = -hd, z1 = hd;

                float u = uBase + (px + 0.5f) * tps;
                float v = vBase + (py + 0.5f) * tps;

                bool hasLeft = px > 0 && alpha[atlasCol - 1, atlasRow] >= 10;
                bool hasRight = px < tp - 1 && alpha[atlasCol + 1, atlasRow] >= 10;
                bool hasTop = py < tp - 1 && alpha[atlasCol, atlasRow + 1] >= 10;
                bool hasBottom = py > 0 && alpha[atlasCol, atlasRow - 1] >= 10;

                AddPixelQuad(verts, new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1), u, v, 0, 0, 1);
                AddPixelQuad(verts, new(x1, y0, z0), new(x0, y0, z0), new(x0, y1, z0), new(x1, y1, z0), u, v, 0, 0, -1);

                if (!hasLeft)
                {
                    AddPixelQuad(verts, new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1), new(x0, y1, z0), u, v, -1, 0, 0);
                }
                if (!hasRight)
                {
                    AddPixelQuad(verts, new(x1, y0, z1), new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), u, v, 1, 0, 0);
                }
                // Corner order keeps the bottom face facing outward
                if (!hasBottom)
                {
                    AddPixelQuad(verts, new(x0, y0, z1), new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), u, v, 0, -1, 0);
                }
                if (!hasTop)
                {
                    AddPixelQuad(verts, new(x0, y1, z0), new(x0, y1, z1), new(x1, y1, z1), new(x1, y1, z0), u, v, 0, 1, 0);
                }
            }
        }

        return verts.ToArray();
    }

    /// <summary>Every corner samples the pixel's centre so filtering can't bleed in neighbouring pixels</summary>
    private static void AddPixelQuad(List<float> verts, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
                                      float u, float v, float nx, float ny, float nz)
    {
        V(verts, v0.X, v0.Y, v0.Z, u, v, nx, ny, nz);
        V(verts, v1.X, v1.Y, v1.Z, u, v, nx, ny, nz);
        V(verts, v2.X, v2.Y, v2.Z, u, v, nx, ny, nz);
        V(verts, v0.X, v0.Y, v0.Z, u, v, nx, ny, nz);
        V(verts, v2.X, v2.Y, v2.Z, u, v, nx, ny, nz);
        V(verts, v3.X, v3.Y, v3.Z, u, v, nx, ny, nz);
    }

    private static void AddFenceBoxes(List<float> verts)
    {
        var postTex = UvHelper.FromPartialTile(4, 2, 0, 0, 4, 4);
        var railTex = UvHelper.FromPartialTile(4, 2, 0, 4, 6, 2);

        const float PX0 = 6f / 16f, PX1 = 10f / 16f, RAIL_H = 2f / 16f;

        AddBox(verts, new Vector3(PX0, 0f, PX0), new Vector3(PX1, 1f, PX1),
            postTex, postTex, postTex, postTex, postTex, postTex);

        AddBox(verts, new Vector3(PX1, 6f / 16f, PX0), new Vector3(1f, 6f / 16f + RAIL_H, PX1),
            railTex, railTex, railTex, railTex, railTex, railTex);
        AddBox(verts, new Vector3(PX1, 12f / 16f, PX0), new Vector3(1f, 12f / 16f + RAIL_H, PX1),
            railTex, railTex, railTex, railTex, railTex, railTex);

        AddBox(verts, new Vector3(PX0, 6f / 16f, PX1), new Vector3(PX1, 6f / 16f + RAIL_H, 1f),
            railTex, railTex, railTex, railTex, railTex, railTex);
        AddBox(verts, new Vector3(PX0, 12f / 16f, PX1), new Vector3(PX1, 12f / 16f + RAIL_H, 1f),
            railTex, railTex, railTex, railTex, railTex, railTex);
    }

    private static void AddBox(List<float> verts, Block block, Vector3 min, Vector3 max) =>
        AddBox(verts, min, max, block.TopTextureCoords, block.BottomTextureCoords, block.FrontTextureCoords,
            block.BackTextureCoords, block.RightTextureCoords, block.LeftTextureCoords);

    /// <summary>A box with a texture given per face, for shapes like the lever whose boxes use different art</summary>
    private static void AddBox(List<float> verts, Vector3 min, Vector3 max, TextureCoords top,
        TextureCoords bot, TextureCoords front, TextureCoords back, TextureCoords right, TextureCoords left,
        int faces = HeldBlockShape.ALL)
    {
        float t_u0 = top.TopLeft.X, t_v0 = top.TopLeft.Y, t_u1 = top.BottomRight.X, t_v1 = top.BottomRight.Y;
        float b_u0 = bot.TopLeft.X, b_v0 = bot.TopLeft.Y, b_u1 = bot.BottomRight.X, b_v1 = bot.BottomRight.Y;
        float fr_u0 = front.TopLeft.X, fr_v0 = front.TopLeft.Y, fr_u1 = front.BottomRight.X, fr_v1 = front.BottomRight.Y;
        float bk_u0 = back.TopLeft.X, bk_v0 = back.TopLeft.Y, bk_u1 = back.BottomRight.X, bk_v1 = back.BottomRight.Y;
        float r_u0 = right.TopLeft.X, r_v0 = right.TopLeft.Y, r_u1 = right.BottomRight.X, r_v1 = right.BottomRight.Y;
        float l_u0 = left.TopLeft.X, l_v0 = left.TopLeft.Y, l_u1 = left.BottomRight.X, l_v1 = left.BottomRight.Y;

        float x0 = min.X, x1 = max.X;
        float y0 = min.Y, y1 = max.Y;
        float z0 = min.Z, z1 = max.Z;

        if ((faces & HeldBlockShape.FRONT) != 0)
        {
            V(verts, x0, y0, z1, fr_u0, fr_v0, 0, 0, 1); V(verts, x1, y1, z1, fr_u1, fr_v1, 0, 0, 1); V(verts, x0, y1, z1, fr_u0, fr_v1, 0, 0, 1);
            V(verts, x0, y0, z1, fr_u0, fr_v0, 0, 0, 1); V(verts, x1, y0, z1, fr_u1, fr_v0, 0, 0, 1); V(verts, x1, y1, z1, fr_u1, fr_v1, 0, 0, 1);
        }
        if ((faces & HeldBlockShape.BACK) != 0)
        {
            V(verts, x0, y0, z0, bk_u1, bk_v0, 0, 0, -1); V(verts, x0, y1, z0, bk_u1, bk_v1, 0, 0, -1); V(verts, x1, y1, z0, bk_u0, bk_v1, 0, 0, -1);
            V(verts, x0, y0, z0, bk_u1, bk_v0, 0, 0, -1); V(verts, x1, y1, z0, bk_u0, bk_v1, 0, 0, -1); V(verts, x1, y0, z0, bk_u0, bk_v0, 0, 0, -1);
        }
        if ((faces & HeldBlockShape.TOP) != 0)
        {
            V(verts, x0, y1, z0, t_u0, t_v0, 0, 1, 0); V(verts, x1, y1, z1, t_u1, t_v1, 0, 1, 0); V(verts, x1, y1, z0, t_u1, t_v0, 0, 1, 0);
            V(verts, x0, y1, z0, t_u0, t_v0, 0, 1, 0); V(verts, x0, y1, z1, t_u0, t_v1, 0, 1, 0); V(verts, x1, y1, z1, t_u1, t_v1, 0, 1, 0);
        }
        if ((faces & HeldBlockShape.BOTTOM) != 0)
        {
            V(verts, x0, y0, z0, b_u0, b_v1, 0, -1, 0); V(verts, x1, y0, z0, b_u1, b_v1, 0, -1, 0); V(verts, x1, y0, z1, b_u1, b_v0, 0, -1, 0);
            V(verts, x0, y0, z0, b_u0, b_v1, 0, -1, 0); V(verts, x1, y0, z1, b_u1, b_v0, 0, -1, 0); V(verts, x0, y0, z1, b_u0, b_v0, 0, -1, 0);
        }
        if ((faces & HeldBlockShape.RIGHT) != 0)
        {
            V(verts, x1, y0, z0, r_u1, r_v0, 1, 0, 0); V(verts, x1, y1, z0, r_u1, r_v1, 1, 0, 0); V(verts, x1, y1, z1, r_u0, r_v1, 1, 0, 0);
            V(verts, x1, y0, z0, r_u1, r_v0, 1, 0, 0); V(verts, x1, y1, z1, r_u0, r_v1, 1, 0, 0); V(verts, x1, y0, z1, r_u0, r_v0, 1, 0, 0);
        }
        if ((faces & HeldBlockShape.LEFT) != 0)
        {
            V(verts, x0, y0, z1, l_u1, l_v0, -1, 0, 0); V(verts, x0, y1, z1, l_u1, l_v1, -1, 0, 0); V(verts, x0, y1, z0, l_u0, l_v1, -1, 0, 0);
            V(verts, x0, y0, z1, l_u1, l_v0, -1, 0, 0); V(verts, x0, y1, z0, l_u0, l_v1, -1, 0, 0); V(verts, x0, y0, z0, l_u0, l_v0, -1, 0, 0);
        }
    }

    private static void V(List<float> v, float px, float py, float pz, float u, float vv,
                          float nx, float ny, float nz)
    {
        v.Add(px); v.Add(py); v.Add(pz);
        v.Add(u); v.Add(vv);
        v.Add(nx); v.Add(ny); v.Add(nz);
    }
}
