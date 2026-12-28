using System.Collections.Generic;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Объект подпрыгивает по кнопке. Нужно физическое тело
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Персонажи/Прыжок", 104)]
public class Прыжок : RunityComponent
{
    protected override void OnEnable() { }
    // Выключенный объект не узнает, что отошёл от земли: забываем касания, иначе после включения он «стоял бы» в воздухе
    protected override void OnDisable()
    {
        contacts.Clear();
        земля.Clear();
        касания.Clear();
        опоры.Clear();
    }

    // У объекта может быть несколько коллайдеров, в том числе на дочерних объектах (модель, ноги).
    // Для каждой поверхности помним, какие из своих коллайдеров её касаются и для каких она снизу
    readonly Dictionary<Component, HashSet<Component>> касания = new Dictionary<Component, HashSet<Component>>();
    readonly Dictionary<Component, HashSet<Component>> опоры = new Dictionary<Component, HashSet<Component>>();

    void Коснулся(Component свой, Component поверхность, bool снизу)
    {
        if (!касания.TryGetValue(поверхность, out HashSet<Component> свои)) касания[поверхность] = свои = new HashSet<Component>();
        свои.Add(свой);
        if (!contacts.Contains(поверхность)) contacts.Add(поверхность);
        if (!опоры.TryGetValue(поверхность, out HashSet<Component> снизуСвои)) опоры[поверхность] = снизуСвои = new HashSet<Component>();
        if (снизу) снизуСвои.Add(свой);
        else снизуСвои.Remove(свой);
        ОтметитьЗемлю(поверхность, снизуСвои.Count > 0);
    }

    void Перестал(Component свой, Component поверхность)
    {
        if (касания.TryGetValue(поверхность, out HashSet<Component> свои)) свои.Remove(свой);
        if (опоры.TryGetValue(поверхность, out HashSet<Component> снизуСвои)) снизуСвои.Remove(свой);
        if (свои == null || свои.Count == 0)
        {
            касания.Remove(поверхность);
            опоры.Remove(поверхность);
            contacts.Remove(поверхность);
            ОтметитьЗемлю(поверхность, false);
        }
        else ОтметитьЗемлю(поверхность, снизуСвои != null && снизуСвои.Count > 0);
    }

    [SerializeField] ФизическоеТелоЛюбое _тело;
    readonly List<ФизическоеТелоЛюбое> тела = new();

    void НайтиТело()
    {
        bool Подходит(ФизическоеТелоЛюбое тело) =>
            тело != null && тело.gameObject == gameObject && (тело is ФизическоеТело || тело is ФизическоеТело2D);
        if (_тело != null)
        {
            оригинальныйКомпонент = Подходит(_тело) ? _тело : null;
            return;
        }
        ФизическоеТелоЛюбое единственное = null;
        GetComponents(тела);
        foreach (var тело in тела)
        {
            if (!Подходит(тело)) continue;
            if (единственное != null) { оригинальныйКомпонент = null; return; }
            единственное = тело;
        }
        оригинальныйКомпонент = единственное;
    }
    void Awake() => НайтиТело();
    void OnValidate() => НайтиТело();
    /// <summary>
    /// Физическое тело, которое подпрыгивает
    /// </summary>
    public ФизическоеТелоЛюбое оригинал => (ФизическоеТелоЛюбое)оригинальныйКомпонент;


    /// <summary>
    /// С какой скоростью объект взлетает вверх
    /// </summary>
    [SerializeField] Дробное _силаПрыжка = 7;
    public Дробное силаПрыжка { get => _силаПрыжка; set => _силаПрыжка = value; }

    /// <summary>
    /// Прыгать по пробелу
    /// </summary>
    [SerializeField] Флажок _наПробел = да;
    public Флажок наПробел { get => _наПробел; set => _наПробел = value; }

    /// <summary>
    /// Прыгать по кнопке "вперёд" (W или стрелка вверх)
    /// </summary>
    [SerializeField] Флажок _наВперёд = нет;
    public Флажок наВперёд { get => _наВперёд; set => _наВперёд = value; }

    /// <summary>
    /// Прыгать по левой кнопке мыши
    /// </summary>
    [SerializeField] Флажок _наЛКМ = нет;
    public Флажок наЛКМ { get => _наЛКМ; set => _наЛКМ = value; }

    /// <summary>
    /// Если "да", то при зажатой кнопке объект подпрыгивает снова сразу после приземления
    /// </summary>
    [SerializeField] Флажок _покаДержишь = да;
    public Флажок покаДержишь { get => _покаДержишь; set => _покаДержишь = value; }

    /// <summary>
    /// Сколько дополнительных прыжков можно сделать в воздухе
    /// </summary>
    [SerializeField] Число _прыжковВВоздухе = 0;
    public Число прыжковВВоздухе { get => _прыжковВВоздухе; set => _прыжковВВоздухе = value; }

    /// <summary>
    /// Сколько прыжков в воздухе осталось до приземления
    /// </summary>
    [SerializeField] Число _прыжковВВоздухеОсталось = 0;
    public Число прыжковВВоздухеОсталось { get => _прыжковВВоздухеОсталось; set => _прыжковВВоздухеОсталось = value; }

    [SerializeField] События _приПрыжке;
    /// <summary>
    /// Срабатывает в момент каждого прыжка
    /// </summary>
    public События приПрыжке => _приПрыжке;

    [SerializeField] События _приПриземлении;
    /// <summary>
    /// Срабатывает, когда объект был в воздухе и коснулся поверхности
    /// </summary>
    public События приПриземлении => _приПриземлении;

    [SerializeField] События _приОтрывеОтЗемли;
    /// <summary>
    /// Срабатывает, когда объект перестал касаться всех поверхностей
    /// </summary>
    public События приОтрывеОтЗемли => _приОтрывеОтЗемли;

    List<Component> contacts = new List<Component>();
    /// <summary>
    /// Даёт "да", если объект стоит на чём-то или чего-то касается
    /// </summary>
    public Флажок чегоТоКасается => contacts.Count > 0;

    [SerializeField] Дробное _времяКойота = 0.12f;
    /// <summary>
    /// Сколько секунд после схода с края ещё можно прыгнуть, как с земли. Так прыжок не теряется, если нажать чуть поздно
    /// </summary>
    public Дробное времяКойота { get => _времяКойота; set => _времяКойота = value; }

    [SerializeField] Дробное _буферПрыжка = 0.12f;
    /// <summary>
    /// Если нажать прыжок за столько секунд до приземления, прыжок случится сразу при касании земли
    /// </summary>
    public Дробное буферПрыжка { get => _буферПрыжка; set => _буферПрыжка = value; }

    [SerializeField] Флажок _прыгатьОтСтен = нет;
    /// <summary>
    /// Если "да", прыгать можно, касаясь чего угодно, в том числе стены. Если "нет" - только стоя на поверхности
    /// </summary>
    public Флажок прыгатьОтСтен { get => _прыгатьОтСтен; set => _прыгатьОтСтен = value; }

    /// <summary>
    /// Даёт "да", пока объект стоит на чём-то: касается поверхности, обращённой вверх
    /// </summary>
    public Флажок наЗемле => земля.Count > 0;

    readonly HashSet<Component> земля = new HashSet<Component>();
    float былНаЗемле = -100, нажат = -100;
    bool прыгнулСЗемли;

    Флажок клавишаНажата => (наПробел && Управление.пробелНажат) || (наВперёд && Time.time >= лестницаДо && Управление.вперёдНажато) || (наЛКМ && Управление.ЛКМНажата);

    // Пока объект на лестнице (и чуть после), W лезет вверх, а не прыгает. Время ставит сама Лестница
    internal float лестницаДо;
    Флажок клавишаУдерживается => (наПробел && Управление.пробелУдерживается) || (наВперёд && Управление.вперёдУдерживается) || (наЛКМ && Управление.ЛКМУдерживается);

    void Update()
    {
        // Не расходуем буфер и воздушные прыжки без подходящего тела.
        НайтиТело();
        if (оригинальныйКомпонент == null) return;
        if (contacts.RemoveAll(контакт => контакт == null) > 0)
        {
            foreach (Component удалённый in касания.Keys.Where(к => к == null).ToList()) { касания.Remove(удалённый); опоры.Remove(удалённый); }
        }
        if (земля.RemoveWhere(поверхность => поверхность == null) > 0 && земля.Count == 0) Оторвался();

        if (наЗемле) былНаЗемле = Time.time;
        if (Управление.игрокУправляет && клавишаНажата) нажат = Time.time;
        if (Time.time - нажат > (float)буферПрыжка) return;

        // С земли можно прыгнуть и чуть позже схода с края - это «время койота»
        bool какСЗемли = наЗемле || (!прыгнулСЗемли && Time.time - былНаЗемле <= (float)времяКойота) || (прыгатьОтСтен && чегоТоКасается);
        if (какСЗемли)
        {
            нажат = -100;
            прыгнулСЗемли = true;
            Прыгнуть();
        }
        else if (Time.time == нажат && прыжковВВоздухеОсталось != 0)
        {
            нажат = -100;
            if (прыжковВВоздухеОсталось > 0) прыжковВВоздухеОсталось--;
            Прыгнуть();
        }
    }

    void Приземлился()
    {
        прыгнулСЗемли = false;
        ВосстановитьПрыжкиВВоздухе();
        _приПриземлении.ВызватьИз(this, "приПриземлении");
        if (клавишаУдерживается && покаДержишь)
        {
            // Это прыжок с земли: повторное нажатие сразу после него не должно давать лишний прыжок в воздухе
            прыгнулСЗемли = true;
            Прыгнуть();
        }
    }

    void Оторвался() => _приОтрывеОтЗемли.ВызватьИз(this, "приОтрывеОтЗемли");

    // Землёй считается поверхность, обращённая вверх. Стены и потолок - нет
    void ОтметитьЗемлю(Component поверхность, bool этоЗемля)
    {
        if (этоЗемля)
        {
            if (земля.Add(поверхность) && земля.Count == 1) Приземлился();
        }
        else if (земля.Remove(поверхность) && земля.Count == 0) Оторвался();
    }

    /// <summary>
    /// Подпрыгивает, даже если объект в воздухе
    /// </summary>
    public void Прыгнуть(Дробное множительПрыжка)
    {
        НайтиТело();
        if (оригинал is ФизическоеТело)
        {
            ((ФизическоеТело)оригинал).движениеY = силаПрыжка * множительПрыжка;
        }
        else if (оригинал is ФизическоеТело2D)
        {
            ((ФизическоеТело2D)оригинал).движениеY = силаПрыжка * множительПрыжка;
        }
        else return;
        _приПрыжке.ВызватьИз(this, "приПрыжке");
    }

    /// <summary>
    /// Подпрыгивает, даже если объект в воздухе
    /// </summary>
    public void Прыгнуть()
    {
        Прыгнуть(1);
    }

    /// <summary>
    /// Возвращает все прыжки в воздухе
    /// </summary>
    public void ВосстановитьПрыжкиВВоздухе()
    {
        прыжковВВоздухеОсталось = прыжковВВоздухе;
    }

    void OnCollisionEnter(Collision collision) => Коснулся3D(collision);
    void OnCollisionStay(Collision collision) => Коснулся3D(collision);

    void Коснулся3D(Collision collision)
    {
        bool этоЗемля = false;
        for (int i = 0; i < collision.contactCount; i++) этоЗемля |= collision.GetContact(i).normal.y > 0.5f;
        Коснулся(collision.thisCollider, collision.collider, этоЗемля);
    }

    void OnCollisionExit(Collision collision) => Перестал(collision.thisCollider, collision.collider);

    void OnCollisionEnter2D(Collision2D collision) => Коснулся2D(collision);
    void OnCollisionStay2D(Collision2D collision) => Коснулся2D(collision);

    void Коснулся2D(Collision2D collision)
    {
        bool этоЗемля = false;
        for (int i = 0; i < collision.contactCount; i++) этоЗемля |= collision.GetContact(i).normal.y > 0.5f;
        Коснулся(collision.otherCollider, collision.collider, этоЗемля);
    }

    void OnCollisionExit2D(Collision2D collision) => Перестал(collision.otherCollider, collision.collider);
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Прыжок))]
internal class ПрыжокEditor : RunityEditor<Прыжок>
{
    protected override void Отрисовать()
    {

        ПредупреждениеПроУправление();

        if (!serializedObject.isEditingMultipleObjects)
        {
            var тела = new List<ФизическоеТелоЛюбое> { null };
            var названия = new List<string> { "Автоматически" };
            foreach (var тело in компонент.GetComponents<ФизическоеТелоЛюбое>())
            {
                if (!(тело is ФизическоеТело) && !(тело is ФизическоеТело2D)) continue;
                тела.Add(тело);
                названия.Add(тело.GetType().Name + " (" + (тела.Count - 1) + ")");
            }
            var полеТела = serializedObject.FindProperty("_тело");
            int индекс = тела.IndexOf(полеТела.objectReferenceValue as ФизическоеТелоЛюбое);
            EditorGUI.BeginChangeCheck();
            int выбор = EditorGUILayout.Popup("Физическое тело", Mathf.Max(0, индекс), названия.ToArray());
            if (EditorGUI.EndChangeCheck())
            {
                полеТела.objectReferenceValue = тела[выбор];
                serializedObject.ApplyModifiedProperties();
            }
            if (тела.Count > 2 && индекс <= 0)
                Текст("Выберите физическое тело для прыжка.", MessageType.Warning);
        }

        // Прыжок толкает физическое тело - без него прыгать нечем
        if (ЕстьВыбранный(x => !x.TryGetComponent(out ФизическоеТелоЛюбое _)))
        {
            Текст("Прыжку нужно физическое тело. Добавьте его кнопкой ниже (или используйте Персонажа - у него свой прыжок)", MessageType.Warning);
            bool узко = EditorGUIUtility.currentViewWidth < 360;
            if (узко) EditorGUILayout.BeginVertical(); else EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Физическое тело 2D"))
                foreach (Прыжок x in components) if (!x.TryGetComponent(out ФизическоеТелоЛюбое _)) Undo.AddComponent<ФизическоеТело2D>(x.gameObject);
            if (GUILayout.Button("Физическое тело 3D"))
                foreach (Прыжок x in components) if (!x.TryGetComponent(out ФизическоеТелоЛюбое _)) Undo.AddComponent<ФизическоеТело>(x.gameObject);
            if (узко) EditorGUILayout.EndVertical(); else EditorGUILayout.EndHorizontal();
        }

        Поле("Скорость прыжка (м/с)", x => x.силаПрыжка,
            (title, value) => EditorGUILayout.FloatField(title, value));
        // Сила прыжка - это скорость вверх, а высота зависит ещё и от гравитации. Подсказываем, как высоко получится
        if (targets.Length == 1)
        {
            var выбранное = serializedObject.FindProperty("_тело").objectReferenceValue as ФизическоеТелоЛюбое;
            var тело = выбранное != null ? выбранное : компонент.оригинал;
            float тяжесть = 0;
            if (тело is ФизическоеТело2D && компонент.TryGetComponent(out Rigidbody2D т2))
                тяжесть = -Physics2D.gravity.y * т2.gravityScale;
            else if (тело is ФизическоеТело && компонент.TryGetComponent(out Rigidbody т3) && т3.useGravity)
                тяжесть = -Physics.gravity.y;
            float скорость = компонент.силаПрыжка;
            if (тяжесть > 0.01f)
                Текст($"Высота без сопротивления при обычном прыжке: примерно {скорость * скорость / (2 * тяжесть):0.0#} м");
            else Текст("Высота зависит от выбранного тела и направленной вниз гравитации.", MessageType.Info);
        }

        Пробел();

        Поле("На пробел", x => x.наПробел,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("На вперёд", x => x.наВперёд,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("На ЛКМ", x => x.наЛКМ,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        Поле("Пока держишь", x => x.покаДержишь,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        Поле("Время после схода с края (с)", x => x.времяКойота,
            (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Запас до приземления (с)", x => x.буферПрыжка,
            (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Прыгать от стен", x => x.прыгатьОтСтен,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Прыжков в воздухе", x => x.прыжковВВоздухе,
            (title, value) => EditorGUILayout.IntField(title, value));

        Поле("Прыжков в воздухе осталось", x => x.прыжковВВоздухеОсталось,
            (title, value) =>
            {
                using (new EditorGUI.DisabledScope(true)) EditorGUILayout.IntField(title, value);
                return value;
            });

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При прыжке", "_приПрыжке");
        ОтобразитьСобытие("При приземлении", "_приПриземлении");
        ОтобразитьСобытие("При отрыве от земли", "_приОтрывеОтЗемли");
        ЗакончитьСобытия();
    }
}
#endif
