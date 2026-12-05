using DCI.Rendering;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    internal static void AddDoorBox(List<ChunkVertex> verts, float x0, float y0, float z0, float x1, float y1, float z1,
        TextureCoords faceTex, TextureCoords edgeTexLeft, TextureCoords edgeTexRight, TextureCoords topTex,
        TextureCoords bottomTex, bool thinX, FaceLight light,
        bool mirrorFace = false)
    {
        // Both sides of the door show the same art, so each side's mirroring is controlled separately (mirrorFace is the negative side's)
        bool backFlip = mirrorFace && !thinX;
        bool leftFlip = mirrorFace && thinX;

        // The top and bottom crops are wide by thin, so their axes follow thinX like the edges
        var top = thinX
            ? new FaceUv(topTex, quarterTurns: 1) with { FlipU = true }
            : new FaceUv(topTex) with { FlipV = true };
        var bottom = thinX
            ? new FaceUv(bottomTex, quarterTurns: 1) with { FlipU = true }
            : new FaceUv(bottomTex) with { FlipV = true };

        AddBox(verts, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1),
            light,
            front: new FaceUv(thinX ? edgeTexRight : faceTex) with { FlipU = !backFlip },
            back: new FaceUv(thinX ? edgeTexLeft : faceTex) with { FlipU = backFlip },
            top: top,
            bottom: bottom,
            right: new FaceUv(thinX ? faceTex : edgeTexRight) with { FlipU = !leftFlip },
            left: new FaceUv(thinX ? faceTex : edgeTexLeft) with { FlipU = leftFlip });
    }
}