using DCI.GameEntity;
using DCI.Items;
using DCI.Terrain;

namespace DCI.Saving;

/// <summary>Converts entities to and from SavedEntity; a new saved entity needs one row in Kinds, and WriteSave/ReadSave for extra state.</summary>
public static class WorldEntitySerializer
{
    /// <summary>Save name, class, and how to build one from its save (null skips it)</summary>
    private static readonly (string Name, Type Type, Func<Vector3, SavedEntity, Entity?> Create)[] Kinds =
    [
        ("Pig", typeof(Pig), (p, _) => new Pig(p)),
        ("Sheep", typeof(Sheep), (p, _) => new Sheep(p)),
        ("Cow", typeof(Cow), (p, _) => new Cow(p)),
        ("Chicken", typeof(Chicken), (p, _) => new Chicken(p)),
        ("Squid", typeof(Squid), (p, _) => new Squid(p)),
        ("Wolf", typeof(Wolf), (p, _) => new Wolf(p)),
        ("Zombie", typeof(Zombie), (p, _) => new Zombie(p)),
        ("Skeleton", typeof(Skeleton), (p, _) => new Skeleton(p)),
        ("Stalker", typeof(Stalker), (p, _) => new Stalker(p)),
        ("Spider", typeof(Spider), (p, _) => new Spider(p)),
        ("Slime", typeof(Slime), (p, se) => new Slime(p, Math.Max(1, se.SlimeSize))),
        ("Ghast", typeof(Ghast), (p, _) => new Ghast(p)),
        ("ZombiePigman", typeof(ZombiePigman), (p, _) => new ZombiePigman(p)),
        ("Minecart", typeof(MinecartEntity), (p, se) => new MinecartEntity(p, (MinecartEntity.CartKind)se.CartKind)),
        ("Boat", typeof(BoatEntity), (p, _) => new BoatEntity(p)),
        ("DroppedItem", typeof(DroppedItemEntity), (p, se) => se.Stack != null ? new DroppedItemEntity(p, se.Stack.ToItemStack()) : null),
    ];

    private static readonly Dictionary<Type, string> sNameOf = Kinds.ToDictionary(k => k.Type, k => k.Name);
    private static readonly Dictionary<string, Func<Vector3, SavedEntity, Entity?>> sCreate = Kinds.ToDictionary(k => k.Name, k => k.Create);

    public static List<SavedEntity> Save(IEnumerable<Entity> entities)
    {
        var list = new List<SavedEntity>();
        foreach (var entity in entities)
        {
            if (!entity.IsAlive || !sNameOf.TryGetValue(entity.GetType(), out var name))
                continue;

            var saved = new SavedEntity()
            {
                Type = name,
                X = entity.Position.X,
                Y = entity.Position.Y,
                Z = entity.Position.Z,
                Yaw = entity.Yaw,
                Health = entity.Health,
            };
            entity.WriteSave(saved);
            list.Add(saved);
        }

        return list;
    }

    /// <summary>Unknown names are skipped; health 0 (older saves of items) keeps the default</summary>
    public static void Load(List<SavedEntity> saved, World world)
    {
        foreach (var se in saved)
        {
            if (!sCreate.TryGetValue(se.Type, out var create) || create(new Vector3(se.X, se.Y, se.Z), se) is not { } entity)
                continue;

            entity.Yaw = se.Yaw;
            if (se.Health > 0)
                entity.Health = se.Health;
            entity.ReadSave(se);
            world.AddEntity(entity);
        }
    }

    public static List<SavedPainting> SavePaintings(IEnumerable<Entity> entities) =>
        entities.OfType<PaintingEntity>()
            .Select(p => new SavedPainting()
            {
                AnchorX = p.AnchorPos.X,
                AnchorY = p.AnchorPos.Y,
                AnchorZ = p.AnchorPos.Z,
                Facing = p.Facing,
                ArtName = p.Art.Name,
            })
            .ToList();

    public static void LoadPaintings(List<SavedPainting> saved, World world)
    {
        foreach (var sp in saved)
        {
            var art = PaintingRegistry.GetByName(sp.ArtName);
            world.AddEntity(new PaintingEntity(new Vector3i(sp.AnchorX, sp.AnchorY, sp.AnchorZ), sp.Facing, art));
        }
    }
}
