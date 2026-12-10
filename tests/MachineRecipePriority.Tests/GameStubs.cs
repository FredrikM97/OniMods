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
        private readonly Dictionary<Type, Component> components = new();
        public readonly RectTransform transform;

        public GameObject(string name = null, params Type[] componentTypes)
        {
            transform = new RectTransform { gameObject = this };
            foreach (Type type in componentTypes)
            {
                if (type == typeof(RectTransform))
                    continue;
                var component = (Component)Activator.CreateInstance(type);
                component.gameObject = this;
                components.Add(type, component);
            }
        }

        public T AddComponent<T>() where T : Component, new()
        {
            var component = new T { gameObject = this };
            components.Add(typeof(T), component);
            return component;
        }

        public T GetComponent<T>() where T : class => components.GetValueOrDefault(typeof(T)) as T;
        public T AddOrGet<T>() where T : Component, new() => GetComponent<T>() ?? AddComponent<T>();
        public void SetActive(bool active) { }
        public T[] GetComponentsInChildren<T>(bool includeInactive) => throw new NotSupportedException();
    }
}

public abstract class KMonoBehaviour : UnityEngine.MonoBehaviour
{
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
