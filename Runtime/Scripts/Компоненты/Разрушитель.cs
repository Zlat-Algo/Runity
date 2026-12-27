#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Удаляет объект через указанное время
/// </summary>
[AddComponentMenu("  Runity/Объекты/Разрушитель", 1601)]
public class Разрушитель : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] GameObject _цель;
    /// <summary>
    /// Какой объект удалить. Можно взять объект со сцены. Если не указать, то удалится этот объект
    /// </summary>
    public GameObject цель { get => _цель; set => _цель = value; }

    [SerializeField] float _таймер = 1f;
    /// <summary>
    /// Через сколько секунд удалить
    /// </summary>
    public float таймер { get => _таймер; set => _таймер = value; }

    void Start()
    {
        if (цель == null)
        {
            Destroy(gameObject, таймер);
        }
        else
        {
            Destroy(цель, таймер);
            Destroy(this, таймер);
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Разрушитель))]
internal class РазрушительEditor : RunityEditor<Разрушитель>
{
    protected override void Отрисовать()
    {

        Поле("Цель (пусто — этот объект)", x => x.цель,
            (title, value) => ПолеОбъекта<GameObject>(title, value, true));

        Поле("Удалить через (с)", x => x.таймер,
            (title, value) => EditorGUILayout.FloatField(title, value));
    }
}
#endif
