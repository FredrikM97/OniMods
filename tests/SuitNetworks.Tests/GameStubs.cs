global using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace UnityEngine
{
    public sealed class GameObject
    {
        private readonly Dictionary<Type, object> components = new Dictionary<Type, object>();

        public T AddComponent<T>() where T : class, new()
        {
            var component = new T();
            components[typeof(T)] = component;
            return component;
        }

        public T AddOrGet<T>() where T : class, new()
        {
            if (components.TryGetValue(typeof(T), out object existing))
                return (T)existing;
            return AddComponent<T>();
        }

        public T GetComponent<T>() where T : class
        {
            components.TryGetValue(typeof(T), out object component);
            return component as T;
        }

        public void SetComponent<T>(T component) where T : class
        {
            components[typeof(T)] = component;
        }
    }

    public abstract class KMonoBehaviour
    {
        public GameObject gameObject = new GameObject();

        protected virtual void OnSpawn() { }
        protected virtual void OnCleanUp() { }

        public void TestSpawn() => OnSpawn();
        public void TestCleanUp() => OnCleanUp();
    }
}

namespace KSerialization
{
    public enum MemberSerialization { OptIn }

    public sealed class SerializationConfigAttribute : Attribute
    {
        public SerializationConfigAttribute(MemberSerialization value) { }
    }

    public sealed class SerializeAttribute : Attribute { }
}

namespace SuitNetworks
{
    public interface ISaveLoadable { }

    public sealed class SuitLocker : UnityEngine.KMonoBehaviour
    {
        public UnityEngine.GameObject GameObject { get { return gameObject; } }
    }

    public sealed class JetSuitLocker : UnityEngine.KMonoBehaviour { }
    public sealed class LeadSuitLocker : UnityEngine.KMonoBehaviour { }

    public sealed class SuitWorldData
    {
        public static void SignalChanged() { }
    }
}
