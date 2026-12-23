#if UNITY_EDITOR
using UnityEngine;

public class Stage058EventBase : MonoBehaviour
{
    public События события;
    public virtual void Действие() { }
}

public sealed class Stage058EventDerived : Stage058EventBase
{
    public override void Действие() { }
}
#endif
