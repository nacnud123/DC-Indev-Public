using DCI.Terrain;

namespace DCI.BlockEntities;

/// <summary>Common contract so <see cref="BlockEntityManager"/> can store block entities polymorphically.</summary>
public interface IBlockEntity
{
    public Vector3i Position { get; set; }

    public void DropContents(World world);
}
