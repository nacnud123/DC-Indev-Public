using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Interaction;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    internal static void AddTrapdoor(List<ChunkVertex> verts, float x, float y, float z, int meta,
        FaceLight light)
    {
        var tex = BlockRegistry.GetSideTexture(BlockType.Trapdoor);

        var (lx0, ly0, lz0, lx1, ly1, lz1) = BlockTrapdoor.GetLocalBounds(meta);
        var origin = new Vector3(x, y, z);
        var localMin = new Vector3(lx0, ly0, lz0);
        var size = new Vector3(lx1 - lx0, ly1 - ly0, lz1 - lz0);
        int thin = size.X < size.Y && size.X < size.Z ? 0 : size.Y < size.Z ? 1 : 2;

        foreach (var (face, faceAxis, _) in FaceAxes)
        {
            Func<Vector3, Vector2> map;
            if (faceAxis == thin)
            {
                map = p =>
                {
                    var l = p - origin;
                    return thin == 1
                        ? new Vector2(l.X * 16f, l.Z * 16f)
                        : new Vector2((thin == 0 ? l.Z : l.X) * 16f, (1f - l.Y) * 16f);
                };
            }
            else
            {
                int along = 3 - thin - faceAxis;
                map = p =>
                {
                    var l = p - origin;
                    float a = Component(l, along);
                    float depth = Component(l, thin) - Component(localMin, thin);
                    return new Vector2((along == 1 ? 1f - a : a) * 16f, depth * 16f);
                };
            }

            AddMappedFace(verts, origin + localMin, origin + localMin + size, face, tex, map, light);
        }
    }
}