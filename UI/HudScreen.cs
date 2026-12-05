using System.Numerics;
using ImGuiNET;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.UI;

/// <summary>HUD: health, armour and air bubbles drawn above the hotbar.</summary>
public class HudScreen
{
    private const int   ICON_COUNT = 10;
    private static float ICON_DRAW  => 18f * UIHelper.UI_SCALE;
    private static float ICON_STEP  => ICON_DRAW - 1f * UIHelper.UI_SCALE;
    private static float ROW_GAP    => 2f  * UIHelper.UI_SCALE;

    /// <summary>Icons.png tiles (x, y): row 0 health empty, full, half; row 1 armour empty, full, half; row 2 air bubble, popped bubble</summary>
    private static readonly TextureCoords UvHealthEmpty  = UvHelper.FromTileCoords(0, 0);
    private static readonly TextureCoords UvHealthFull   = UvHelper.FromTileCoords(1, 0);
    private static readonly TextureCoords UvHealthHalf   = UvHelper.FromTileCoords(2, 0);
    private static readonly TextureCoords UvArmorEmpty   = UvHelper.FromTileCoords(0, 1);
    private static readonly TextureCoords UvArmorFull    = UvHelper.FromTileCoords(1, 1);
    private static readonly TextureCoords UvArmorHalf    = UvHelper.FromTileCoords(2, 1);
    private static readonly TextureCoords UvBubbleFull   = UvHelper.FromTileCoords(0, 2);
    private static readonly TextureCoords UvBubblePopped = UvHelper.FromTileCoords(1, 2);

    private readonly Texture mIconsTexture;

    private const float FLASH_SECONDS = 0.45f;
    private const float PICKUP_SECONDS = 3f;
    private const int PICKUP_MAX_LINES = 5;

    private const int LOW_HEALTH = 4;
    private const float HEART_SHAKE_STEP = 1f / 20f;
    private static float HEART_SHAKE_PX => 2f * UIHelper.UI_SCALE;

    private int mLastHealth = -1;
    private float mFlashTimer;
    private readonly float[] mHeartShake = new float[ICON_COUNT];
    private float mHeartShakeTimer;
    private readonly Random mShakeRandom = new();
    private readonly List<PickupLine> mPickups = new();

    private const float SONG_SECONDS = 4f;
    private const float SONG_FADE = 1f;

    private const float SONG_HUE_SPEED = 0.5f;
    private const float SONG_HUE_PER_CHAR = 0.06f;

    private string mSongText = "";
    private float mSongTimer;
    private float mSongHue;

    private class PickupLine
    {
        public string Name = "";
        public int Count;
        public float Timer;
    }
    

    private readonly Game mGame;

    public HudScreen(Game game, Texture iconsTexture)
    {
        mGame = game;
        mIconsTexture = iconsTexture;
        PickupNotifier.ItemCollected += OnItemCollected;
    }

    private void OnItemCollected(ItemStack stack)
    {
        string name = stack.IsBlock ? BlockRegistry.GetName(stack.Block, stack.Metadata) : ItemRegistry.GetName(stack.Item);
        var existing = mPickups.Find(p => p.Name == name);

        if (existing != null)
        {
            existing.Count += stack.Count;
            existing.Timer = PICKUP_SECONDS;
            return;
        }

        mPickups.Insert(0, new PickupLine() { Name = name, Count = stack.Count, Timer = PICKUP_SECONDS });

        if (mPickups.Count > PICKUP_MAX_LINES)
        {
            mPickups.RemoveAt(mPickups.Count - 1);
        }
    }

    public void ShowNowPlaying(int trackId)
    {
        string song = trackId switch
        {
            1 => "cruise - SpringySpringo",
            2 => "rain - SpringySpringo",
            _ => "",
        };

        if (song.Length == 0)
            return;

        mSongText = $"Now playing: {song}";
        mSongTimer = SONG_SECONDS;
    }

    public void Render(float hotbarX, float hotbarY, float hotbarWidth)
    {
        var player = mGame.GetPlayer;
        var inv    = mGame.PlayerInventory;
        if (player == null || inv == null) return;

        var drawList = ImGui.GetBackgroundDrawList();
        float dt = ImGui.GetIO().DeltaTime;

        DrawDamageFlash(drawList, player, dt);

        float rowWidth   = (ICON_COUNT - 1) * ICON_STEP + ICON_DRAW;
        float healthX    = hotbarX;
        float armorX     = hotbarX + hotbarWidth - rowWidth;
        float statusRowY = hotbarY - ICON_DRAW - ROW_GAP;

        DrawHealthRow(drawList, healthX, statusRowY, player, dt);
        if (HasAnyArmor(inv))
        {
            DrawArmorRow(drawList, armorX, statusRowY, inv);
        }

        // The song line sits above whichever row is topmost
        float topRowY = statusRowY;
        if (player.IsUnderWater)
        {
            float bubbleY = statusRowY - ICON_DRAW - ROW_GAP;
            DrawBubbleRow(drawList, healthX, bubbleY, player);
            topRowY = bubbleY;
        }

        DrawPickupFeed(drawList, hotbarY, hotbarX + hotbarWidth, dt);
        DrawCurrentSong(drawList, hotbarX + hotbarWidth * 0.5f, topRowY, dt);
    }

    private void DrawDamageFlash(ImDrawListPtr drawList, Player player, float dt)
    {
        int hp = player.Health;

        // A respawn/first frame reads as a jump in health, not damage
        if (mLastHealth >= 0 && hp < mLastHealth && hp > 0)
            mFlashTimer = FLASH_SECONDS;

        mLastHealth = hp;
        mFlashTimer = MathF.Max(0f, mFlashTimer - dt);

        if (mFlashTimer <= 0f)
            return;

        float alpha = 0.35f * mFlashTimer / FLASH_SECONDS;
        var size = ImGui.GetIO().DisplaySize;
        drawList.AddRectFilled(Vector2.Zero, size, ImGui.ColorConvertFloat4ToU32(new Vector4(0.8f, 0f, 0f, alpha)));
    }

    private void DrawPickupFeed(ImDrawListPtr drawList, float hotbarY, float rightEdge, float dt)
    {
        float lineH = ImGui.GetTextLineHeight() + 4f * UIHelper.UI_SCALE;
        float y = hotbarY - lineH * 2f;

        for (int i = mPickups.Count - 1; i >= 0; i--)
        {
            mPickups[i].Timer -= dt;

            if (mPickups[i].Timer <= 0f)
            {
                mPickups.RemoveAt(i);
            }
        }

        foreach (var line in mPickups)
        {
            string text = $"+{line.Count} {line.Name}";
            float alpha = Math.Clamp(line.Timer / 0.5f, 0f, 1f);
            var size = ImGui.CalcTextSize(text);
            var pos = new Vector2(rightEdge - size.X, y);

            drawList.AddText(pos + Vector2.One, ImGui.ColorConvertFloat4ToU32(new Vector4(0f, 0f, 0f, 0.75f * alpha)), text);
            drawList.AddText(pos, ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, alpha)), text);
            y -= lineH;
        }
    }

    private void DrawCurrentSong(ImDrawListPtr drawList, float centerX, float aboveY, float dt)
    {
        if (mSongTimer <= 0f)
            return;

        mSongTimer -= dt;
        mSongHue = (mSongHue + SONG_HUE_SPEED * dt) % 1f;

        float alpha = Math.Clamp(mSongTimer / SONG_FADE, 0f, 1f);
        var size = ImGui.CalcTextSize(mSongText);
        var pos = new Vector2(centerX - size.X * 0.5f, aboveY - size.Y - 6f * UIHelper.UI_SCALE);
        uint shadow = ImGui.ColorConvertFloat4ToU32(new Vector4(0f, 0f, 0f, 0.75f * alpha));

        for (int i = 0; i < mSongText.Length; i++)
        {
            string letter = mSongText[i].ToString();
            float hue = (mSongHue + i * SONG_HUE_PER_CHAR) % 1f;
            ImGui.ColorConvertHSVtoRGB(hue, 0.8f, 1f, out float r, out float g, out float b);

            drawList.AddText(pos + Vector2.One, shadow, letter);
            drawList.AddText(pos, ImGui.ColorConvertFloat4ToU32(new Vector4(r, g, b, alpha)), letter);
            pos.X += ImGui.CalcTextSize(letter).X;
        }
    }

    private void DrawHealthRow(ImDrawListPtr drawList, float x, float y, Player player, float dt)
    {
        int hp = Math.Clamp(player.Health, 0, player.MaxHealth);
        bool shaking = hp <= LOW_HEALTH && hp > 0;

        mHeartShakeTimer -= dt;
        if (mHeartShakeTimer <= 0f)
        {
            mHeartShakeTimer = HEART_SHAKE_STEP;
            for (int i = 0; i < ICON_COUNT; i++)
            {
                mHeartShake[i] = shaking ? -mShakeRandom.Next(2) * HEART_SHAKE_PX : 0f;
            }
        }

        for (int i = 0; i < ICON_COUNT; i++)
        {
            int hpThisIcon = hp - i * 2;
            var uv = hpThisIcon <= 0 ? UvHealthEmpty
                   : hpThisIcon == 1 ? UvHealthHalf
                                     : UvHealthFull;
            DrawIcon(drawList, x + i * ICON_STEP, y + (shaking ? mHeartShake[i] : 0f), uv);
        }
    }

    private static readonly int[] SlotProtection = { 3, 8, 6, 3 };

    private void DrawArmorRow(ImDrawListPtr drawList, float x, float y, PlayerInventory inv)
    {
        int totalProtection = 0;
        int totalDur        = 0;
        int totalMax        = 0;

        for (int s = 0; s < 4; s++)
        {
            var slot = inv.GetArmorSlot((ArmorSlot)s);
            if (slot is not { IsBlock: false })
                continue;

            var def = ItemRegistry.Get(slot.Value.Item);
            if (def.MaxDurability <= 0)
                continue;

            totalProtection += SlotProtection[s];
            totalDur        += slot.Value.Durability;
            totalMax        += def.MaxDurability;
        }

        if (totalMax == 0) return;

        float durFrac   = (float)totalDur / totalMax;
        float armorValue = totalProtection > 1
            ? (totalProtection - 1) * durFrac + 1
            : totalProtection * durFrac;

        int armorInt = (int)Math.Round(armorValue);

        for (int i = 0; i < ICON_COUNT; i++)
        {
            int threshold = i * 2 + 1;
            var uv = threshold < armorInt  ? UvArmorFull
                   : threshold == armorInt ? UvArmorHalf
                                           : UvArmorEmpty;
            DrawIcon(drawList, x + (ICON_COUNT - 1 - i) * ICON_STEP, y, uv);
        }
    }

    private void DrawBubbleRow(ImDrawListPtr drawList, float x, float y, Player player)
    {
        float frac      = Math.Clamp(player.BreathFraction, 0f, 1f);
        int   fullCount = (int)Math.Ceiling(frac * ICON_COUNT);

        for (int i = 0; i < ICON_COUNT; i++)
        {
            var uv = i < fullCount ? UvBubbleFull : UvBubblePopped;
            DrawIcon(drawList, x + i * ICON_STEP, y, uv);
        }
    }

    private void DrawIcon(ImDrawListPtr drawList, float x, float y, TextureCoords uv)
    {
        var min = new Vector2(x, y);
        var max = new Vector2(x + ICON_DRAW, y + ICON_DRAW);
        drawList.AddImage(
            new IntPtr(mIconsTexture.Handle),
            min, max,
            new Vector2(uv.TopLeft.X,     uv.BottomRight.Y),
            new Vector2(uv.BottomRight.X, uv.TopLeft.Y));
    }

    private bool HasAnyArmor(PlayerInventory inv)
    {
        for (int s = 0; s < 4; s++)
        {
            if (inv.GetArmorSlot((ArmorSlot)s).HasValue)
                return true;
        }
        return false;
    }
}
