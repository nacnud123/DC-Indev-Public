using DCI.Items;
using DCI.Terrain.Blocks;

namespace DCI.Rendering;

/// <summary>Draws an ItemMesh in a hand: players, the skeleton's bow and the zombie pigman's sword.</summary>
public static class HeldItemRenderer
{
    private static readonly Dictionary<(bool isBlock, int id, byte metadata), IRenderHandle?> sMeshes = new();

    /// <summary>Thick item meshes are built from the atlas alpha, so a texture pack change rebuilds them</summary>
    public static void Clear()
    {
        foreach (var mesh in sMeshes.Values)
        {
            mesh?.Dispose();
        }
        sMeshes.Clear();
    }

    /// <summary>Transform takes the mesh's 0 to 1 box (sprites: 0 to 1 in X and Y, centred on Z) to clip space.</summary>
    public static void Draw(ItemStack stack, Matrix4x4 transform)
    {
        var mesh = MeshFor(stack);
        if (mesh == null)
            return;

        var backend = RenderBackend.Current;
        bool useItemAtlas = !stack.IsBlock || BlockRegistry.Get(stack.Block).UsesItemAtlas;
        var atlas = useItemAtlas ? backend.ItemAtlas : backend.WorldAtlas;

        // The thick sprite's sides aren't reliably wound outward, so it stays double sided
        backend.SetVector3("uTint", stack.IconTint);
        backend.DrawMesh(mesh, atlas, transform, doubleSided: !ItemMesh.IsCube(stack));
        backend.SetVector3("uTint", Vector3.One);
    }

    private static IRenderHandle? MeshFor(ItemStack stack)
    {
        // Metadata too: a spruce log and an oak log are different meshes
        var key = (stack.IsBlock, stack.IsBlock ? (int)stack.Block : (int)stack.Item, stack.IsBlock ? stack.Metadata : (byte)0);

        if (sMeshes.TryGetValue(key, out var cached))
            return cached;

        var vertices = ItemMesh.Build(stack);
        var mesh = RenderBackend.Current.CreateMesh(vertices, vertices.Length / ItemMesh.VERTEX_STRIDE);

        sMeshes[key] = mesh;
        return mesh;
    }
}
