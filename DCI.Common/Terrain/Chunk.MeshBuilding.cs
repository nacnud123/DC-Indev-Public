using System.Collections.Generic;
using DCI.Rendering;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Food;
using DCI.Terrain.Blocks.Interaction;
using DCI.Terrain.Blocks.Voltite;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain;

public partial class Chunk
{
    /// <summary>Full cube: emits only the faces whose neighbour is transparent</summary>
    private void BuildBlockFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        Vector3 grassTint = GrassTint[x + z * WIDTH];
        Vector3 foliageTint = FoliageTint[x + z * WIDTH];
        bool snowedSides = GetBlockAt(x, y + 1, z) == BlockType.SnowLayer;

        foreach (var (face, dx, dy, dz) in FaceDirections)
        {
            int nx = x + dx, ny = y + dy, nz = z + dz;

            if (IsTransparent(nx, ny, nz))
            {
                var light = LightAt(nx, ny, nz);

                if (block == BlockType.Grass && face == Face.Top)
                {
                    ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, block, light,
                        tintR: grassTint.X, tintG: grassTint.Y, tintB: grassTint.Z);
                }
                else if (block == BlockType.Leaves)
                {
                    // Leaf metadata is the tree's TreeShape, so each species can get its own leaf art
                    byte leafMeta = (byte)GetMetadata(x, y, z);
                    var leafTex = BlockRegistry.Get(BlockType.Leaves).GetSideTexture(leafMeta);
                    ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, leafTex, light,
                        tintR: foliageTint.X, tintG: foliageTint.Y, tintB: foliageTint.Z);
                }
                else if (block == BlockType.Wood)
                {
                    byte woodMeta = (byte)GetMetadata(x, y, z);
                    var woodTex = face is Face.Top or Face.Bottom
                        ? BlockRegistry.Get(BlockType.Wood).GetTopTexture(woodMeta)
                        : BlockRegistry.Get(BlockType.Wood).GetSideTexture(woodMeta);
                    ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, woodTex, light);
                }
                else if (block == BlockType.Wool)
                {
                    // Wool tint is applied before the snowed sides branch, which passes no tint
                    Vector3 woolTint = WoolColorTable.Get((byte)GetMetadata(x, y, z));
                    ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, block, light,
                        tintR: woolTint.X, tintG: woolTint.Y, tintB: woolTint.Z);
                }
                else if (block is BlockType.HugeBrownMushroom or BlockType.HugeRedMushroom)
                {
                    var tex = ((BlockHugeMushroom)BlockRegistry.Get(block)).FaceTexture((byte)GetMetadata(x, y, z), dx,
                        dy, dz);
                    ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, tex, light);
                }
                else if (snowedSides && face is Face.Front or Face.Back or Face.Left or Face.Right)
                {
                    var tex = BlockRegistry.GetSnowedSideTexture(block);
                    ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, tex, light);
                }
                else if (ChunkMeshBuilder.UseFancyGrass && face is not (Face.Top or Face.Bottom) &&
                         BlockRegistry.GetSideOverlayTexture(block) is { } overlay)
                {
                    ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, block, light);
                    ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, overlay, light, tintR: grassTint.X,
                        tintG: grassTint.Y, tintB: grassTint.Z);
                }
                else
                {
                    ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, block, light);
                }
            }
        }
    }

    private void BuildCrossFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        float offsetX = 0f, offsetZ = 0f;
        if (BlockRegistry.Get(block).HasCrossOffset)
        {
            int hash = (int)(wx * 3129871) ^ ((int)wz * 116129781);
            hash = hash * hash * 42317861 + hash * 11;
            offsetX = ((hash >> 16 & 15) / 15f - 0.5f) * 0.5f;
            offsetZ = ((hash >> 24 & 15) / 15f - 0.5f) * 0.5f;
        }

        Vector3 tint = Vector3.One;
        if (block == BlockType.GrassTuft)
        {
            tint = TuftTint[x + z * WIDTH];
            if (tint == Vector3.Zero)
                tint = GrassTint[x + z * WIDTH];
        }

        ChunkMeshBuilder.AddCross(verts, wx + offsetX, y, wz + offsetZ, block, (byte)GetMetadata(x, y, z),
            LightAt(x, y, z), tintR: tint.X, tintG: tint.Y, tintB: tint.Z);
    }

    private void BuildTorchFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        int meta = GetMetadata(x, y, z);
        int facing = meta == 0 ? -1 : meta - 1;
        ChunkMeshBuilder.AddTorch(verts, wx, y, wz, block, LightAt(x, y, z), facing);
    }

    private void BuildFireFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        var below = GetBlockAt(x, y - 1, z);
        bool hasSolidBase = BlockRegistry.IsSolid(below) || BlockFire.GetEncouragement(below) > 0;
        bool fNegX = BlockFire.GetEncouragement(GetBlockAt(x - 1, y, z)) > 0;
        bool fPosX = BlockFire.GetEncouragement(GetBlockAt(x + 1, y, z)) > 0;
        bool fNegZ = BlockFire.GetEncouragement(GetBlockAt(x, y, z - 1)) > 0;
        bool fPosZ = BlockFire.GetEncouragement(GetBlockAt(x, y, z + 1)) > 0;
        bool fAbove = BlockFire.GetEncouragement(GetBlockAt(x, y + 1, z)) > 0;
        ChunkMeshBuilder.AddFire(verts, wx, y, wz, block, LightAt(x, y, z),
            hasSolidBase, fNegX, fPosX, fNegZ, fPosZ, fAbove);
    }

    private void BuildWireFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz)
    {
        int connected = VoltiteEngine.WireConnectionMask(mWorld, (int)wx, y, (int)wz, out int climbMask);
        int power = GetMetadata(x, y, z);
        ChunkMeshBuilder.AddFlatWire(verts, wx, y, wz, connected, climbMask, power, LightAt(x, y, z));
    }

    private void BuildLeverFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        int meta = GetMetadata(x, y, z);
        int attachment = meta & 7;
        int facing = attachment == 0 ? -1 : attachment - 1;
        ChunkMeshBuilder.AddLever(verts, wx, y, wz, block, LightAt(x, y, z), BlockLever.IsOn(meta), facing);
    }

    private void BuildFenceFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz)
    {
        int connect = 0;
        if (IsFenceNeighbor(mWorld, (int)wx - 1, y, (int)wz))
            connect |= 1;
        if (IsFenceNeighbor(mWorld, (int)wx + 1, y, (int)wz))
            connect |= 2;
        if (IsFenceNeighbor(mWorld, (int)wx, y, (int)wz - 1))
            connect |= 4;
        if (IsFenceNeighbor(mWorld, (int)wx, y, (int)wz + 1))
            connect |= 8;

        ChunkMeshBuilder.AddFence(verts, wx, y, wz, connect, LightAt(x, y, z));
    }

    private static bool IsFenceNeighbor(World world, int x, int y, int z)
    {
        var b = world.GetBlock(x, y, z);
        return b == BlockType.Fence || BlockRegistry.IsSolid(b);
    }

    private void BuildRailFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        int meta = GetMetadata(x, y, z);
        bool straightOnly = BlockRail.IsStraightOnly(block);
        bool powered = (block == BlockType.PoweredRail && BlockPoweredRail.IsPowered(meta)) ||
                       (block == BlockType.DetectorRail && BlockDetectorRail.IsOn(meta));
        int shape = straightOnly ? meta & 7 : meta;
        ChunkMeshBuilder.AddRail(verts, wx, y, wz, shape, straightOnly, powered, LightAt(x, y, z),
            detector: block == BlockType.DetectorRail);
    }

    private void BuildRepeaterFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        int meta = GetMetadata(x, y, z);
        ChunkMeshBuilder.AddRepeater(verts, wx, y, wz, block, LightAt(x, y, z),
            BlockVoltiteRepeater.Facing(meta), BlockVoltiteRepeater.DelayTier(meta));
    }

    private void BuildIceFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz)
    {
        foreach (var (face, dx, dy, dz) in FaceDirections)
        {
            int nx = x + dx, ny = y + dy, nz = z + dz;
            if (!IsTransparent(nx, ny, nz) || GetBlockAt(nx, ny, nz) == BlockType.Ice)
                continue;

            var light = LightAt(nx, ny, nz);
            ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, BlockType.Ice, light);
        }
    }

    private void BuildFarmlandFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz)
    {
        byte meta = (byte)GetMetadata(x, y, z);
        var topTex = BlockRegistry.Get(BlockType.Farmland).GetTopTexture(meta);
        var bottomTex = BlockRegistry.GetBottomTexture(BlockType.Farmland);
        var sideTex = BlockRegistry.GetSideTexture(BlockType.Farmland);

        foreach (var (face, dx, dy, dz) in FaceDirections)
        {
            int nx = x + dx, ny = y + dy, nz = z + dz;
            if (!IsTransparent(nx, ny, nz)) continue;

            var tex = face switch
            {
                Face.Top => topTex,
                Face.Bottom => bottomTex,
                _ => sideTex
            };
            var light = LightAt(nx, ny, nz);
            ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, tex, light);
        }
    }

    private void BuildFacingBlockFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        int facing = GetMetadata(x, y, z) & 3; // bit 2 is the dungeon chest "unlooted" flag, not part of the facing
        var topTex = BlockRegistry.GetTopTexture(block);
        var bottomTex = BlockRegistry.GetBottomTexture(block);
        var sideTex = BlockRegistry.GetSideTexture(block);
        var frontTex = BlockRegistry.GetFrontTexture(block);

        foreach (var (face, dx, dy, dz) in FaceDirections)
        {
            int nx = x + dx, ny = y + dy, nz = z + dz;
            if (!IsTransparent(nx, ny, nz))
                continue;

            var tex = face switch
            {
                Face.Top => topTex,
                Face.Bottom => bottomTex,
                _ => GetFacingTexture(face, facing, frontTex, sideTex, sideTex)
            };

            var light = LightAt(nx, ny, nz);
            ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, tex, light);
        }
    }

    /// <summary>Metadata: 0 north, 1 south, 2 east, 3 west; the front faces opposite the camera's look</summary>
    private TextureCoords GetFacingTexture(Face geometricFace, int facing, TextureCoords frontTex,
        TextureCoords backTex, TextureCoords sideTex)
    {
        (Face frontFace, Face backFace) = facing switch
        {
            0 => (Face.Front, Face.Back),
            1 => (Face.Back, Face.Front),
            2 => (Face.Left, Face.Right),
            3 => (Face.Right, Face.Left),
            _ => (Face.Front, Face.Back)
        };

        if (geometricFace == frontFace) return frontTex;
        if (geometricFace == backFace) return backTex;
        return sideTex;
    }

    /// <summary>A double chest shows one seamless front; the half on the viewer's left takes the left half of the texture</summary>
    private void BuildDoubleChestFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz)
    {
        int facing = GetMetadata(x, y, z);
        var topTex = BlockRegistry.GetTopTexture(BlockType.DoubleChest);
        var bottomTex = BlockRegistry.GetBottomTexture(BlockType.DoubleChest);
        var sideTex = BlockRegistry.GetSideTexture(BlockType.DoubleChest);

        bool isLeft = IsDoubleChestLeftHalf(x, y, z, facing);
        var frontTex = isLeft ? UvHelper.FromTileCoords(3, 6) : UvHelper.FromTileCoords(4, 6);
        var backTex = isLeft ? UvHelper.FromTileCoords(5, 6) : UvHelper.FromTileCoords(6, 6);

        foreach (var (face, dx, dy, dz) in FaceDirections)
        {
            int nx = x + dx, ny = y + dy, nz = z + dz;
            if (!IsTransparent(nx, ny, nz))
                continue;

            var tex = face switch
            {
                Face.Top => topTex,
                Face.Bottom => bottomTex,
                _ => GetFacingTexture(face, facing, frontTex, backTex, sideTex)
            };

            var light = LightAt(nx, ny, nz);
            ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, tex, light);
        }
    }

    private bool IsDoubleChestLeftHalf(int x, int y, int z, int facing)
    {
        (int rx, int rz) = facing switch
        {
            1 => (-1, 0),
            2 => (0, 1),
            3 => (0, -1),
            _ => (1, 0)
        };

        (int dx, int dz)[] neighbors = [(1, 0), (-1, 0), (0, 1), (0, -1)];
        foreach (var (dx, dz) in neighbors)
        {
            if (GetBlockAt(x + dx, y, z + dz) == BlockType.DoubleChest)
                return dx * rx + dz * rz > 0;
        }

        return true;
    }

    private void BuildSlabFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        float slabTop = y + BlockRegistry.Get(block).BoundsMax.Y;

        ChunkMeshBuilder.AddFace(verts, wx, y, wz, Face.Top, block, LightAt(x, y + 1, z), slabTop);

        foreach (var (face, dx, dy, dz) in FaceDirections)
        {
            if (face == Face.Top)
                continue;

            int nx = x + dx, ny = y + dy, nz = z + dz;

            if (IsTransparent(nx, ny, nz))
            {
                var light = LightAt(nx, ny, nz);
                ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, block, light, slabTop);
            }
        }
    }

    private void BuildStairFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block,
        int facing)
    {
        var light = LightAt(x, y, z);

        ChunkMeshBuilder.AddCroppedBox(verts, wx, y, wz, wx + 1, y + 0.5f, wz + 1, block, light);

        // The back step's position by facing: 0 north, 1 south, 2 east, 3 west
        switch (facing)
        {
            case 0:
                ChunkMeshBuilder.AddCroppedBox(verts, wx, y + 0.5f, wz, wx + 1, y + 1, wz + 0.5f, block, light);
                break;
            case 1:
                ChunkMeshBuilder.AddCroppedBox(verts, wx, y + 0.5f, wz + 0.5f, wx + 1, y + 1, wz + 1, block, light);
                break;
            case 2:
                ChunkMeshBuilder.AddCroppedBox(verts, wx + 0.5f, y + 0.5f, wz, wx + 1, y + 1, wz + 1, block, light);
                break;
            case 3:
                ChunkMeshBuilder.AddCroppedBox(verts, wx, y + 0.5f, wz, wx + 0.5f, y + 1, wz + 1, block, light);
                break;
        }
    }

    /// <summary>Each top corner averages its neighbouring cells so streams form one sheet; fluid with fluid above fills to the top</summary>
    private void BuildFluidFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        bool fluidAbove = GetBlockAt(x, y + 1, z) == block;

        // null = still/source cell; otherwise the angle the top texture rotates to point downhill
        float? flowAngle = FluidFlowAngle(x, y, z, block);

        float h00, h10, h11, h01;
        if (fluidAbove)
        {
            h00 = h10 = h11 = h01 = y + 1f;
        }
        else
        {
            h00 = FluidCornerHeight(x, y, z, block, 0, 0);
            h10 = FluidCornerHeight(x, y, z, block, 1, 0);
            h11 = FluidCornerHeight(x, y, z, block, 1, 1);
            h01 = FluidCornerHeight(x, y, z, block, 0, 1);
        }

        foreach (var (face, dx, dy, dz) in FaceDirections)
        {
            if (face == Face.Top)
            {
                if (!fluidAbove)
                {
                    ChunkMeshBuilder.AddFluidFace(verts, wx, y, wz, face, block,
                        LightAt(x, y + 1, z), h00, h10, h11, h01, flowAngle);
                }
            }
            else if (ShouldDrawFluidFace(x + dx, y + dy, z + dz, block))
            {
                ChunkMeshBuilder.AddFluidFace(verts, wx, y, wz, face, block,
                    LightAt(x + dx, y + dy, z + dz), h00, h10, h11, h01, flowAngle);
            }
        }
    }

    private float? FluidFlowAngle(int x, int y, int z, BlockType fluid)
    {
        var flow = BlockFluid.FlowDirection(mWorld, ChunkX * WIDTH + x, y, ChunkZ * DEPTH + z, fluid);

        if (flow == Vector3.Zero)
            return null;

        // atan2(z, x), rotated back 90 degrees to match the texture's "up" axis
        return MathF.Atan2(flow.Z, flow.X) - MathF.PI / 2f;
    }

    /// <summary>Height of one top corner: the average fill of the cells meeting there, sources weighted 10 to 1 so pools stay flat</summary>
    private float FluidCornerHeight(int x, int y, int z, BlockType fluid, int cornerX, int cornerZ)
    {
        float total = 0f;
        int weight = 0;

        for (int i = 0; i < 4; i++)
        {
            int cx = x + cornerX - (i & 1);
            int cz = z + cornerZ - ((i >> 1) & 1);

            if (GetBlockAt(cx, y + 1, cz) == fluid)
                return y + 1f;

            var here = GetBlockAt(cx, y, cz);
            if (here != fluid)
            {
                // Open air pulls the corner down; a solid neighbor is skipped so fluid stays level against a wall
                if (!BlockRegistry.IsSolid(here))
                {
                    total += 1f;
                    weight++;
                }

                continue;
            }

            int meta = GetMetadataAt(cx, y, cz);
            float fill = BlockFluid.FillFraction(meta);

            if (meta == 0 || (meta & 8) != 0)
            {
                total += fill * 10f;
                weight += 10;
            }

            total += fill;
            weight++;
        }

        if (weight == 0)
            return y + WATER_SURFACE_HEIGHT;

        return y + 1f - total / weight;
    }

    private bool ShouldDrawFluidFace(int x, int y, int z, BlockType fluid)
    {
        var neighbor = GetBlockAt(x, y, z);
        return neighbor != fluid && BlockRegistry.IsTransparent(neighbor);
    }

    private void BuildDoorFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        int meta = BlockDoor.ShapeMeta(GetMetadata(x, y, z), y > 0 ? GetMetadata(x, y - 1, z) : 0);
        var (lx0, lz0, lx1, lz1) = BlockDoor.GetLocalBounds(meta);
        bool topHalf = BlockDoor.IsTopHalf(meta);

        var (bottomCol, bottomRow, topCol, topRow) = block == BlockType.IronDoor
            ? (1, 10, 1, 11)
            : (0, 10, 0, 11);

        int tileCol = topHalf ? topCol : bottomCol;
        int tileRow = topHalf ? topRow : bottomRow;
        var tex = UvHelper.FromTileCoords(tileCol, tileRow);
        var edgeTexLeft = UvHelper.FromPartialTile(tileCol, tileRow, 0, 0, 2, 16);
        var edgeTexRight = UvHelper.FromPartialTile(tileCol, tileRow, 14, 0, 2, 16);
        var bottomCapTex = UvHelper.FromPartialTile(bottomCol, bottomRow, 0, 14, 16, 2);
        var topCapTex = bottomCapTex;
        bool thinX = (lx1 - lx0) < (lz1 - lz0);
        bool mirror = BlockDoor.MirrorNegativeFace(meta);

        var light = LightAt(x, y, z);
        ChunkMeshBuilder.AddDoorBox(verts, wx + lx0, y, wz + lz0, wx + lx1, y + 1, wz + lz1, tex, edgeTexLeft,
            edgeTexRight, topCapTex, bottomCapTex, thinX, light, mirror);
    }

    private void BuildButtonFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz)
    {
        int meta = GetMetadata(x, y, z);
        var (bx0, by0, bz0, bx1, by1, bz1) = BlockButton.GetLocalBounds(meta);

        var tex = BlockRegistry.GetSideTexture(BlockType.Stone);
        var light = LightAt(x, y, z);
        ChunkMeshBuilder.AddCroppedBox(verts, wx + bx0, y + by0, wz + bz0, wx + bx1, y + by1, wz + bz1, tex,
            light);
    }

    private void BuildCakeFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz)
    {
        int bites = GetMetadata(x, y, z);
        var (bx0, by0, bz0, bx1, by1, bz1) = BlockCake.GetLocalBounds(bites);
        var cake = BlockRegistry.Get(BlockType.Cake);

        var light = LightAt(x, y, z);

        foreach (var (face, _, _, _) in FaceDirections)
        {
            var tex = face switch
            {
                Face.Top => cake.TopTextureCoords,
                Face.Bottom => cake.BottomTextureCoords,
                Face.Left when bites > 0 => BlockCake.EatenSideTextureCoords,
                _ => cake.SideTextureCoords
            };

            var uv = face switch
            {
                Face.Top => Crop(tex, bx0, bz0, bx1, bz1),
                Face.Bottom => Crop(tex, bx0, 1 - bz1, bx1, 1 - bz0),
                Face.Front => Crop(tex, bx0, by0, bx1, by1),
                Face.Back => Crop(tex, 1 - bx1, by0, 1 - bx0, by1),
                Face.Right => Crop(tex, 1 - bz1, by0, 1 - bz0, by1),
                _ => Crop(tex, bz0, by0, bz1, by1),
            };

            ChunkMeshBuilder.AddFaceBox(verts, wx + bx0, y + by0, wz + bz0, wx + bx1, y + by1, wz + bz1,
                face, uv, light);
        }
    }

    private static TextureCoords Crop(TextureCoords t, float u0, float v0, float u1, float v1)
    {
        var size = t.BottomRight - t.TopLeft;
        return new TextureCoords()
        {
            TopLeft = t.TopLeft + size * new Vector2(u0, v0),
            BottomRight = t.TopLeft + size * new Vector2(u1, v1),
        };
    }

    private void BuildPlateFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        var (px0, py0, pz0, px1, py1, pz1) = BlockPressurePlate.GetLocalBounds(GetMetadata(x, y, z));
        var tex = BlockRegistry.GetTopTexture(block);

        var light = LightAt(x, y, z);
        ChunkMeshBuilder.AddCroppedBox(verts, wx + px0, y + py0, wz + pz0, wx + px1, y + py1, wz + pz1, tex,
            light);
    }

    private void BuildSixWayFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        var facing = Facing6.ToDirection(GetMetadata(x, y, z));
        var top = BlockRegistry.GetTopTexture(block);
        var side = BlockRegistry.GetSideTexture(block);
        var front = BlockRegistry.GetFrontTexture(block);

        foreach (var (face, dx, dy, dz) in FaceDirections)
        {
            int nx = x + dx, ny = y + dy, nz = z + dz;
            if (!IsTransparent(nx, ny, nz))
                continue;

            bool isFront = (face, facing) switch
            {
                (Face.Back, Direction.North) or (Face.Front, Direction.South) => true,
                (Face.Right, Direction.East) or (Face.Left, Direction.West) => true,
                (Face.Top, Direction.Up) or (Face.Bottom, Direction.Down) => true,
                _ => false,
            };

            var light = LightAt(nx, ny, nz);
            ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, isFront ? front : side, light);
        }
    }

    private void BuildCactusFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz)
    {
        const float IN = 1f / 16f;
        var cactus = BlockRegistry.Get(BlockType.Cactus);

        foreach (var (face, dx, dy, dz) in FaceDirections)
        {
            int nx = x + dx, ny = y + dy, nz = z + dz;
            if (!IsTransparent(nx, ny, nz))
                continue;

            var (x0, x1, z0, z1) = face switch
            {
                Face.Right => (wx, wx + 1 - IN, wz, wz + 1),
                Face.Left => (wx + IN, wx + 1, wz, wz + 1),
                Face.Front => (wx, wx + 1, wz, wz + 1 - IN),
                Face.Back => (wx, wx + 1, wz + IN, wz + 1),
                _ => (wx, wx + 1, wz, wz + 1),
            };

            var tex = face switch
            {
                Face.Top => cactus.TopTextureCoords,
                Face.Bottom => cactus.BottomTextureCoords,
                _ => cactus.SideTextureCoords,
            };

            var light = LightAt(nx, ny, nz);
            ChunkMeshBuilder.AddFaceBox(verts, x0, y, z0, x1, y + 1, z1, face, tex, light);
        }
    }

    private void BuildPistonFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, BlockType block)
    {
        int meta = GetMetadata(x, y, z);
        var facing = Facing6.ToDirection(BlockPiston.Facing(meta));
        // A retracting piston's base stays drawn extended until its arm is fully back in
        bool extended = BlockPiston.IsExtended(meta) ||
                        SuppressedCells.IsHeldExtended(ChunkX * WIDTH + x, y, ChunkZ * DEPTH + z);
        bool sticky = block == BlockType.StickyPiston;

        var front = extended
            ? UvHelper.FromTileCoords(10, 8)
            : (sticky ? UvHelper.FromTileCoords(9, 8) : UvHelper.FromTileCoords(8, 8));
        var back = UvHelper.FromTileCoords(7, 8);
        // Retracted uses the full tile; extended crops the bottom 12 pixels (atlas rows start at the bottom, so sy=0)
        var side = extended ? UvHelper.FromPartialTile(6, 8, 0, 0, 16, 12) : UvHelper.FromTileCoords(6, 8);

        if (extended)
        {
            var (bx0, by0, bz0, bx1, by1, bz1) = PistonBaseBounds(facing);
            ChunkMeshBuilder.AddPistonBaseBox(verts, wx + bx0, y + by0, wz + bz0, wx + bx1, y + by1, wz + bz1,
                facing, front, back, side, LightAt(x, y, z));
            return;
        }

        foreach (var (face, dx, dy, dz) in FaceDirections)
        {
            int nx = x + dx, ny = y + dy, nz = z + dz;
            if (!IsTransparent(nx, ny, nz))
                continue;

            var faceDir = face switch
            {
                Face.Front => Direction.South, Face.Back => Direction.North,
                Face.Right => Direction.East, Face.Left => Direction.West,
                Face.Top => Direction.Up, _ => Direction.Down,
            };

            var tex = faceDir == facing ? front
                : faceDir == Directions.Opposite(facing) ? back
                : side;

            int turns = facing switch
            {
                Direction.Up or Direction.Down => 0,
                Direction.North or Direction.South => faceDir is Direction.East or Direction.West ? 1 : 0,
                _ => 1,
            };
            // North's baseline is mirrored on X relative to South, so it needs two extra turns
            if (faceDir == Direction.North)
                turns = (turns + 2) & 3;
            // Hardcoded: facing West or North needs all side textures flipped 180 an extra time
            if (facing is Direction.West or Direction.North)
                turns = (turns + 2) & 3;
            // The east side needs an extra half turn when facing north or south
            if (faceDir == Direction.East && facing is Direction.North or Direction.South)
                turns = (turns + 2) & 3;
            // Hardcoded: facing up, the north side is upside down
            if (facing == Direction.Up && faceDir == Direction.North)
                turns = (turns + 2) & 3;
            // Hardcoded: facing down, every side but north is upside down
            if (facing == Direction.Down && faceDir != Direction.North)
                turns = (turns + 2) & 3;

            int appliedTurns = tex == side ? turns : 0;
            ChunkMeshBuilder.AddFace(verts, wx, y, wz, face, tex, LightAt(nx, ny, nz),
                uvQuarterTurns: appliedTurns);
        }
    }

    private const float PISTON_PLATE = 4f / 16f;

    private static (float, float, float, float, float, float) PistonBaseBounds(Direction facing)
    {
        const float t = PISTON_PLATE;
        return facing switch
        {
            Direction.Down => (0f, t, 0f, 1f, 1f, 1f),
            Direction.Up => (0f, 0f, 0f, 1f, 1f - t, 1f),
            Direction.North => (0f, 0f, t, 1f, 1f, 1f),
            Direction.South => (0f, 0f, 0f, 1f, 1f, 1f - t),
            Direction.West => (t, 0f, 0f, 1f, 1f, 1f),
            _ => (0f, 0f, 0f, 1f - t, 1f, 1f),
        };
    }

    private static ((float, float, float, float, float, float) plate, (float, float, float, float, float, float) rod)
        PistonHeadBounds(Direction facing)
    {
        const float t = PISTON_PLATE;
        // The rod reaches t past the cell boundary to meet the base's receded face
        return facing switch
        {
            Direction.Down => ((0f, 0f, 0f, 1f, t, 1f), (0.375f, t, 0.375f, 0.625f, 1f + t, 0.625f)),
            Direction.Up => ((0f, 1f - t, 0f, 1f, 1f, 1f), (0.375f, -t, 0.375f, 0.625f, 1f - t, 0.625f)),
            Direction.North => ((0f, 0f, 0f, 1f, 1f, t), (0.375f, 0.375f, t, 0.625f, 0.625f, 1f + t)),
            Direction.South => ((0f, 0f, 1f - t, 1f, 1f, 1f), (0.375f, 0.375f, -t, 0.625f, 0.625f, 1f - t)),
            Direction.West => ((0f, 0f, 0f, t, 1f, 1f), (t, 0.375f, 0.375f, 1f + t, 0.625f, 0.625f)),
            _ => ((1f - t, 0f, 0f, 1f, 1f, 1f), (-t, 0.375f, 0.375f, 1f - t, 0.625f, 0.625f)),
        };
    }

    private void BuildPistonHeadFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz) =>
        BuildPistonHeadFaces(verts, x, y, z, wx, wz, GetMetadata(x, y, z), shortRod: false, (x, y, z));

    /// <summary>meta is passed in for a retracting arm; shortRod stops it poking out of the base; lightCell is where it's lit from</summary>
    private void BuildPistonHeadFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz, int meta,
        bool shortRod,
        (int x, int y, int z) lightCell)
    {
        var facing = Facing6.ToDirection(BlockPistonHead.Facing(meta));
        bool sticky = BlockPistonHead.IsSticky(meta);

        var front = sticky ? UvHelper.FromTileCoords(9, 8) : UvHelper.FromTileCoords(8, 8);
        var back = UvHelper.FromTileCoords(8, 8);
        var side = UvHelper.FromTileCoords(6, 8);

        var light = LightAt(lightCell);

        var (plate, rod) = PistonHeadBounds(facing);
        if (shortRod)
            rod = ShortenRod(rod, facing);

        var n = Facing6.ToVector(BlockPistonHead.Facing(meta));
        int axis = n.X != 0 ? 0 : n.Y != 0 ? 1 : 2;
        float sign = n.X + n.Y + n.Z;
        var origin = new Vector3(wx, y, wz);

        float Along(Vector3 l) => sign > 0 ? ChunkMeshBuilder.Component(l, axis) : 1f - ChunkMeshBuilder.Component(l, axis);

        void Box((float x0, float y0, float z0, float x1, float y1, float z1) b, bool isPlate)
        {
            var min = origin + new Vector3(b.x0, b.y0, b.z0);
            var max = origin + new Vector3(b.x1, b.y1, b.z1);

            foreach (var (face, faceAxis, faceSign) in ChunkMeshBuilder.FaceAxes)
            {
                TextureCoords tex;
                Func<Vector3, Vector2> map;
                if (faceAxis == axis)
                {
                    if (!isPlate)
                        continue;

                    tex = faceSign == sign ? front : back;
                    map = p =>
                    {
                        var l = p - origin;
                        return axis == 1
                            ? new Vector2(l.X * 16f, l.Z * 16f)
                            : new Vector2((axis == 0 ? l.Z : l.X) * 16f, (1f - l.Y) * 16f);
                    };
                }
                else
                {
                    tex = side;
                    int across = 3 - axis - faceAxis;
                    map = p =>
                    {
                        var l = p - origin;
                        float w = ChunkMeshBuilder.Component(l, across);
                        float a = Along(l);
                        if (isPlate)
                            return new Vector2((across == 1 ? 1f - w : w) * 16f, (1f - a) * 16f);

                        float row = across == 1 ? 0.625f - w : w - 0.375f;
                        return new Vector2((1f - PISTON_PLATE - a) * 16f, row * 16f);
                    };
                }

                ChunkMeshBuilder.AddMappedFace(verts, min, max, face, tex, map, light);
            }
        }

        Box(plate, isPlate: true);
        Box(rod, isPlate: false);
    }

    private static (float, float, float, float, float, float) ShortenRod(
        (float x0, float y0, float z0, float x1, float y1, float z1) r,
        Direction facing) => facing switch
    {
        Direction.East => (r.x0 + 0.5f, r.y0, r.z0, r.x1, r.y1, r.z1),
        Direction.West => (r.x0, r.y0, r.z0, r.x1 - 0.5f, r.y1, r.z1),
        Direction.Up => (r.x0, r.y0 + 0.5f, r.z0, r.x1, r.y1, r.z1),
        Direction.Down => (r.x0, r.y0, r.z0, r.x1, r.y1 - 0.5f, r.z1),
        Direction.South => (r.x0, r.y0, r.z0 + 0.5f, r.x1, r.y1, r.z1),
        _ => (r.x0, r.y0, r.z0, r.x1, r.y1, r.z1 - 0.5f),
    };
}