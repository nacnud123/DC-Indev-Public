using DCI.GameEntity;
using DCI.Items;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.Rendering;

/// <summary>Draws a player from its own part meshes, posed via a Pose struct.</summary>
public static class PlayerModel
{
    internal const string BODY_MODEL = "Resources/Entities/Player/PlayerBody/PlayerBody.obj";
    private const string BODY_TEXTURE = "Resources/Entities/Player/PlayerBody/PlayerBody.png";
    internal const string HEAD_MODEL = "Resources/Entities/Player/PlayerHead/PlayerHead.obj";
    private const string HEAD_TEXTURE = "Resources/Entities/Player/PlayerHead/Head.png";
    internal const string LEG_MODEL = "Resources/Entities/Player/PlayerLeg/PlayerLeg.obj";
    private const string LEG_TEXTURE = "Resources/Entities/Player/PlayerLeg/Leg.png";
    internal const string ARM_MODEL = "Resources/Entities/Player/PlayerArm/PlayerArm.obj";
    private const string ARM_TEXTURE = "Resources/Entities/Player/PlayerArm/Arm.png";


    private static readonly Vector3 BodyOffset = new(-0.06f, 0.188f, 0f);
    private static readonly Vector3 HeadOffset = new(-0.019f, 0.375f, 0f);
    private static readonly Vector3 LeftLegOff = new(-0.06f, 0f, 0f);
    private static readonly Vector3 RightLegOff = new(-0.06f, 0f, -0.061f);
    private static readonly Vector3 LimbPivot = new(0f, 0.1875f, 0f);

    private static readonly Vector3 NeckPivot = new(-0.029f, 0.375f, 0f);
    private const float BODY_LENGTH = 0.1875f;

    public const float MODEL_SCALE = 4f;
    private const float SLEEP_LIFT = 0.25f;

    private const float MAX_LIMB_SWING = MathF.PI / 4f;

    private const float SNEAK_BODY_PITCH = 0.5f;

    private const float SNEAK_Y_OFFSET = -0.08f;

    private const float SWING_LIFT = 1.9f;
    private const float SWING_SWEEP = 0.5f;
    private const float SWING_TWIST = 0.3f;

    private const float SIT_LEG_ANGLE = 1.4f;
    private const float SIT_LEG_SPLAY = 0.15f;
    private const float SIT_ARM_ANGLE = 0.6f;

    private static readonly Vector3 LeftArmOff = new(-0.06f, 0.18f, -0.125f);
    private static readonly Vector3 RightArmOff = new(-0.06f, 0.18f, 0.06f);

    private static readonly Vector3 RightArmOffHeld = new(-0.06f, 0.16f, 0.06f);

    private const float ARM_ANGLE = 0f;

    private const float HELD_ITEM_ARM_ANGLE = 0.4363f;

    private const float HELD_ITEM_SIZE = 0.506f;

    private const float HELD_ITEM_YAW = 0f;

    private static readonly Vector3 HeldItemOffset = new(0.075f, 0.085f, 0.025f);

    private static IRenderHandle? sBody, sHead, sLeg, sArm;

    private enum Part
    {
        Head,
        Body,
        Arm,
        Leg
    }

    private const float PIXEL = 1f / 64f;

    /// <summary>Everything needed to pose one player this frame.</summary>
    public struct Pose
    {
        public Vector3 Position;
        public float BodyYaw;
        public float HeadYaw;
        public float HeadPitch;
        public float WalkPhase;
        public float LimbSwing;
        public float ArmSwing;
        public bool IsSneaking;
        public bool IsRiding;
        public bool IsSleeping;
        public ItemStack? HeldItem;

        public ArmorTier? Helmet;
        public ArmorTier? Chestplate;
        public ArmorTier? Leggings;
        public ArmorTier? Boots;

        public bool HasPumpkinHead;

        public int StuckArrows;
        public int ArrowSeed;

        public void ArmorFrom(PlayerInventory? inv)
        {
            Helmet = TierIn(inv, ArmorSlot.Head);
            HasPumpkinHead = inv?.GetArmorSlot(ArmorSlot.Head) is { IsBlock: true, Block: BlockType.Pumpkin };
            Chestplate = TierIn(inv, ArmorSlot.Chest);
            Leggings = TierIn(inv, ArmorSlot.Legs);
            Boots = TierIn(inv, ArmorSlot.Feet);
        }

        private static ArmorTier? TierIn(PlayerInventory? inv, ArmorSlot slot) =>
            inv?.GetArmorSlot(slot) is { IsBlock: false } stack ? ItemRegistry.Get(stack.Item).ArmorTier : null;
    }

    private static readonly (Vector3 Min, Vector3 Max)[] PartBounds =
    [
        (new(-0.0625f, 0f, -0.0625f), new(0.0625f, 0.125f, 0.0625f)), // Head:  8 x 8 x 8 px
        (new(0f, 0f, -0.0625f), new(0.0625f, 0.1875f, 0.0625f)), // Body:  4 x 12 x 8 px
        (new(0f, 0f, 0f), new(0.0625f, 0.1875f, 0.0625f)), // Arm:   4 x 12 x 4 px
        (new(0f, 0f, 0f), new(0.0625f, 0.1875f, 0.0625f)), // Leg:   4 x 12 x 4 px
    ];

    public static void EnsureLoaded()
    {
        if (sBody != null)
            return;

        sBody = RenderBackend.Current.LoadModel(BODY_MODEL, BODY_TEXTURE);
        sHead = RenderBackend.Current.LoadModel(HEAD_MODEL, HEAD_TEXTURE);
        sLeg = RenderBackend.Current.LoadModel(LEG_MODEL, LEG_TEXTURE);
        sArm = RenderBackend.Current.LoadModel(ARM_MODEL, ARM_TEXTURE);
    }

    public static void DrawPreview(in Pose pose, Matrix4x4 view, Matrix4x4 projection)
    {
        var (dir, ambient, sun) = (Entity.LightDir, Entity.AmbientStrength, Entity.SunlightLevel);

        Entity.LightDir = Vector3.Normalize(new Vector3(-0.3f, -0.6f, -0.75f));
        Entity.AmbientStrength = 0.55f;
        Entity.SunlightLevel = 1f;

        RenderBackend.Current.BeginEntity(0f, 1f, 0f);
        Draw(pose, view, projection);

        (Entity.LightDir, Entity.AmbientStrength, Entity.SunlightLevel) = (dir, ambient, sun);
    }

    public static void Draw(in Pose pose, Matrix4x4 view, Matrix4x4 projection)
    {
        EnsureLoaded();

        bool sitting = pose.IsRiding;
        bool sneaking = pose.IsSneaking && !sitting && !pose.IsSleeping;

        // Face (+X) up, head along -X, raised onto the mattress
        var lie = pose.IsSleeping
            ? Matrix4x4.CreateRotationZ(MathF.PI / 2f) * Matrix4x4.CreateTranslation(0f, SLEEP_LIFT, 0f)
            : Matrix4x4.Identity;

        float yOffset = sneaking ? SNEAK_Y_OFFSET : 0f;
        var entityBase = Matrix4x4.CreateScale(MODEL_SCALE)
                         * lie
                         * Matrix4x4.CreateRotationY(pose.BodyYaw)
                         * Matrix4x4.CreateTranslation(pose.Position + new Vector3(0f, yOffset, 0f));
        var toClip = entityBase * view * projection;

        // Snaps out fast and eases back
        float swing = pose.ArmSwing > 0f ? MathF.Sin(MathF.Sqrt(pose.ArmSwing) * MathF.PI) : 0f;
        float lean = sneaking ? SNEAK_BODY_PITCH : 0f;

        // The face is +X, so leaning forward is about Z and twisting into a swing about Y
        var torso = Matrix4x4.CreateTranslation(-NeckPivot)
                    * Matrix4x4.CreateRotationY(swing * SWING_TWIST)
                    * Matrix4x4.CreateRotationZ(-lean)
                    * Matrix4x4.CreateTranslation(NeckPivot);

        var bodyLocal = Matrix4x4.CreateTranslation(BodyOffset) * torso;
        DrawPart(Part.Body, sBody, bodyLocal, toClip, pose);

        // Follows the neck's position but not its tilt, so a crouch doesn't make it stare at the floor; yaw is relative to the body
        var neck = Vector3.Transform(HeadOffset, torso);
        var headRot = Matrix4x4.CreateRotationZ(pose.HeadPitch)
                      * Matrix4x4.CreateRotationY(pose.HeadYaw - pose.BodyYaw);
        var headLocal = headRot * Matrix4x4.CreateTranslation(neck);
        DrawPart(Part.Head, sHead, headLocal, toClip, pose);

        float walk = sitting ? 0f : pose.LimbSwing;

        // The leaning torso swings the hips back, so the legs go with them
        var hips = Matrix4x4.CreateTranslation(-MathF.Sin(lean) * BODY_LENGTH, 0f, 0f);

        Matrix4x4 leftLeg, rightLeg;
        if (sitting)
        {
            leftLeg = DrawLimb(Part.Leg, sLeg, Matrix4x4.CreateRotationZ(SIT_LEG_ANGLE) * Matrix4x4.CreateRotationY(-SIT_LEG_SPLAY),
                LeftLegOff, hips, toClip, pose);
            rightLeg = DrawLimb(Part.Leg, sLeg, Matrix4x4.CreateRotationZ(SIT_LEG_ANGLE) * Matrix4x4.CreateRotationY(SIT_LEG_SPLAY),
                RightLegOff, hips, toClip, pose);
        }
        else
        {
            float legA = MathF.Sin(pose.WalkPhase) * MAX_LIMB_SWING * walk;
            float legB = MathF.Sin(pose.WalkPhase + MathF.PI) * MAX_LIMB_SWING * walk;
            leftLeg = DrawLimb(Part.Leg, sLeg, Matrix4x4.CreateRotationZ(legA), LeftLegOff, hips, toClip, pose);
            rightLeg = DrawLimb(Part.Leg, sLeg, Matrix4x4.CreateRotationZ(legB), RightLegOff, hips, toClip, pose);
        }

        float armRest = sitting ? SIT_ARM_ANGLE : ARM_ANGLE;
        float armA = armRest + MathF.Sin(pose.WalkPhase + MathF.PI) * MAX_LIMB_SWING * walk;

        float armBRest = pose.HeldItem.HasValue ? MathF.Max(armRest, HELD_ITEM_ARM_ANGLE) : armRest;
        var armBRot = Matrix4x4.CreateRotationZ(armBRest + MathF.Sin(pose.WalkPhase) * MAX_LIMB_SWING * walk);

        // A chop: up and forward, then across toward the other hip
        if (pose.ArmSwing > 0f)
            armBRot = Matrix4x4.CreateRotationZ(armBRest + swing * SWING_LIFT)
                      * Matrix4x4.CreateRotationY(MathF.Sin(pose.ArmSwing * MathF.PI) * SWING_SWEEP);

        var rightArmOff = pose.HeldItem.HasValue ? RightArmOffHeld : RightArmOff;

        var leftArm = DrawLimb(Part.Arm, sArm, Matrix4x4.CreateRotationZ(armA), LeftArmOff, torso, toClip, pose);
        var rightArm = DrawLimb(Part.Arm, sArm, armBRot, rightArmOff, torso, toClip, pose);

        if (pose.HeldItem.HasValue)
        {
            DrawHeldItem(pose.HeldItem.Value, rightArm, Matrix4x4.CreateRotationZ(armBRest), toClip);
        }

        if (pose.StuckArrows > 0)
        {
            DrawStuckArrows(pose, toClip, stackalloc Matrix4x4[] { headLocal, bodyLocal, leftArm, rightArm, leftLeg, rightLeg });
        }
    }

    private static readonly Part[] StuckArrowParts = [Part.Head, Part.Body, Part.Arm, Part.Arm, Part.Leg, Part.Leg];

    private static void DrawStuckArrows(in Pose pose, Matrix4x4 toClip, ReadOnlySpan<Matrix4x4> partLocals)
    {
        uint state = (uint)pose.ArrowSeed * 0x9E3779B9u ^ 0x6D2B79F5u;
        if (state == 0)
        {
            state = 1;
        }

        for (int i = 0; i < pose.StuckArrows; i++)
        {
            int index = Math.Min((int)(NextFloat(ref state) * StuckArrowParts.Length), StuckArrowParts.Length - 1);
            var (min, max) = PartBounds[(int)StuckArrowParts[index]];

            var t = new Vector3(NextFloat(ref state), NextFloat(ref state), NextFloat(ref state));
            var point = min + (max - min) * t;
            var inward = Vector3.One - 2f * t;

            ArrowEntity.DrawStuck(point, inward, MODEL_SCALE, partLocals[index] * toClip);
        }
    }

    private static float NextFloat(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state >> 8) * (1f / 16777216f);
    }

    private static void DrawHeldItem(ItemStack stack, Matrix4x4 arm, Matrix4x4 restRotation, Matrix4x4 toClip)
    {
        var armRotation = arm with { Translation = Vector3.Zero };
        Matrix4x4.Invert(restRotation, out var restInverse);
        var turn = restInverse * armRotation;

        // The arm's own origin is the hand end
        var handPos = Vector3.Transform(Vector3.Zero, arm) + Vector3.TransformNormal(HeldItemOffset, turn);

        bool isCube = ItemMesh.IsCube(stack);

        // ItemMesh shapes span 0 to 1 from their corner
        var centre = Matrix4x4.CreateTranslation(-0.5f, -0.5f, isCube ? -0.5f : 0f);
        var orient = Matrix4x4.CreateRotationY(HELD_ITEM_YAW);

        var transform = centre
                        * Matrix4x4.CreateScale(HELD_ITEM_SIZE / MODEL_SCALE)
                        * orient
                        * turn
                        * Matrix4x4.CreateTranslation(handPos) * toClip;

        HeldItemRenderer.Draw(stack, transform);
    }

    private static Matrix4x4 DrawLimb(Part part, IRenderHandle? model, Matrix4x4 localRot, Vector3 offset,
        Matrix4x4 parent, Matrix4x4 toClip, in Pose pose)
    {
        var local = Matrix4x4.CreateTranslation(-LimbPivot) * localRot
                    * Matrix4x4.CreateTranslation(LimbPivot + offset) * parent;
        DrawPart(part, model, local, toClip, pose);
        return local;
    }

    private static void Draw(IRenderHandle? model, Matrix4x4 mvp)
    {
        if (model != null)
        {
            RenderBackend.Current.DrawModel(model, mvp);
        }
    }

    private static Matrix4x4 Inflate(Part part, float pixels)
    {
        var (min, max) = PartBounds[(int)part];
        var size = max - min;
        var center = (min + max) * .5f;
        var scale = (size + new Vector3(2f * pixels * PIXEL)) / size;

        return Matrix4x4.CreateTranslation(-center) * Matrix4x4.CreateScale(scale) *
               Matrix4x4.CreateTranslation(center);
    }

    private static void DrawPart(Part part, IRenderHandle? mesh, Matrix4x4 local, Matrix4x4 entityToClip, in Pose pose)
    {
        var toClip = local * entityToClip;
        Draw(mesh, toClip);

        switch (part)
        {
            case Part.Head:
                DrawLayer(part, pose.Helmet, ArmorModels.Piece.Helmet, toClip);
                if (pose.HasPumpkinHead)
                {
                    DrawPumpkinHead(toClip);
                }
                break;
            case Part.Body:
                DrawLayer(part, pose.Leggings, ArmorModels.Piece.Waist, toClip); // Inner, .5px
                DrawLayer(part, pose.Chestplate, ArmorModels.Piece.Chestplate, toClip); // Outer, 1 px
                break;
            case Part.Arm:
                DrawLayer(part, pose.Chestplate, ArmorModels.Piece.Sleeve, toClip);
                break;
            case Part.Leg:
                DrawLayer(part, pose.Leggings, ArmorModels.Piece.Leggings, toClip); // Inner, .5px

                DrawLayer(part, pose.Boots, ArmorModels.Piece.Boots, toClip); // Outer, 1px

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(part), part, null);
        }
    }

    private static readonly ItemStack PumpkinStack = ItemStack.FromBlock(BlockType.Pumpkin);

    private static void DrawPumpkinHead(Matrix4x4 headToClip)
    {
        var (min, max) = PartBounds[(int)Part.Head];
        float size = max.X - min.X + 2f * ArmorModels.InflatePixels(ArmorModels.Piece.Helmet) * PIXEL;

        // The cube spans 0 to 1 with its front on +Z, and the head faces +X
        var transform = Matrix4x4.CreateTranslation(-0.5f, -0.5f, -0.5f)
                        * Matrix4x4.CreateRotationY(MathF.PI / 2f)
                        * Matrix4x4.CreateScale(size)
                        * Matrix4x4.CreateTranslation((min + max) * 0.5f)
                        * headToClip;

        HeldItemRenderer.Draw(PumpkinStack, transform);
    }

    private static void DrawLayer(Part part, ArmorTier? tier, ArmorModels.Piece piece, Matrix4x4 partToClip)
    {
        if (tier is not { } t || ArmorModels.Get(t, piece) is not { } layer)
            return;

        Draw(layer, Inflate(part, ArmorModels.InflatePixels(piece)) * partToClip);
    }
}