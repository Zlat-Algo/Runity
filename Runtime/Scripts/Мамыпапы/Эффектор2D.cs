#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Заготовка для 2D-зон, которые влияют на объекты: платформ, конвейеров, ветра, воды и притяжения.
/// Сама включает у коллайдера нужные настройки
/// </summary>
[DisallowMultipleComponent]
public abstract class Эффектор2D : RunityComponent
{
    protected virtual void Awake()
    {
        оригинальныйКомпонент = GetComponent<Effector2D>();
        var коллайдеры = GetComponents<Collider2D>();
        // При нескольких формах выбор должен быть сделан явно в Inspector.
        if (коллайдеры.Length == 1)
        {
            коллайдеры[0].usedByEffector = true;
            if (нуженНетвёрдыйКоллайдер) коллайдеры[0].isTrigger = true;
        }
    }
    void OnValidate() => оригинальныйКомпонент = GetComponent<Effector2D>();
    internal bool ТребуетТриггер => нуженНетвёрдыйКоллайдер;
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Effector2D оригинал => (Effector2D)оригинальныйКомпонент;

    /// <summary>
    /// Зоны, сквозь которые объекты проходят, должны быть нетвёрдыми
    /// </summary>
    protected abstract bool нуженНетвёрдыйКоллайдер { get; }

    /// <summary>
    /// На объекты каких физических слоёв действует зона
    /// </summary>
    public LayerMask слои
    {
        get => оригинал.colliderMask;
        set
        {
            оригинал.useColliderMask = true;
            оригинал.colliderMask = value;
        }
    }
}

#if UNITY_EDITOR
internal abstract class Эффектор2DEditor<T> : RunityEditor<T> where T : Эффектор2D
{
    protected void ПроверитьКоллайдер()
    {
        foreach (T объект in components)
        {
            var коллайдеры = объект.GetComponents<Collider2D>();
            if (System.Array.Exists(коллайдеры, c => c.enabled && c.usedByEffector &&
                (!объект.ТребуетТриггер || c.isTrigger))) continue;
            Текст(объект.name + ": эффектору нужен включённый 2D-коллайдер с разрешённым воздействием.", MessageType.Warning);
            foreach (Collider2D c in коллайдеры)
            {
                if (!c.enabled) continue;
                if (GUILayout.Button("Настроить " + c.GetType().Name + " (" + System.Array.IndexOf(коллайдеры, c) + ")"))
                {
                    if (объект.ТребуетТриггер && !c.isTrigger &&
                        !EditorUtility.DisplayDialog("Включить триггер?", "Коллайдер перестанет быть твёрдым. Проверьте, не используется ли он другими компонентами.", "Включить", "Отмена")) continue;
                    Undo.RecordObject(c, "Настроить коллайдер эффектора");
                    c.usedByEffector = true;
                    if (объект.ТребуетТриггер) c.isTrigger = true;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                }
            }
        }
    }

    protected void ОбщиеНастройки()
    {
        ОсновноеЕсли(true, nameof(Эффектор2D.слои));
        Синхрополе("Слои воздействия", x => x.слои, ПолеСлоёв);
    }
}
#endif
