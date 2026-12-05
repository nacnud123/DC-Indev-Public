using DCI.Core;
using DCI.Terrain;

namespace DCI.Server;

/// <summary>One of the server's worlds, with its own chunks, entities, block entities and save folder.</summary>
internal sealed class ServerDimension
{
    public required int Id { get; init; }
    public required World World { get; init; }
    public MobSpawner? Spawner { get; set; }

    public string Name => Id == 0 ? "Overworld" : "Underburn";
}
