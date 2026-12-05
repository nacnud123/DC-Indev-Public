using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    /// <summary>Wire: cross icon when isolated or 4 way, line icon for a straight run, else a hub plus arms; climbMask runs it up walls</summary>
    internal static void AddFlatWire(List<ChunkVertex> verts, float x, float y, float z, int connected, int climbMask,
        int power, FaceLight light)
    {
        var (sl, blR, blG, blB) = light;
        const float THICKNESS = 1f / 64f;
        float yTop = y + THICKNESS;
        float wireShade = power / 15f;

        bool n = (connected & 1) != 0, s = (connected & 2) != 0, e = (connected & 4) != 0, w = (connected & 8) != 0;
        int count = (n ? 1 : 0) + (s ? 1 : 0) + (e ? 1 : 0) + (w ? 1 : 0);

        var crossTex = UvHelper.FromTileCoords(0, 8);
        var lineTex = UvHelper.FromTileCoords(1, 8);

        if (count != 0 && count != 4)
        {
            bool straightNS = n && s && !e && !w;
            bool straightEW = e && w && !n && !s;

            if (straightNS || straightEW)
            {
                AddWireQuad(verts, x, yTop, z, 0f, 0f, 1f, 1f, lineTex, straightNS, sl, blR, blG, blB, wireShade);
            }
            else
            {
                const float LO = 0.375f, HI = 0.625f;
                AddWireQuad(verts, x, yTop, z, LO, LO, HI, HI, crossTex, false, sl, blR, blG, blB, wireShade);
                // N/S arms run along Z (swap=true); E/W arms run along X (swap=false)
                if (n)
                {
                    AddWireQuad(verts, x, yTop, z, LO, 0f, HI, LO, lineTex, true, sl, blR, blG, blB, wireShade);
                }

                if (s)
                {
                    AddWireQuad(verts, x, yTop, z, LO, HI, HI, 1f, lineTex, true, sl, blR, blG, blB, wireShade);
                }

                if (e)
                {
                    AddWireQuad(verts, x, yTop, z, HI, LO, 1f, HI, lineTex, false, sl, blR, blG, blB, wireShade);
                }

                if (w)
                {
                    AddWireQuad(verts, x, yTop, z, 0f, LO, LO, HI, lineTex, false, sl, blR, blG, blB, wireShade);
                }
            }
        }
        else
        {
            AddWireQuad(verts, x, yTop, z, 0f, 0f, 1f, 1f, crossTex, false, sl, blR, blG, blB, wireShade);
        }

        for (int i = 0; i < 4; i++)
        {
            if ((climbMask & (1 << i)) != 0)
            {
                AddWireClimbSide(verts, x, y, z, i, lineTex, sl, blR, blG, blB, wireShade);
            }
        }
    }


    private const float CLIMB_OFFSET = 1f / 64f;

    private static void AddWireClimbSide(List<ChunkVertex> verts, float x, float y, float z, int dirBit,
        TextureCoords tex, float sl, float blR, float blG, float blB, float shade)
    {
        float u0 = tex.TopLeft.X, v0 = tex.TopLeft.Y, u1 = tex.BottomRight.X, v1 = tex.BottomRight.Y;
        float yTop = y + 1f;

        switch (dirBit)
        {
            case 0:
                float nz = z + CLIMB_OFFSET;
                EmitClimbFace(verts, new Vector3(x, y, nz), new Vector3(x + 1, y, nz),
                    new Vector3(x + 1, yTop, nz), new Vector3(x, yTop, nz), new Vector3(0, 0, -1), sl, blR, blG, blB,
                    shade, u0,
                    v0, u1, v1);
                break;
            case 1:
                float sz = z + 1f - CLIMB_OFFSET;
                EmitClimbFace(verts, new Vector3(x + 1, y, sz), new Vector3(x, y, sz),
                    new Vector3(x, yTop, sz), new Vector3(x + 1, yTop, sz), new Vector3(0, 0, 1), sl, blR, blG, blB,
                    shade, u0, v0,
                    u1, v1);
                break;
            case 2:
                float ex = x + 1f - CLIMB_OFFSET;
                EmitClimbFace(verts, new Vector3(ex, y, z), new Vector3(ex, y, z + 1),
                    new Vector3(ex, yTop, z + 1), new Vector3(ex, yTop, z), new Vector3(1, 0, 0), sl, blR, blG, blB,
                    shade, u0, v0,
                    u1, v1);
                break;
            default:
                float wx = x + CLIMB_OFFSET;
                EmitClimbFace(verts, new Vector3(wx, y, z + 1), new Vector3(wx, y, z),
                    new Vector3(wx, yTop, z), new Vector3(wx, yTop, z + 1), new Vector3(-1, 0, 0), sl, blR, blG, blB,
                    shade, u0,
                    v0, u1, v1);
                break;
        }
    }

    /// <summary>u0 and u1 run along the height, v0 and v1 along the width</summary>
    private static void EmitClimbFace(List<ChunkVertex> verts, Vector3 bottom0, Vector3 bottom1, Vector3 top1,
        Vector3 top0,
        Vector3 normal, float sl, float blR, float blG, float blB, float shade, float u0, float v0, float u1, float v1)
    {
        AddVertexRgb(verts, bottom0.X, bottom0.Y, bottom0.Z, sl, blR, blG, blB, shade, normal.X, normal.Y, normal.Z, u0,
            v0);
        AddVertexRgb(verts, bottom1.X, bottom1.Y, bottom1.Z, sl, blR, blG, blB, shade, normal.X, normal.Y, normal.Z, u0,
            v1);
        AddVertexRgb(verts, top1.X, top1.Y, top1.Z, sl, blR, blG, blB, shade, normal.X, normal.Y, normal.Z, u1, v1);
        AddVertexRgb(verts, bottom0.X, bottom0.Y, bottom0.Z, sl, blR, blG, blB, shade, normal.X, normal.Y, normal.Z, u0,
            v0);
        AddVertexRgb(verts, top1.X, top1.Y, top1.Z, sl, blR, blG, blB, shade, normal.X, normal.Y, normal.Z, u1, v1);
        AddVertexRgb(verts, top0.X, top0.Y, top0.Z, sl, blR, blG, blB, shade, normal.X, normal.Y, normal.Z, u1, v0);
    }

    private static void AddWireQuad(List<ChunkVertex> verts, float x, float yTop, float z, float lx0, float lz0,
        float lx1, float lz1, TextureCoords tex, bool swap, float sl, float blR, float blG, float blB, float shade)
    {
        var (uA, vA) = WireUv(tex, lx0, lz0, swap);
        var (uB, vB) = WireUv(tex, lx1, lz1, swap);
        var (uC, vC) = WireUv(tex, lx1, lz0, swap);
        var (uD, vD) = WireUv(tex, lx0, lz1, swap);

        float wx0 = x + lx0, wz0 = z + lz0, wx1 = x + lx1, wz1 = z + lz1;

        AddVertexRgb(verts, wx0, yTop, wz0, sl, blR, blG, blB, shade, 0f, 1f, 0f, uA, vA);
        AddVertexRgb(verts, wx1, yTop, wz1, sl, blR, blG, blB, shade, 0f, 1f, 0f, uB, vB);
        AddVertexRgb(verts, wx1, yTop, wz0, sl, blR, blG, blB, shade, 0f, 1f, 0f, uC, vC);
        AddVertexRgb(verts, wx0, yTop, wz0, sl, blR, blG, blB, shade, 0f, 1f, 0f, uA, vA);
        AddVertexRgb(verts, wx0, yTop, wz1, sl, blR, blG, blB, shade, 0f, 1f, 0f, uD, vD);
        AddVertexRgb(verts, wx1, yTop, wz1, sl, blR, blG, blB, shade, 0f, 1f, 0f, uB, vB);
    }

    private static (float u, float v) WireUv(TextureCoords tex, float lx, float lz, bool swap)
    {
        float fx = swap ? lz : lx;
        float fz = swap ? lx : lz;
        return (tex.TopLeft.X + fx * (tex.BottomRight.X - tex.TopLeft.X),
            tex.TopLeft.Y + fz * (tex.BottomRight.Y - tex.TopLeft.Y));
    }
}