using System.Runtime.Intrinsics.X86;
using System.Runtime.Loader;
using DCI.Rendering;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Interaction;
using DCI.Terrain.Blocks.Voltite;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain;

/// <summary>Normalised light shared by every vertex of a face: sky, then the block light's colour</summary>
internal readonly record struct FaceLight(float Sky, float R, float G, float B)
{
    public static FaceLight Of(int sky, int r, int g, int b) =>
        new(sky / (float)Chunk.MAX_LIGHT, r / (float)Chunk.MAX_LIGHT, g / (float)Chunk.MAX_LIGHT,
            b / (float)Chunk.MAX_LIGHT);
}

/// <summary>Vertex emitters for a chunk mesh; callers decide which faces are visible</summary>
internal static partial class ChunkMeshBuilder
{
    public static bool UseFancyGrass = true;

    /// <summary>topY overrides the face's top (slabs, liquids); blockLightR/G/B is the coloured light at the face's voxel</summary>
    internal static void AddFace(List<ChunkVertex> verts, float x, float y, float z, Chunk.Face face, BlockType block,
        FaceLight light, float topY = -1f, float tintR = 1.0f,
        float tintG = 1.0f, float tintB = 1.0f)
    {
        var texCoords = face switch
        {
            Chunk.Face.Top => BlockRegistry.GetTopTexture(block),
            Chunk.Face.Bottom => BlockRegistry.GetBottomTexture(block),
            Chunk.Face.Front => BlockRegistry.GetFrontTexture(block),
            Chunk.Face.Back => BlockRegistry.GetBackTexture(block),
            Chunk.Face.Left => BlockRegistry.GetLeftTexture(block),
            Chunk.Face.Right => BlockRegistry.GetRightTexture(block),
            _ => BlockRegistry.GetSideTexture(block)
        };

        AddFace(verts, x, y, z, face, texCoords, light, topY,
            tintR: tintR, tintG: tintG, tintB: tintB);
    }

    internal static void AddFace(List<ChunkVertex> verts, float x, float y, float z, Chunk.Face face,
        TextureCoords texCoords,
        FaceLight light, float topY = -1f, float tintR = 1.0f,
        float tintG = 1.0f, float tintB = 1.0f, int uvQuarterTurns = 0)
    {
        float top = topY < 0 ? y + 1 : topY;

        // A lowered top crops the side texture rather than squashing it
        bool side = face is not (Chunk.Face.Top or Chunk.Face.Bottom);
        float vScale = topY >= 0 && side ? top - y : 1f;

        AddBoxFace(verts, new Vector3(x, y, z), new Vector3(x + 1, top, z + 1), face,
            new FaceUv(texCoords, vScale: vScale, quarterTurns: uvQuarterTurns),
            light, tintR, tintG, tintB);
    }

    internal static void AddFaceBox(List<ChunkVertex> verts, float x0, float y0, float z0, float x1, float y1, float z1,
        Chunk.Face face, TextureCoords texCoords, FaceLight light,
        float uScale = 1f, float vScale = 1f, int uvQuarterTurns = 0) =>
        AddBoxFace(verts, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), face,
            new FaceUv(texCoords, uScale, vScale, uvQuarterTurns),
            light);

    /// <summary>How a texture lies on one box face: cropped by UScale and VScale, turned in quarter steps, then mirrored</summary>
    internal readonly record struct FaceUv(
        float U0,
        float V0,
        float U1,
        float V1,
        float UScale = 1f,
        float VScale = 1f,
        int QuarterTurns = 0,
        bool FlipU = false,
        bool FlipV = false)
    {
        public FaceUv(TextureCoords tex, float uScale = 1f, float vScale = 1f, int quarterTurns = 0)
            : this(tex.TopLeft.X, tex.TopLeft.Y, tex.BottomRight.X, tex.BottomRight.Y, uScale, vScale, quarterTurns)
        {
        }
    }

    /// <summary>Per face in Chunk.Face order: normal, shade, and 6 vertices as box corners (0 min, 1 max) with their tile corner</summary>
    private static readonly (Vector3 Normal, float Shade, (int X, int Y, int Z, int U, int V)[] Corners)[] FaceLayout =
    [
        (Vector3.UnitZ, 0.8f,
            [(0, 0, 1, 0, 0), (1, 1, 1, 1, 1), (0, 1, 1, 0, 1), (0, 0, 1, 0, 0), (1, 0, 1, 1, 0), (1, 1, 1, 1, 1)]),
        (-Vector3.UnitZ, 0.8f,
            [(0, 0, 0, 1, 0), (0, 1, 0, 1, 1), (1, 1, 0, 0, 1), (0, 0, 0, 1, 0), (1, 1, 0, 0, 1), (1, 0, 0, 0, 0)]),
        (Vector3.UnitY, 1.0f,
            [(0, 1, 0, 0, 0), (1, 1, 1, 1, 1), (1, 1, 0, 1, 0), (0, 1, 0, 0, 0), (0, 1, 1, 0, 1), (1, 1, 1, 1, 1)]),
        (-Vector3.UnitY, 0.5f,
            [(0, 0, 0, 0, 1), (1, 0, 0, 1, 1), (1, 0, 1, 1, 0), (0, 0, 0, 0, 1), (1, 0, 1, 1, 0), (0, 0, 1, 0, 0)]),
        (Vector3.UnitX, 0.7f,
            [(1, 0, 0, 1, 0), (1, 1, 0, 1, 1), (1, 1, 1, 0, 1), (1, 0, 0, 1, 0), (1, 1, 1, 0, 1), (1, 0, 1, 0, 0)]),
        (-Vector3.UnitX, 0.7f,
            [(0, 0, 1, 1, 0), (0, 1, 1, 1, 1), (0, 1, 0, 0, 1), (0, 0, 1, 1, 0), (0, 1, 0, 0, 1), (0, 0, 0, 0, 0)]),
    ];

    private static void AddBoxFace(List<ChunkVertex> verts, Vector3 min, Vector3 max, Chunk.Face face, in FaceUv uv,
        FaceLight light, float tintR = 1f, float tintG = 1f, float tintB = 1f)
    {
        var (normal, shade, corners) = FaceLayout[(int)face];
        float u1 = uv.U0 + (uv.U1 - uv.U0) * uv.UScale;
        float v1 = uv.V0 + (uv.V1 - uv.V0) * uv.VScale;

        foreach (var (cx, cy, cz, cornerU, cornerV) in corners)
        {
            int cu = cornerU, cv = cornerV;
            for (int i = 0; i < (uv.QuarterTurns & 3); i++)
            {
                (cu, cv) = (1 - cv, cu);
            }

            if (uv.FlipU) cu = 1 - cu;
            if (uv.FlipV) cv = 1 - cv;

            AddVertexRgb(verts, cx == 0 ? min.X : max.X, cy == 0 ? min.Y : max.Y, cz == 0 ? min.Z : max.Z,
                light.Sky, light.R, light.G, light.B, shade, normal.X, normal.Y, normal.Z,
                cu == 0 ? uv.U0 : u1, cv == 0 ? uv.V0 : v1, tintR: tintR, tintG: tintG, tintB: tintB);
        }
    }

    internal static readonly (Chunk.Face Face, int Axis, float Sign)[] FaceAxes =
    [
        (Chunk.Face.Front, 2, 1f), (Chunk.Face.Back, 2, -1f), (Chunk.Face.Top, 1, 1f),
        (Chunk.Face.Bottom, 1, -1f), (Chunk.Face.Right, 0, 1f), (Chunk.Face.Left, 0, -1f),
    ];

    internal static float Component(Vector3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

    internal static void AddMappedFace(List<ChunkVertex> verts, Vector3 min, Vector3 max, Chunk.Face face,
        TextureCoords tile, Func<Vector3, Vector2> pixel, FaceLight light)
    {
        var (normal, shade, corners) = FaceLayout[(int)face];
        float du = tile.BottomRight.X - tile.TopLeft.X, dv = tile.BottomRight.Y - tile.TopLeft.Y;

        foreach (var (cx, cy, cz, _, _) in corners)
        {
            var p = new Vector3(cx == 0 ? min.X : max.X, cy == 0 ? min.Y : max.Y, cz == 0 ? min.Z : max.Z);
            var px = pixel(p);
            AddVertexRgb(verts, p.X, p.Y, p.Z, light.Sky, light.R, light.G, light.B, shade, normal.X, normal.Y,
                normal.Z, tile.TopLeft.X + du * px.X / 16f, tile.TopLeft.Y + dv * (1f - px.Y / 16f));
        }
    }

    private static void AddBox(List<ChunkVertex> verts, Vector3 min, Vector3 max, FaceLight light, in FaceUv front,
        in FaceUv back, in FaceUv top, in FaceUv bottom, in FaceUv right, in FaceUv left)
    {
        AddBoxFace(verts, min, max, Chunk.Face.Front, front, light);
        AddBoxFace(verts, min, max, Chunk.Face.Back, back, light);
        AddBoxFace(verts, min, max, Chunk.Face.Top, top, light);
        AddBoxFace(verts, min, max, Chunk.Face.Bottom, bottom, light);
        AddBoxFace(verts, min, max, Chunk.Face.Right, right, light);
        AddBoxFace(verts, min, max, Chunk.Face.Left, left, light);
    }

    private static void AddVertexRgb(List<ChunkVertex> verts, float px, float py, float pz, float skyLightNorm,
        float blockLightR, float blockLightG, float blockLightB, float faceShade, float nx, float ny, float nz,
        float u, float v, float fluidAnim = 0f, float tintR = 1f, float tintG = 1f, float tintB = 1f)
    {
        verts.Add(new ChunkVertex()
        {
            X = px, Y = py, Z = pz,
            U = ChunkVertex.Uv(u), V = ChunkVertex.Uv(v),
            NormalX = ChunkVertex.SNorm8(nx), NormalY = ChunkVertex.SNorm8(ny), NormalZ = ChunkVertex.SNorm8(nz),
            Sky = ChunkVertex.UNorm8(skyLightNorm), Shade = ChunkVertex.UNorm8(faceShade),
            FluidAnim = ChunkVertex.UNorm8(fluidAnim),
            LightR = ChunkVertex.UNorm8(blockLightR), LightG = ChunkVertex.UNorm8(blockLightG),
            LightB = ChunkVertex.UNorm8(blockLightB),
            TintR = ChunkVertex.UNorm8(tintR), TintG = ChunkVertex.UNorm8(tintG), TintB = ChunkVertex.UNorm8(tintB),
        });
    }

    internal static void AddCroppedBox(List<ChunkVertex> verts, float x0, float y0, float z0, float x1, float y1,
        float z1,
        BlockType block, FaceLight light) =>
        AddCroppedBox(verts, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1),
            light,
            BlockRegistry.GetFrontTexture(block), BlockRegistry.GetBackTexture(block),
            BlockRegistry.GetTopTexture(block),
            BlockRegistry.GetBottomTexture(block), BlockRegistry.GetRightTexture(block),
            BlockRegistry.GetLeftTexture(block));

    internal static void AddCroppedBox(List<ChunkVertex> verts, float x0, float y0, float z0, float x1, float y1,
        float z1,
        TextureCoords tex, FaceLight light) =>
        AddCroppedBox(verts, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1),
            light, tex, tex, tex, tex, tex, tex);

    private static void AddCroppedBox(List<ChunkVertex> verts, Vector3 min, Vector3 max, FaceLight light,
        TextureCoords front,
        TextureCoords back, TextureCoords top, TextureCoords bottom, TextureCoords right, TextureCoords left)
    {
        var size = max - min;
        AddBox(verts, min, max, light,
            Transposed(new FaceUv(front, size.X, size.Y)), Transposed(new FaceUv(back, size.X, size.Y)),
            new FaceUv(top, size.X, size.Z), new FaceUv(bottom, size.X, size.Z),
            Transposed(new FaceUv(right, size.Z, size.Y)), Transposed(new FaceUv(left, size.Z, size.Y)));
    }

    /// <summary>These boxes have always laid their sides with U and V swapped relative to full blocks</summary>
    private static FaceUv Transposed(in FaceUv uv) => uv with { QuarterTurns = uv.QuarterTurns + 1, FlipU = !uv.FlipU };

    private static void AddTileBox(List<ChunkVertex> verts, Vector3 min, Vector3 max, FaceLight light, in FaceUv all) =>
        AddTileBox(verts, min, max, light, all, all, all, all, all, all);

    private static void AddTileBox(List<ChunkVertex> verts, Vector3 min, Vector3 max, FaceLight light, in FaceUv front,
        in FaceUv back, in FaceUv top, in FaceUv bottom, in FaceUv right, in FaceUv left) =>
        AddBox(verts, min, max, light, Upright(front, Chunk.Face.Front), Upright(back, Chunk.Face.Back),
            Upright(top, Chunk.Face.Top), Upright(bottom, Chunk.Face.Bottom), Upright(right, Chunk.Face.Right),
            Upright(left, Chunk.Face.Left));
}