using DCI.BlockEntities;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Interaction;
using DCI.Terrain.Voltite;

namespace DCI.Terrain;

/// <summary>Everything the placer needs to know about who is placing and how.</summary>
public struct PlacementRequest
{
    public BlockType Block;
    public byte Metadata;
    public Vector3 Front;
    public float YawDegrees;
    public bool IsSneaking;
    public Aabb? PlayerBox;

    public bool AllowCombine;

    public bool SpawnFalling;

    public Action<FallingBlockEntity>? OnFallingBlock;

    public Action<Vector3i, Vector3i, BlockType>? OnPlaced;
}

/// <summary>Block placement rules (facing, walls, doors, beds, rails, signs, merging, portals) for client and server.</summary>
public static class BlockPlacer
{
    /// <returns>True if a block was placed and one item should be taken from the stack.</returns>
    public static bool TryPlace(World world, Vector3i blockPos, Vector3i? placePos, in PlacementRequest req)
    {
        bool consumed = false;
        var hitBlock = world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z);
        if (!placePos.HasValue || req.Block == BlockType.Air)
            return false;

        if (BlockRegistry.Get(hitBlock).IsReplaceable)
            placePos = blockPos;

        if (req.AllowCombine)
        {
            if (SlabTable.IsSingle(req.Block, out var doubled) && hitBlock == req.Block)
            {
                world.SetBlock(blockPos.X, blockPos.Y, blockPos.Z, doubled);

                GameContext.Current.AudioManager.PlayBlockContactSound(BlockRegistry.GetBlockBreakMaterial(req.Block));
                world.SetChunkAsModified(blockPos.X, blockPos.Y, blockPos.Z);
                consumed = true;
                return consumed;
            }

            if (req.Block == BlockType.Chest)
            {
                var pp = placePos.Value;
                Vector3i[] neighbors =
                {
                    new(pp.X + 1, pp.Y, pp.Z),
                    new(pp.X - 1, pp.Y, pp.Z),
                    new(pp.X, pp.Y, pp.Z + 1),
                    new(pp.X, pp.Y, pp.Z - 1),
                };

                foreach (var neighbor in neighbors)
                {
                    if (world.GetBlock(neighbor.X, neighbor.Y, neighbor.Z) != BlockType.Chest)
                        continue;

                    var canonicalPos = GetDoubleChestCanonical(pp, neighbor);

                    var oldChest = BlockEntityManager.GetChestIfExists(neighbor);
                    BlockEntityManager.Remove(neighbor);

                    var dc = BlockEntityManager.GetOrCreateDoubleChest(canonicalPos);
                    if (oldChest != null)
                    {
                        // The old chest's items go in its own half: slots 0 to 26 for the canonical half, 27 to 53 for the other
                        int destStart = canonicalPos == neighbor ? 0 : 27;
                        for (int i = 0; i < ChestData.CHEST_SLOTS; i++)
                        {
                            dc.SetSlot(destStart + i, oldChest.GetSlot(i));
                        }
                    }

                    byte facing =
                        (byte)(world.GetMetadata(neighbor.X, neighbor.Y, neighbor.Z) &
                               3); // drop the dungeon "unlooted" bit
                    // The front must be on a long side, so a facing along the pair's axis is turned toward the player
                    bool pairAlongX = neighbor.X != pp.X;
                    bool facesAlongX = facing is 2 or 3;
                    if (pairAlongX == facesAlongX)
                        facing = pairAlongX
                            ? (req.Front.Z > 0 ? (byte)1 : (byte)0)
                            : (req.Front.X > 0 ? (byte)2 : (byte)3);
                    world.SetBlock(neighbor.X, neighbor.Y, neighbor.Z, BlockType.DoubleChest);
                    world.SetBlock(pp.X, pp.Y, pp.Z, BlockType.DoubleChest);
                    world.SetMetadata(neighbor.X, neighbor.Y, neighbor.Z, facing);
                    world.SetMetadata(pp.X, pp.Y, pp.Z, facing);
                    GameContext.Current.AudioManager.PlayBlockContactSound(
                        BlockRegistry.GetBlockBreakMaterial(BlockType.Chest));
                    world.SetChunkAsModified(neighbor.X, neighbor.Y, neighbor.Z);
                    world.SetChunkAsModified(pp.X, pp.Y, pp.Z);
                    consumed = true;
                    return consumed;
                }
            }
        }

        var placeBMin = BlockRegistry.GetBoundsMin(req.Block);
        var placeBMax = BlockRegistry.GetBoundsMax(req.Block);
        var placeVec = new Vector3(placePos.Value.X, placePos.Value.Y, placePos.Value.Z);
        Aabb blockBox = new Aabb(placeVec + placeBMin, placeVec + placeBMax);
        bool blockedByPlayer = req.PlayerBox is { } playerBox && playerBox.Intersects(blockBox) &&
                               !Physics.CanLiftOnto(world, playerBox, blockBox.Max.Y);
        if (!blockedByPlayer || !BlockRegistry.IsSolid(req.Block))
        {
            int x = placePos.Value.X, y = placePos.Value.Y, z = placePos.Value.Z;
            var blockToPlace = req.Block;
            byte placeMeta = req.Metadata;
            bool wallMounted = false;

            Vector3i
                supportBlockOffset =
                    Vector3i.Zero;

            if (blockToPlace == BlockType.Torch)
            {
                if (world.GetBlock(x, y, z) == BlockType.Water)
                    return consumed;

                var diff = placePos.Value - blockPos;

                if (diff.Y == -1)
                    return consumed;

                if (diff.Y == 1 || diff == Vector3i.Zero)
                {
                    // Standing torch: metadata is forced to 0 so a stack carrying wall metadata still stands upright
                    if (!BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z)))
                        return consumed;
                    placeMeta = 0;
                }
                else
                {
                    // Wall torch: metadata 1=North, 2=South, 3=East, 4=West
                    if (diff.X == 1)
                    {
                        placeMeta = 4;
                        supportBlockOffset.X = -1;
                    }
                    else if (diff.X == -1)
                    {
                        placeMeta = 3;
                        supportBlockOffset.X = 1;
                    }
                    else if (diff.Z == 1)
                    {
                        placeMeta = 1;
                        supportBlockOffset.Z = -1;
                    }
                    else if (diff.Z == -1)
                    {
                        placeMeta = 2;
                        supportBlockOffset.Z = 1;
                    }

                    wallMounted = true;

                    if (!BlockRegistry.IsSolid(world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z)))
                        return consumed;
                }
            }
            else if (blockToPlace == BlockType.Lever || blockToPlace == BlockType.StoneButton ||
                     blockToPlace == BlockType.VoltiteTorchLit)
            {
                if (blockToPlace == BlockType.VoltiteTorchLit && world.GetBlock(x, y, z) == BlockType.Water)
                    return consumed;
                // Same attachment scheme as BlockTorch: 0 floor, 1 to 4 wall north, south, east, west
                var diff = placePos.Value - blockPos;

                if (diff.Y == -1)
                    return consumed;

                if (diff.Y == 1 || diff == Vector3i.Zero)
                {
                    if (!BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z)))
                        return consumed;
                    placeMeta = 0;
                }
                else
                {
                    if (diff.X == 1)
                    {
                        placeMeta = 4;
                        supportBlockOffset.X = -1;
                    }
                    else if (diff.X == -1)
                    {
                        placeMeta = 3;
                        supportBlockOffset.X = 1;
                    }
                    else if (diff.Z == 1)
                    {
                        placeMeta = 1;
                        supportBlockOffset.Z = -1;
                    }
                    else if (diff.Z == -1)
                    {
                        placeMeta = 2;
                        supportBlockOffset.Z = 1;
                    }

                    wallMounted = true;

                    if (!BlockRegistry.IsSolid(world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z)))
                        return consumed;
                }
            }
            else if (blockToPlace == BlockType.Ladder)
            {
                // Wall only, facing 1 north, 2 south, 3 east, 4 west, like a wall torch
                var diff = placePos.Value - blockPos;

                if (diff.X == 1)
                {
                    placeMeta = 4;
                    supportBlockOffset.X = -1;
                }
                else if (diff.X == -1)
                {
                    placeMeta = 3;
                    supportBlockOffset.X = 1;
                }
                else if (diff.Z == 1)
                {
                    placeMeta = 1;
                    supportBlockOffset.Z = -1;
                }
                else if (diff.Z == -1)
                {
                    placeMeta = 2;
                    supportBlockOffset.Z = 1;
                }
                else return consumed;

                wallMounted = true;

                if (!BlockRegistry.IsSolid(world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z)))
                    return consumed;
            }
            else if (blockToPlace == BlockType.Sign)
            {
                // Yaw 0 looks along +X but rotation 0 faces -Z, hence the quarter turn
                var clickDiff = placePos.Value - blockPos;
                if (clickDiff.Y == 1)
                {
                    float yawDeg = ((req.YawDegrees % 360f) + 360f) % 360f;
                    placeMeta = (byte)(((int)MathF.Round((yawDeg - 90f) / 22.5f)) & 15);
                }
                else if (clickDiff.Y == -1)
                {
                    return consumed;
                }
                else
                {
                    if (clickDiff.X == 1)
                    {
                        placeMeta = 4;
                        supportBlockOffset.X = -1;
                    }
                    else if (clickDiff.X == -1)
                    {
                        placeMeta = 3;
                        supportBlockOffset.X = 1;
                    }
                    else if (clickDiff.Z == 1)
                    {
                        placeMeta = 1;
                        supportBlockOffset.Z = -1;
                    }
                    else if (clickDiff.Z == -1)
                    {
                        placeMeta = 2;
                        supportBlockOffset.Z = 1;
                    }
                    else return consumed;

                    wallMounted = true;
                    blockToPlace = BlockType.WallSign;

                    if (!BlockRegistry.IsSolid(world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z)))
                        return consumed;
                }
            }
            else if (DoorBlock.IsDoor(blockToPlace))
            {
                var clickDiff = placePos.Value - blockPos;
                if (clickDiff.Y != 1)
                    return consumed;

                if (y + 1 >= Chunk.HEIGHT || !VoltiteEngine.IsConductor(world, x, y - 1, z) ||
                    world.GetBlock(x, y + 1, z) != BlockType.Air)
                    return consumed;

                byte meta = BlockDoor.PlacementMeta(world, x, y, z, req.Front, blockToPlace);

                world.SetBlock(x, y, z, blockToPlace);
                world.SetMetadata(x, y, z, meta);
                world.SetBlock(x, y + 1, z, blockToPlace);
                world.SetMetadata(x, y + 1, z, (byte)(meta | BlockDoor.TOP_BIT));

                GameContext.Current.AudioManager.PlayBlockContactSound(
                    BlockRegistry.GetBlockBreakMaterial(blockToPlace));
                consumed = true;
                world.SetChunkAsModified(x, y, z);
                return consumed; // both halves are placed here, so skip the single block path below
            }
            else if (blockToPlace == BlockType.Bed)
            {
                var clickDiff = placePos.Value - blockPos;
                if (clickDiff.Y != 1)
                    return consumed;

                // Facing 0 north, 1 south, 2 east, 3 west, snapped to the look axis; the foot is one step that way from the head
                var front = req.Front;
                byte facing = MathF.Abs(front.X) > MathF.Abs(front.Z)
                    ? (front.X > 0 ? (byte)2 : (byte)3)
                    : (front.Z > 0 ? (byte)1 : (byte)0);

                var (fx, fz) = BlockBed.FacingOffset(facing);
                int footX = x + fx, footZ = z + fz;

                var footBlock = world.GetBlock(footX, y, footZ);
                bool footOpen = footBlock == BlockType.Air || BlockRegistry.Get(footBlock).IsReplaceable;
                if (!footOpen
                    || !BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z))
                    || !BlockRegistry.IsSolid(world.GetBlock(footX, y - 1, footZ)))
                    return consumed;

                world.SetBlock(x, y, z, BlockType.Bed);
                world.SetMetadata(x, y, z, (byte)(facing | 8));
                world.SetBlock(footX, y, footZ, BlockType.Bed);
                world.SetMetadata(footX, y, footZ, facing);

                GameContext.Current.AudioManager.PlayBlockContactSound(
                    BlockRegistry.GetBlockBreakMaterial(BlockType.Bed));
                consumed = true;
                world.SetChunkAsModified(x, y, z);
                world.SetChunkAsModified(footX, y, footZ);
                return consumed; // both halves are placed here, so skip the single block path below
            }
            else if (BlockRegistry.GetRenderType(blockToPlace) == RenderingType.Stair
                     || blockToPlace == BlockType.Furnace
                     || blockToPlace == BlockType.Chest
                     || blockToPlace == BlockType.Pumpkin
                     || blockToPlace == BlockType.JackOLantern
                     || blockToPlace == BlockType.VoltiteRepeaterOff
                     || blockToPlace == BlockType.Trapdoor)
            {
                // Facing 0 north, 1 south, 2 east, 3 west, from the stronger look axis, so the block faces away from the player
                var front = req.Front;
                float absX = MathF.Abs(front.X);
                float absZ = MathF.Abs(front.Z);

                if (absX > absZ)
                    placeMeta = front.X > 0 ? (byte)2 : (byte)3;
                else
                    placeMeta = front.Z > 0 ? (byte)1 : (byte)0;
            }
            else if (blockToPlace == BlockType.Rail)
            {
                var clickDiff = placePos.Value - blockPos;
                if (clickDiff.Y != 1 || !BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z)))
                    return consumed;

                placeMeta = (byte)BlockRail.ChooseShape(world, x, y, z, req.YawDegrees);
            }
            else if (blockToPlace is BlockType.PoweredRail or BlockType.DetectorRail)
            {
                var clickDiff = placePos.Value - blockPos;
                if (clickDiff.Y != 1 || !BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z)))
                    return consumed;

                int shape = BlockRail.ChooseShape(world, x, y, z, req.YawDegrees);

                if (BlockRail.IsCurve(shape))
                {
                    shape = (shape is BlockRail.CURVE_NE or BlockRail.CURVE_SW)
                        ? BlockRail.FLAT_NS
                        : BlockRail.FLAT_EW;
                }

                placeMeta = (byte)shape;
            }
            else if (blockToPlace is BlockType.Piston or BlockType.StickyPiston or BlockType.Dispenser)
            {
                placeMeta = Facing6.TowardPlayer(req.Front);
            }
            else if (BlockRegistry.NeedsSupportBelow(blockToPlace))
            {
                if (!BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z)))
                    return consumed;
            }

            // Gravity blocks appear where aimed and then fall (see the conversion after SetBlock below)

            var existing = world.GetBlock(x, y, z);
            bool existingIsReplaceable = BlockRegistry.Get(existing).IsReplaceable;
            if (existing != BlockType.Air && existing != BlockType.Water && existing != BlockType.Lava &&
                !existingIsReplaceable)
                return consumed;

            if (existingIsReplaceable)
            {
                BlockRegistry.Get(existing).OnRemoved(world, x, y, z);
                GameContext.Current.ParticleSystem.SpawnBlockBreakParticles(new Vector3i(x, y, z),
                    existing);
            }

            if (world.GetBlock(x, y - 1, z) == BlockType.Grass && !BlockRegistry.GetSuffocatesBeneath(blockToPlace))
            {
                world.SetBlock(x, y - 1, z, BlockType.Dirt);
            }

            // Wall torches already point SupportBlockOffset at their wall; everything else rests on the block below
            if (!wallMounted)
                supportBlockOffset.Y = -1;

            if (!BlockRegistry.CanBlockSupport(blockToPlace,
                    world.GetBlock(x + supportBlockOffset.X, y + supportBlockOffset.Y, z + supportBlockOffset.Z)))
                return consumed;

            if (blockToPlace is BlockType.BrownMushroom or BlockType.RedMushroom &&
                !BlockMushroom.DarkEnough(world, x, y, z))
                return consumed;

            world.SetBlock(x, y, z, blockToPlace);
            req.OnPlaced?.Invoke(blockPos, new Vector3i(x, y, z), blockToPlace);
            if (placeMeta != 0)
            {
                world.SetMetadata(x, y, z, placeMeta);
            }

            if (blockToPlace == BlockType.Sign || blockToPlace == BlockType.WallSign)
            {
                GameContext.Current.OpenSignEdit(new Vector3i(x, y, z));
            }

            GameContext.Current.AudioManager.PlayBlockContactSound(
                BlockRegistry.GetBlockBreakMaterial(blockToPlace));
            world.SetChunkAsModified(x, y, z);

            if (req.SpawnFalling && BlockRegistry.IsGravityBlock(blockToPlace)
                                 && !BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z)))
            {
                FallingBlockEntity.SpawnFrom(world, new Vector3i(x, y, z), req.OnFallingBlock);
            }

            consumed = true;
        }

        return consumed;
    }

    public static Vector3i? GetDoubleChestNeighbor(World world, Vector3i pos)
    {
        Vector3i[] neighbors =
        {
            new(pos.X + 1, pos.Y, pos.Z),
            new(pos.X - 1, pos.Y, pos.Z),
            new(pos.X, pos.Y, pos.Z + 1),
            new(pos.X, pos.Y, pos.Z - 1),
        };

        foreach (var n in neighbors)
        {
            if (world.GetBlock(n.X, n.Y, n.Z) == BlockType.DoubleChest)
                return n;
        }

        return null;
    }

    /// <summary>The canonical half of a double chest (lower X, then lower Z); its position keys the shared ChestData.</summary>
    public static Vector3i GetDoubleChestCanonical(Vector3i a, Vector3i? b)
    {
        if (!b.HasValue)
            return a;

        if (a.X != b.Value.X)
            return a.X < b.Value.X ? a : b.Value;

        return a.Z < b.Value.Z ? a : b.Value;
    }


    /// <summary>Breaking half a double chest drops that half's slots; the other half becomes a single chest.</summary>
    public static void BreakDoubleChest(World world, Vector3i blockPos, Action<Vector3, ItemStack> drop)
    {
        // The shared 54 slot inventory is keyed by the canonical half, so find it first
        var otherPos = BlockPlacer.GetDoubleChestNeighbor(world, blockPos);
        var canonicalPos = BlockPlacer.GetDoubleChestCanonical(blockPos, otherPos);
        bool breakingCanonical = blockPos == canonicalPos;

        var dc = BlockEntityManager.GetOrCreateDoubleChest(canonicalPos);
        var center = new Vector3(blockPos.X + 0.5f, blockPos.Y + 0.5f, blockPos.Z + 0.5f);

        // Slots 0 to 26 belong to the canonical half, 27 to 53 to the other; drop the broken half's
        int dropStart = breakingCanonical ? 0 : 27;
        for (int i = dropStart; i < dropStart + ChestData.CHEST_SLOTS; i++)
        {
            var item = dc.GetSlot(i);
            if (item.HasValue)
            {
                drop(center, item.Value);
            }
        }

        if (otherPos.HasValue)
        {
            int surviveStart = breakingCanonical ? 27 : 0;
            var surviving = new ChestData(otherPos.Value);
            for (int i = 0; i < ChestData.CHEST_SLOTS; i++)
            {
                surviving.SetSlot(i, dc.GetSlot(surviveStart + i));
            }

            BlockEntityManager.Remove(canonicalPos);
            BlockEntityManager.RegisterChest(otherPos.Value, surviving);
            // SetBlock clears metadata, so carry the facing over to the surviving chest
            byte facing = (byte)world.GetMetadata(otherPos.Value.X, otherPos.Value.Y, otherPos.Value.Z);
            world.SetBlock(otherPos.Value.X, otherPos.Value.Y, otherPos.Value.Z, BlockType.Chest);
            world.SetMetadata(otherPos.Value.X, otherPos.Value.Y, otherPos.Value.Z, facing);
            world.SetChunkAsModified(otherPos.Value.X, otherPos.Value.Y, otherPos.Value.Z);
        }
        else
        {
            BlockEntityManager.Remove(canonicalPos);
        }
    }
}