using DCI.Terrain;

namespace DCI.BlockEntities;

public class SignData : IBlockEntity
{
    public Vector3i Position { get; set; }
    public string[] Lines = new string[4];

    public void DropContents(World world) { }
}