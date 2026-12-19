using UnityEngine;

// Данные редактирования входят в тот же Unity-ассет, что и текстура.
public sealed class ДанныеИзображенияRunity : ScriptableObject
{
#if UNITY_EDITOR
    [SerializeField, HideInInspector] Texture2D _текстура;
    [SerializeField, HideInInspector] byte[] _данные;
    public Texture2D текстура { get => _текстура; set => _текстура = value; }
    public byte[] данные { get => _данные; set => _данные = value; }
#endif
}
