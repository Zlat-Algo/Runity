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
