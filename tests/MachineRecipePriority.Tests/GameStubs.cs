global using Xunit;

namespace KSerialization
{
    public enum MemberSerialization { OptIn }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class SerializationConfigAttribute : Attribute
    {
        public SerializationConfigAttribute(MemberSerialization value) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeAttribute : Attribute { }
}

namespace UnityEngine
{
    public sealed class GameObject
    {
        private readonly Dictionary<Type, KMonoBehaviour> components = new();
        public T AddComponent<T>() where T : KMonoBehaviour, new()
        {
            var component = new T { gameObject = this };
            components.Add(typeof(T), component);
            return component;
        }

        public T GetComponent<T>() where T : class => components.GetValueOrDefault(typeof(T)) as T;
    }
}

public abstract class KMonoBehaviour
{
    public UnityEngine.GameObject gameObject;
    public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    protected virtual void OnPrefabInit() { }
    protected void Subscribe(int hash, Action<object> callback) { }
    protected void Trigger(int hash, object data) { }
}

public interface ISaveLoadable { }

public enum GameHashes
{
    CopySettings,
    FabricatorOrdersUpdated
}

public sealed class ComplexRecipe
{
    public string id;
}

public sealed class ComplexFabricator : KMonoBehaviour
{
    public readonly List<ComplexRecipe> Recipes = new();
    public readonly HashSet<string> Queued = new();
    public int DirtyCount;
    public IEnumerable<ComplexRecipe> GetRecipes() => Recipes;
    public bool IsRecipeQueued(ComplexRecipe recipe) => Queued.Contains(recipe.id);
    public void SetQueueDirty() => DirtyCount++;
}
