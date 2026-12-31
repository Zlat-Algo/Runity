using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Трасса для гонки: ворота (объекты с коллайдером-триггером) нужно проезжать по порядку. Последние ворота - это и старт, и финиш круга.
/// Считает круги и время круга. Срезать трассу нельзя: ворота не по порядку не засчитываются
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Игровые механики/Трасса", 1305)]
public class Трасса : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] List<Collider> _ворота = new List<Collider>();
    /// <summary>
    /// Ворота по порядку. Последние - линия старта и финиша
    /// </summary>
    public List<Collider> ворота => _ворота;

    [SerializeField] Число _кругов = 3;
    /// <summary>
    /// Сколько кругов в гонке
    /// </summary>
    public Число кругов { get => _кругов; set => _кругов = value; }

    [SerializeField] Теги _теги = new Теги("Player");
    /// <summary>
    /// Кто участвует в гонке. По умолчанию - игрок
    /// </summary>
    public Теги теги => _теги;

    [SerializeField] События _приВоротах;
    /// <summary>
    /// Срабатывает, когда гонщик проехал очередные ворота по порядку
    /// </summary>
    public События приВоротах => _приВоротах;

    [SerializeField] События _приКруге;
    /// <summary>
    /// Срабатывает, когда гонщик закончил круг
    /// </summary>
    public События приКруге => _приКруге;

    [SerializeField] События _приФинише;
    /// <summary>
    /// Срабатывает, когда гонщик проехал все круги
    /// </summary>
    public События приФинише => _приФинише;

    /// <summary>
    /// Какой круг сейчас идёт (с 1). После финиша - на 1 больше, чем кругов
    /// </summary>
    public Число текущийКруг { get; private set; } = 1;

    /// <summary>
    /// Сколько секунд идёт текущий круг
    /// </summary>
    public Дробное времяКруга => началоКруга < 0 || финишировал ? (float)последнееВремя : Time.time - началоКруга;

    /// <summary>
    /// Время прошлого законченного круга
    /// </summary>
    public Дробное последнееВремя { get; private set; }

    /// <summary>
    /// Лучшее время круга в этой гонке. 0 - пока ни одного круга
    /// </summary>
    public Дробное лучшееВремя { get; private set; }

    /// <summary>
    /// Даёт "да", когда все круги пройдены
    /// </summary>
    public Флажок финишировал { get; private set; }

    int следующие;
    float началоКруга = -1;

    void Start()
    {
        // Каждым воротам нужен помощник, который сообщит трассе о проезде
        foreach (Collider коллайдер in _ворота)
        {
            if (коллайдер == null) continue;
            коллайдер.isTrigger = true;
            ВоротаТрассы помощник = коллайдер.GetComponent<ВоротаТрассы>();
            if (помощник == null) помощник = коллайдер.gameObject.AddComponent<ВоротаТрассы>();
            помощник.трасса = this;
        }
        // Гонка начинается со стартовой линии: первым засчитывается её пересечение
        следующие = _ворота.Count - 1;
    }

    /// <summary>
    /// Начинает гонку заново
    /// </summary>
    public void Сбросить()
    {
        следующие = _ворота.Count - 1;
        текущийКруг = 1;
        началоКруга = -1;
        последнееВремя = 0;
        лучшееВремя = 0;
        финишировал = нет;
    }

    internal void Проехал(Collider коллайдер, GameObject кто)
    {
        if (финишировал || _ворота.Count == 0 || !_теги.Подходит(кто)) return;
        if (_ворота.IndexOf(коллайдер) != следующие) return;

        bool стартоваяЛиния = следующие == _ворота.Count - 1;
        следующие = (следующие + 1) % _ворота.Count;
        if (!стартоваяЛиния) { _приВоротах.ВызватьИз(this, "приВоротах"); return; }

        // Первое пересечение линии - старт, следующие - конец круга
        if (началоКруга >= 0)
        {
            float круг = Time.time - началоКруга;
            последнееВремя = круг;
            if ((float)лучшееВремя <= 0 || круг < (float)лучшееВремя) лучшееВремя = круг;
            текущийКруг = (int)текущийКруг + 1;
            _приКруге.ВызватьИз(this, "приКруге");
            if ((int)текущийКруг > (int)кругов)
            {
                финишировал = да;
                _приФинише.ВызватьИз(this, "приФинише");
                return;
            }
        }
        началоКруга = Time.time;
    }
}

// Сообщает трассе, что через ворота проехали. Добавляется сам
[AddComponentMenu("")]
internal class ВоротаТрассы : MonoBehaviour
{
    internal Трасса трасса;

    void OnTriggerEnter(Collider other)
    {
        if (трасса != null) трасса.Проехал(GetComponent<Collider>(), other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Трасса))]
internal class ТрассаEditor : RunityEditor<Трасса>
{
    protected override void Отрисовать()
    {

        НачатьСобытия();
        Отметить("ворота");
        if (targets.Length == 1) ОтобразитьСвойство("Ворота по порядку", "_ворота");
        else Текст("Порядок ворот редактируется по одной трассе.", MessageType.Info);
        ЗакончитьСобытия();
        foreach (Трасса трасса in components)
        {
            var занятые = new System.Collections.Generic.HashSet<Collider>();
            for (int i = 0; i < трасса.ворота.Count; i++)
            {
                Collider ворота = трасса.ворота[i];
                if (ворота == null)
                    Текст("Ворота №" + (i + 1) + ": ссылка не назначена.", MessageType.Warning);
                else if (!занятые.Add(ворота))
                    Текст("Ворота №" + (i + 1) + ": этот коллайдер уже есть в маршруте.", MessageType.Warning);
            }
        }
        Поле("Кругов", x => x.кругов, (title, value) => EditorGUILayout.IntField(title, value));
        ОтобразитьТеги("Кто участвует", "_теги");

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При воротах", "_приВоротах");
        ОтобразитьСобытие("При круге", "_приКруге");
        ОтобразитьСобытие("При финише", "_приФинише");
        ЗакончитьСобытия();
    }
}
#endif
