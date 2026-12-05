
using DCI.BlockEntities;
using DCI.Items;
using DCI.Net;
using DCI.Terrain;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private readonly Dictionary<(int Dim, Vector3i Pos), (ItemStack? In, ItemStack? Fuel, ItemStack? Out, bool Lit)> mFurnaceState = new();

    private void TickFurnaces()
    {
        BlockEntityManager.TickFurnaces();

        if (mFurnaceState.Count > 0)
        {
            var live = BlockEntityManager.Furnaces.Select(f => f.Position).ToHashSet();

            foreach (var key in mFurnaceState.Keys.Where(k => k.Dim == mActive.Id && !live.Contains(k.Pos)).ToList())
            {
                mFurnaceState.Remove(key);
            }
        }

        foreach (var furnace in BlockEntityManager.Furnaces)
        {
            var now = (In: furnace.InputSlot, Fuel: furnace.FuelSlot, Out: furnace.OutputSlot, Lit: furnace.IsLit);
            var key = (mActive.Id, furnace.Position);
            mFurnaceState.TryGetValue(key, out var before);
            mFurnaceState[key] = now;

            if (!SameStack(before.In, now.In) ||
                !SameStack(before.Fuel, now.Fuel) ||
                !SameStack(before.Out, now.Out))
            {
                foreach (var session in FurnaceWindowsAt(furnace.Position))
                {
                    SendSnapshot(session);
                }
            }
        }

        // The meters move every tick while lit, so they go out every tick a furnace window is open
        foreach (var session in mWindows.Values)
        {
            if (session.Kind != WindowKind.Furnace || session.Viewer.Dim != mActive.Id)
                continue;

            var furnace = BlockEntityManager.GetOrCreateFurnace(session.BlockPosition);

            SendBar(session, ClientWindows.BAR_COOK, furnace.SmeltProgress);
            SendBar(session, ClientWindows.BAR_BURN, furnace.BurnTimeRemaining);
            SendBar(session, ClientWindows.BAR_BURN_MAX, furnace.CurrentFuelMax);
        }
    }

    private IEnumerable<WindowSession> FurnaceWindowsAt(Vector3i pos) =>
        mWindows.Values.Where(s => s.Kind == WindowKind.Furnace && s.BlockPosition == pos && s.Viewer.Dim == mActive.Id);

    private void SendBar(WindowSession session, short bar, int value) =>
        SendTo(session.Viewer, PacketId.UpdateProgressBar, w =>
        {
            w.WriteByte(session.Id);
            w.WriteShort(bar);
            w.WriteShort((short)Math.Clamp(value, 0, short.MaxValue));
        });

    /// <summary>ItemStack equality deliberately ignores count, which is exactly the change we're watching for.</summary>
    private static bool SameStack(ItemStack? a, ItemStack? b) =>
        (a, b) switch
        {
            (null, null) => true,
            ({ } x, { } y) => x == y && x.Count == y.Count,
            _ => false,
        };
}
