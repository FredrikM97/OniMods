using UnityEngine;

// Worlds and the camera, which mod panels read to show and jump to locations.

public readonly record struct Vector2I(int x, int y);

public sealed class WorldContainer : KMonoBehaviour
{
    public Vector2I WorldOffset;
    public string GetProperName() => name;
}

public sealed class AsteroidGridEntity : KMonoBehaviour
{
    public string Name;
}

public sealed class ClusterManager : KMonoBehaviour
{
    public static ClusterManager Instance;
    public readonly Dictionary<int, WorldContainer> Worlds = new();
    public int activeWorldId;
    public WorldContainer GetWorld(int id) => Worlds.GetValueOrDefault(id);
}

public sealed class CameraController : KMonoBehaviour
{
    public static CameraController Instance;
    public float OrthographicSize = 10;
    public Vector3? Target;
    public void CameraGoTo(Vector3 position) => Target = position;
    public void ActiveWorldStarWipe(int worldId, Vector3 position, float size) => Target = position;
}
