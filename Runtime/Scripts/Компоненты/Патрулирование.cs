using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Как объект проходит список точек
/// </summary>
public enum РежимПатрулирования { ПоКругу, ТудаИОбратно, ОдинРаз }

/// <summary>
/// Объект ходит по указанным точкам и ждёт на каждой из них
/// </summary>
[AddComponentMenu("  Runity/Навигация/Патрулирование", 201)]
public class Патрулирование : ДвижениеКТочке
{
    [SerializeField] List<Transform> _точки = new List<Transform>();
    /// <summary>
    /// Точки маршрута. Подойдут любые объекты сцены, например пустые объекты
    /// </summary>
    public List<Transform> точки { get => _точки; set => _точки = value; }

    [SerializeField] РежимПатрулирования _режим;
    /// <summary>
    /// Как объект проходит маршрут
    /// </summary>
    public РежимПатрулирования режим { get => _режим; set => _режим = value; }

    [SerializeField] Дробное _ожиданиеНаТочке = 1;
    /// <summary>
    /// Сколько секунд объект стоит на каждой точке
    /// </summary>
    public Дробное ожиданиеНаТочке { get => _ожиданиеНаТочке; set => _ожиданиеНаТочке = value; }

    [SerializeField] События _приЗавершенииМаршрута;
    /// <summary>
    /// Срабатывает, когда объект прошёл весь маршрут
    /// </summary>
    public События приЗавершенииМаршрута => _приЗавершенииМаршрута;

    /// <summary>
    /// Номер точки, к которой объект идёт сейчас. Точки считаются с нуля
    /// </summary>
    public Число номерТочки { get; private set; }

    int шаг = 1;
    float ожидание;
    bool маршрутЗавершён;
    int версияМаршрута;

    void Start()
    {
        if (точки.Count > 0 && точки[0] != null) ИдтиК(точки[0].position);
    }

    /// <summary>
    /// Запускает маршрут заново с первой точки
    /// </summary>
    public void НачатьМаршрутЗаново()
    {
        if (точки.Count == 0) return;

        версияМаршрута++;
        Продолжить();
        маршрутЗавершён = false;
        ожидание = 0;
        шаг = 1;
        номерТочки = 0;
        if (точки[0] != null) ИдтиК(точки[0].position);
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();

        if (пауза || остановлен || идёт || маршрутЗавершён || точки.Count == 0) return;

        ожидание -= Время.времяМеждуFixedUpdate;
        if (ожидание <= 0)
        {
            ВыбратьСледующуюТочку();
        }
    }

    void ВыбратьСледующуюТочку()
    {
        int следующая = номерТочки + шаг;

        if (следующая >= точки.Count || следующая < 0)
        {
            int версия = версияМаршрута;
            _приЗавершенииМаршрута.ВызватьИз(this, "приЗавершенииМаршрута");
            if (версия != версияМаршрута || остановлен) return;

            switch (режим)
            {
                case РежимПатрулирования.ПоКругу:
                    следующая = 0;
                    break;
                case РежимПатрулирования.ТудаИОбратно:
                    шаг = -шаг;
                    следующая = Mathf.Clamp(номерТочки + шаг, 0, точки.Count - 1);
                    break;
                case РежимПатрулирования.ОдинРаз:
                    маршрутЗавершён = true;
                    return;
            }
        }

        номерТочки = следующая;
        if (точки[номерТочки] != null) ИдтиК(точки[номерТочки].position);
    }

    protected override void ПриДостиженииТочки()
    {
        ожидание = ожиданиеНаТочке;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        for (int i = 0; i < точки.Count; i++)
        {
            if (точки[i] == null) continue;

            Gizmos.DrawWireSphere(точки[i].position, .2f);

            Transform следующая = точки[(i + 1) % точки.Count];
            if (следующая != null && (i + 1 < точки.Count || режим == РежимПатрулирования.ПоКругу))
            {
                Gizmos.DrawLine(точки[i].position, следующая.position);
            }
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Патрулирование))]
internal class ПатрулированиеEditor : ДвижениеКТочкеEditor<Патрулирование>
{
    void OnSceneGUI()
    {
        if (targets.Length == 1) ПатрулированиеEditor.РисоватьТочки(компонент.точки);
    }

    internal static void РисоватьТочки(System.Collections.Generic.List<Transform> точки)
    {
        if (Tools.current != Tool.Move || точки == null) return;
        var показанные = new System.Collections.Generic.HashSet<Transform>();
        for (int i = 0; i < точки.Count; i++)
        {
            Transform точка = точки[i];
            if (точка == null || !показанные.Add(точка)) continue;
            Handles.Label(точка.position, "Точка " + (i + 1));
            EditorGUI.BeginChangeCheck();
            Vector3 позиция = Handles.PositionHandle(точка.position, Quaternion.identity);
            if (!EditorGUI.EndChangeCheck()) continue;
            Undo.RecordObject(точка, "Переместить точку маршрута");
            точка.position = позиция;
            PrefabUtility.RecordPrefabInstancePropertyModifications(точка);
            EditorUtility.SetDirty(точка);
        }
    }

    internal static void ОтобразитьМаршрут(SerializedObject объект, System.Collections.Generic.IList<Transform> точки)
    {
        объект.Update();
        EditorGUILayout.LabelField("Маршрут", точки == null ? "Нет точек" : "Точек: " + точки.Count);
        if (точки == null || !System.Linq.Enumerable.Any(точки, т => т == null))
        {
            EditorGUILayout.PropertyField(объект.FindProperty("_точки"), new GUIContent("Точки"), true);
        }
        else
        {
            EditorGUILayout.HelpBox("В маршруте есть пустые ссылки. Назначьте точки или удалите пустые записи.", MessageType.Warning);
            EditorGUILayout.PropertyField(объект.FindProperty("_точки"), new GUIContent("Точки"), true);
        }
        объект.ApplyModifiedProperties();
    }

    protected override void Отрисовать()
    {

        ОтобразитьМаршрут(serializedObject, targets.Length == 1 ? компонент.точки : null);

        Поле("Режим", x => x.режим,
            (title, value) => (РежимПатрулирования)EditorGUILayout.EnumPopup(title, value));

        Поле("Ожидание на точке (с)", x => x.ожиданиеНаТочке,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Пробел();

        ОбщиеНастройки();

        Пробел();

        ОбщиеСобытия();
        НачатьСобытия();
        ОтобразитьСобытие("При завершении маршрута", "_приЗавершенииМаршрута");
        ЗакончитьСобытия();
    }
}
#endif
