using DCI.BlockEntities;
using DCI.Core;
using DCI.Items;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Interaction;
using DCI.Terrain.Blocks.Voltite;

namespace DCI.GameEntity;

/// <summary>World interaction: progressive breaking, placement and held item use, all raycast from the camera</summary>
public partial class Player
{
    public Action<Vector3i>? OnBlockBroken;

    public Action<Vector3i>? OnBlockBreakStarted;

    public Action<Vector3i, Vector3i, BlockType>? OnBlockPlaced;

    public Action<Vector3i>? OnBlockUsed;

    private float mBreakProgress;
    private Vector3i? mBreakingPos;

    private float
        mBreakHardness;

    private float mBreakCooldown;

    private const float BREAK_DELAY = 5f / Core.TickSystem.TPS;
    private float mDigSoundTimer;

    public Vector3i? BreakingBlockPos => mBreakingPos;

    /// <summary>Advances progressive breaking; call every frame with whether the attack button is held.</summary>
    public void UpdateBreaking(World world, float dt, bool holdingAttack)
    {
        if (mBreakCooldown > 0f)
        {
            mBreakCooldown -= dt;
            return;
        }

        var hit = world.Raycast(Camera.Position, Camera.Front);
        bool hitBlock = hit.Type == RaycastHitType.Block;

        if (!holdingAttack || !hitBlock || (mBreakingPos.HasValue && hit.BlockPos != mBreakingPos.Value))
        {
            ResetBreakProgress();
            if (!holdingAttack || !hitBlock)
                return;
        }

        if (GameContext.Current.IsCreative && GetHeldTool()?.ToolType == ToolType.Sword)
            return;

        var blockPos = hit.BlockPos;
        var blockType = world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z);

        if (!BlockRegistry.IsBreakable(blockType))
            return;

        float hardness = BlockRegistry.GetHardness(blockType);

        if (hardness <= 0f || this.IsFlying || GameContext.Current.IsCreative)
        {
            BreakBlock(world, blockPos);
            mBreakCooldown = BREAK_DELAY;
            return;
        }

        var tool = GetHeldTool();
        var block = BlockRegistry.Get(blockType);
        bool correctTool = tool != null && tool.ToolType == block.PreferredTool;

        // A block you can't harvest mines at 1/100 speed, anything else at tool speed / 30
        float toolStrength = correctTool ? tool!.MiningSpeed : 1f;
        float divisor = block.CanHarvestWith(tool) ? 30f : 100f;
        float damagePerSecond = toolStrength / hardness / divisor * 20f;

        if (IsUnderWater)
            damagePerSecond *= 0.2f;

        if (!IsOnGround)
            damagePerSecond *= 0.2f;

        if (!mBreakingPos.HasValue)
        {
            OnBlockBreakStarted?.Invoke(blockPos);
            BlockRegistry.Get(blockType).OnPunched(world, blockPos.X, blockPos.Y, blockPos.Z);
            mBreakingPos = blockPos;
            mBreakHardness = 1f;
            mBreakProgress = 0f;
        }

        mBreakProgress += damagePerSecond * dt;
        mDigSoundTimer -= dt;

        if (mDigSoundTimer <= 0f)
        {
            mDigSoundTimer = 0.25f;
            GameContext.Current.AudioManager.PlayBlockContactSound(BlockRegistry.GetBlockBreakMaterial(blockType));
        }

        if (mBreakProgress >= 1f)
        {
            BreakBlock(world, blockPos);
            mBreakCooldown = BREAK_DELAY;
            ResetBreakProgress();
        }
    }

    public int GetBreakStage()
    {
        if (!mBreakingPos.HasValue || mBreakHardness <= 0f)
            return -1;

        float ratio = mBreakProgress / mBreakHardness;
        int stage = (int)(ratio * 7f);
        return Math.Clamp(stage, 0, 6);
    }

    private void ResetBreakProgress()
    {
        mBreakProgress = 0f;
        mBreakingPos = null;
        mBreakHardness = 0f;
        mDigSoundTimer = 0f;
    }

    /// <summary>Destroys the block, handling slabs, furnaces and chests before the generic drop and tool damage.</summary>
    private void BreakBlock(World world, Vector3i blockPos)
    {
        var blockType = world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z);

        if (SlabTable.IsDouble(blockType, out var singleSlab))
        {
            world.SetBlock(blockPos.X, blockPos.Y, blockPos.Z, singleSlab);
            GameContext.Current.ParticleSystem.SpawnBlockBreakParticles(blockPos, blockType);
            
            GameContext.Current.AudioManager.PlayBlockBreakSound(BlockRegistry.GetBlockBreakMaterial(blockType));
            world.SetChunkAsModified(blockPos.X, blockPos.Y, blockPos.Z);
            return;
        }

        GameContext.Current.CloseContainerFor(blockType);

        // Only in singleplayer; a server destroys block entities itself and replicates the drops
        if (OnBlockBroken == null)
        {
            if (blockType == BlockType.DoubleChest)
            {
                BlockPlacer.BreakDoubleChest(world, blockPos,
                    (at, item) => world.AddEntity(new DroppedItemEntity(at, item)));
            }
            else if (blockType is BlockType.Furnace or BlockType.FurnaceLit or BlockType.Chest or BlockType.Sign)
            {
                BlockEntityManager.DestroyAt(blockPos, world);
            }
        }

        byte meta = (byte)world.GetMetadata(blockPos.X, blockPos.Y, blockPos.Z);
        world.SetBlock(blockPos.X, blockPos.Y, blockPos.Z, BlockType.Air);
        OnBlockBroken?.Invoke(blockPos);
        GameContext.Current.ParticleSystem.SpawnBlockBreakParticles(blockPos, blockType, meta);
        GameContext.Current.AudioManager.PlayBlockBreakSound(BlockRegistry.GetBlockBreakMaterial(blockType));

        var tool = GetHeldTool();
        bool tierMet = BlockRegistry.Get(blockType).CanHarvestWith(tool);

        if (tool != null && !GameContext.Current.IsCreative)
        {
            int slotIndex = PlayerInventory.HOTBAR_START + (GameContext.Current.Hotbar?.SelectedSlotIndex ?? 0);
            GameContext.Current.PlayerInventory?.DamageTool(slotIndex);
        }

        var drop = tierMet && OnBlockBroken == null ? BlockRegistry.GetDrop(blockType, meta, tool) : null;
        if (drop.HasValue)
        {
            DroppedItemEntity.SpawnEach(world, blockPos.ToVector3() + new Vector3(.5f), drop.Value, spread: 0.7f);
        }

        if (OnBlockBroken == null)
        {
            FallingBlockEntity.CollapseColumnAbove(world, blockPos);
        }

        world.SetChunkAsModified(blockPos.X, blockPos.Y, blockPos.Z);
    }

    /// <summary>One immediate left click (break) or right click (place or use) on the looked at block.</summary>
    /// <returns>True when the block itself used a right click (opened a furnace, flipped a lever), so the held item must not be used as well</returns>
    public bool HandleBlockInteraction(World world, bool breakBlock, bool placeBlock)
    {
        var hit = world.Raycast(Camera.Position, Camera.Front);
        if (hit.Type != RaycastHitType.Block)
            return false;

        var blockPos = hit.BlockPos;
        var placePos = hit.PlacePos;

        if (breakBlock)
        {
            var tempBlock = world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z);

            if (!BlockRegistry.IsBreakable(tempBlock))
                return false;

            BreakBlock(world, blockPos);
        }
        else if (placeBlock)
        {
            var hitBlock = world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z);

            // Sneaking skips use, so right clicking a container with a block places against it
            bool isContainer = !IsSneaking
                               && hitBlock is BlockType.WorkBench or BlockType.Furnace or BlockType.FurnaceLit
                                   or BlockType.Chest or BlockType.DoubleChest or BlockType.Dispenser;

            if (isContainer)
            {
                if (OnBlockUsed != null)
                {
                    OnBlockUsed(blockPos);
                    return true;
                }

                GameContext.Current.OpenContainer(hitBlock, blockPos);
                return true;
            }

            if (OnBlockUsed != null)
            {
                OnBlockUsed(blockPos);
                return true;
            }

            if (BlockRegistry.Get(hitBlock).OnRightClick(world, blockPos.X, blockPos.Y, blockPos.Z))
                return true;
            if (!placePos.HasValue || mSelectedBlock == BlockType.Air)
                return false;

            var request = new PlacementRequest()
            {
                Block = mSelectedBlock,
                Metadata = mSelectedMetadata,
                Front = Camera.Front,
                YawDegrees = Camera.Yaw,
                IsSneaking = IsSneaking,
                PlayerBox = GetBoundingBox(),
                // Connected, the server merges slabs/chests and owns falling blocks
                AllowCombine = OnBlockPlaced == null,
                SpawnFalling = OnBlockPlaced == null,
                OnPlaced = OnBlockPlaced,
            };

            if (BlockPlacer.TryPlace(world, blockPos, placePos, request))
            {
                ConsumeSelectedHotbarItem();
            }
        }

        return false;
    }

    private void ConsumeSelectedHotbarItem()
    {
        if (GameContext.Current.IsCreative)
            return;

        var inv = GameContext.Current.PlayerInventory;
        var hotbar = GameContext.Current.Hotbar;

        if (inv == null || hotbar == null)
            return;

        inv.ConsumeOne(PlayerInventory.HOTBAR_START + hotbar.SelectedSlotIndex);
        if (!hotbar.GetSelectedStack().HasValue)
            mSelectedBlock = BlockType.Air;
    }

    /// <summary>Right click with a held item: food heals directly, other items use Item.OnUse.</summary>
    public void UseHeldItem(World world, ItemType itemType)
    {
        var item = ItemRegistry.Get(itemType);

        if (item.IsFood)
        {
            if (Health >= MaxHealth)
                return;

            Health = Math.Min(Health + item.FoodRestore, MaxHealth);
            GameContext.Current.AudioManager.PlayMunchSound();
            if (GameContext.Current.IsCreative)
                return;

            var inv = GameContext.Current.PlayerInventory;
            var hotbar = GameContext.Current.Hotbar;

            if (inv == null || hotbar == null)
                return;

            int foodSlotIndex = PlayerInventory.HOTBAR_START + hotbar.SelectedSlotIndex;
            var foodStack = hotbar.GetSelectedStack();
            var foodReplacement = foodStack.HasValue ? item.ReplacementAfterUse(foodStack.Value) : null;
            if (foodReplacement.HasValue)
            {
                inv.SetSlot(foodSlotIndex, foodReplacement);
            }
            else
            {
                inv.ConsumeOne(foodSlotIndex);
            }

            return;
        }

        bool used;
        if (item.SkipBlockRaycast)
        {
            used = item.OnUse(world, Vector3i.Zero, null);
        }
        else
        {
            var hit = world.Raycast(Camera.Position, Camera.Front, includeFluids: true);
            if (hit.Type != RaycastHitType.Block)
                return;

            used = item.OnUse(world, hit.BlockPos, hit.PlacePos);
        }

        if (!used)
            return;

        if (GameContext.Current.IsCreative)
            return;

        var inv2 = GameContext.Current.PlayerInventory;
        var hotbar2 = GameContext.Current.Hotbar;
        if (inv2 == null || hotbar2 == null)
            return;

        int slotIndex = PlayerInventory.HOTBAR_START + hotbar2.SelectedSlotIndex;
        var stack = hotbar2.GetSelectedStack();
        var replacement = stack.HasValue ? item.ReplacementAfterUse(stack.Value) : null;

        if (replacement.HasValue)
        {
            inv2.SetSlot(slotIndex, replacement);
        }
        else if (item.IsTool || item.MaxDurability > 0)
        {
            inv2.DamageTool(slotIndex);
        }
        else
        {
            inv2.ConsumeOne(slotIndex);
        }
    }

    public BlockType SelectedBlock
    {
        get => mSelectedBlock;
        set => mSelectedBlock = value;
    }

    public byte SelectedMetadata
    {
        get => mSelectedMetadata;
        set => mSelectedMetadata = value;
    }

    private Item? GetHeldTool()
    {
        var stack = GameContext.Current.Hotbar?.GetSelectedStack();
        if (stack == null || stack.Value.IsBlock)
            return null;

        var item = ItemRegistry.Get(stack.Value.Item);
        return item.IsTool ? item : null;
    }

    public bool TryUseHeldItemOnEntity(World world, Entity target)
    {
        var stack = GameContext.Current.Hotbar?.GetSelectedStack();
        if (stack == null || stack.Value.IsBlock)
            return false;

        var item = ItemRegistry.Get(stack.Value.Item);
        if (!item.OnUseOnEntity(world, target))
            return false;

        if (GameContext.Current.IsCreative)
            return true;

        var hotbar = GameContext.Current.Hotbar!;
        var inv = GameContext.Current.PlayerInventory;
        var slotIndex = PlayerInventory.HOTBAR_START + hotbar.SelectedSlotIndex;

        var replacement = item.ReplacementAfterUse(stack.Value);
        if (replacement.HasValue)
        {
            inv!.SetSlot(slotIndex, replacement.Value);
        }
        else if (item.IsTool)
        {
            inv!.DamageTool(slotIndex);
        }
        else
        {
            inv!.ConsumeOne(slotIndex);
        }

        return true;
    }
}