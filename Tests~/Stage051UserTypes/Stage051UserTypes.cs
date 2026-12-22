using UnityEngine;

public class Stage051Outer
{
    public abstract class NestedBase : MonoBehaviour
    {
        public int InheritedValue { get; set; }
        public void InheritedAction(int amount) { }
    }

    public sealed class NestedComponent : NestedBase
    {
        public int value;
        public int Value { get; set; }
        public void Act(int number) { }
        public void Act(string text) { }
        public void Act(NestedValue item) { }
    }

    public sealed class NestedValue { }
}

namespace Systems.Gameplay
{
    [System.Serializable]
    public struct NestedSource
    {
        public ИсточникЗначения source;
    }

    [System.Serializable]
    public class SourceContainer
    {
        public NestedSource[] entries;
    }

    public sealed class SourceComponent : MonoBehaviour
    {
        public SourceContainer data;
        public SourceAsset asset;
    }

    public sealed class SourceAsset : ScriptableObject
    {
        public NestedSource data;
    }
}
