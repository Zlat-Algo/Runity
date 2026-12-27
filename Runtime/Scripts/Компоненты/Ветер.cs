using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

// Значения 0, 1 и 2 сохраняют смысл ранее записанных режимов.
public enum КачествоВетра
{
    СвободныйПоток = 0,
    ВетроваяТень = 1,
    Обтекание = 2,
    [System.Obsolete("Используйте СвободныйПоток.")] Простой = СвободныйПоток,
    [System.Obsolete("Используйте ВетроваяТень.")] СПрепятствиями = ВетроваяТень,
    [System.Obsolete("Используйте Обтекание.")] Подробный = Обтекание
}

/// <summary>Воздушный поток для физических тел 3D. Синяя ось объекта показывает направление переноса воздуха.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Окружение/Ветер", 802)]
public class Ветер : RunityComponent
{
    [SerializeField] Vector3 _направление = Vector3.forward;
    /// <summary>Куда движется воздух в мировых координатах.</summary>
    public Направление3D направление
    {
        get => transform.TransformDirection(_направление.sqrMagnitude > 0.0001f ? _направление.normalized : Vector3.forward);
        set
        {
            Vector3 вектор = value;
            if (вектор.sqrMagnitude > 0.0001f) _направление = transform.InverseTransformDirection(вектор.normalized);
        }
    }

    /// <summary>Поворачивает ветер вправо на указанное число градусов, не меняя скорость и наклон. Отрицательный угол поворачивает влево.</summary>
    public void ПовернутьНаправление(Дробное градусы) =>
        направление = направление.ЕслиПовернутьПоY(градусы);

    /// <summary>Угол ветра над горизонталью в градусах. Положительные значения направляют поток вверх.</summary>
    public Дробное наклон
    {
        get => Mathf.Asin(Mathf.Clamp(((Vector3)направление).normalized.y, -1, 1)) * Mathf.Rad2Deg;
        set
        {
            Vector3 в = направление;
            Vector3 горизонт = new Vector3(в.x, 0, в.z);
            if (горизонт.sqrMagnitude < 0.000000000001f) горизонт = Vector3.forward;
            float угол = Mathf.Clamp((float)value, -90, 90) * Mathf.Deg2Rad;
            направление = горизонт.normalized * Mathf.Max(0.0001f, Mathf.Cos(угол)) + Vector3.up * Mathf.Sin(угол);
        }
    }

    [SerializeField, Min(0)] float _скорость = 5;
    /// <summary>Скорость свободного воздуха в метрах в секунду.</summary>
    public Дробное скорость { get => _скорость; set => _скорость = Mathf.Max(0, value); }
    [SerializeField, Range(0, 1)] float _порывы = 0.2f;
    /// <summary>Сила плавных изменений скорости потока. Ноль даёт постоянный ветер.</summary>
    public Дробное порывы { get => _порывы; set => _порывы = Mathf.Clamp01(value); }
    [SerializeField] КачествоВетра _качество = КачествоВетра.ВетроваяТень;
    /// <summary>Свободный поток проходит сквозь препятствия. Ветровая тень ослабляет поток за ними. Обтекание дополнительно меняет его направление у краёв.</summary>
    public КачествоВетра качество { get => _качество; set => _качество = value; }
    [SerializeField] bool _ограничитьЗоной;
    /// <summary>Включает ветер только внутри коробки, повёрнутой вместе с объектом.</summary>
    public Флажок ограничитьЗоной { get => _ограничитьЗоной; set => _ограничитьЗоной = value; }
    [SerializeField] Vector3 _размерЗоны = new(20, 10, 20);
    /// <summary>Размеры области действия в локальных координатах объекта.</summary>
    public Направление3D размерЗоны { get => _размерЗоны; set => _размерЗоны = Vector3.Max((Vector3)value, Vector3.one * 0.01f); }
    [SerializeField] LayerMask _слоиТел = -1;
    /// <summary>Слои физических тел, на которые действует поток.</summary>
    public LayerMask слоиТел { get => _слоиТел; set => _слоиТел = value; }
    [SerializeField] LayerMask _препятствия = -1;
    /// <summary>Слои коллайдеров, ослабляющих и отклоняющих поток.</summary>
    public LayerMask препятствия { get => _препятствия; set => _препятствия = value; }
    [SerializeField, Min(0)] float _силаСопротивления = 1;
    /// <summary>Коэффициент аэродинамического сопротивления. Удвоение увеличивает силу при той же относительной скорости.</summary>
    public Дробное силаСопротивления { get => _силаСопротивления; set => _силаСопротивления = Mathf.Max(0, value); }
    [SerializeField, Min(0)] float _дальностьПроверки = 30;
    /// <summary>Максимальное расстояние поиска преград против ветра, в метрах.</summary>
    public Дробное дальностьПроверки { get => _дальностьПроверки; set => _дальностьПроверки = Mathf.Max(0, value); }
    [SerializeField, Min(0.05f)] float _радиусОбтекания = 1;
    /// <summary>Радиус поиска краёв препятствия для обтекания, в метрах.</summary>
    public Дробное радиусОбтекания { get => _радиусОбтекания; set => _радиусОбтекания = Mathf.Max(0.05f, value); }
    [SerializeField, Min(0)] float _пределУскорения = 30;
    /// <summary>Максимальное ускорение от одного набора перекрывающихся потоков, в м/с². Ноль отключает воздействие.</summary>
    public Дробное пределУскорения { get => _пределУскорения; set => _пределУскорения = Mathf.Max(0, value); }

    sealed class ТелоСцены
    {
        public Rigidbody тело;
        public readonly List<Collider> части = new();
    }

    // Один обход сцены для всех источников. Преграды и скорость потока
    // запрашиваются в текущем физическом шаге, включая движущиеся коллайдеры.
    static readonly HashSet<Ветер> источники = new();
    static readonly Dictionary<Rigidbody, ТелоСцены> тела = new();
    static readonly List<Rigidbody> удалить = new();
    static readonly HashSet<Rigidbody> найденные = new();
    static Ветер ведущий;
    static float обновитьПосле = -1;
    RaycastHit[] попадания = new RaycastHit[16];
    Collider[] рядом = new Collider[16];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить()
    {
        источники.Clear(); тела.Clear(); удалить.Clear(); найденные.Clear();
        ведущий = null; обновитьПосле = -1;
    }

    protected override void OnEnable()
    {
        if (!Application.isPlaying) return;
        источники.Add(this);
        if (ведущий == null) ведущий = this;
        обновитьПосле = -1;
    }

    protected override void OnDisable()
    {
        источники.Remove(this);
        if (ведущий != this) return;
        ведущий = null;
        foreach (Ветер источник in источники)
            if (источник != null && источник.isActiveAndEnabled) { ведущий = источник; break; }
        if (ведущий == null) { тела.Clear(); найденные.Clear(); удалить.Clear(); }
    }

    static void ОбновитьТела()
    {
        найденные.Clear();
        foreach (Rigidbody тело in Object.FindObjectsByType<Rigidbody>())
        {
            if (тело == null || тело.isKinematic) continue;
            найденные.Add(тело);
            if (!тела.TryGetValue(тело, out ТелоСцены запись))
                тела.Add(тело, запись = new ТелоСцены { тело = тело });
            тело.GetComponentsInChildren(false, запись.части);
        }
        удалить.Clear();
        foreach (var пара in тела) if (пара.Key == null || !найденные.Contains(пара.Key)) удалить.Add(пара.Key);
        foreach (Rigidbody тело in удалить) тела.Remove(тело);
        удалить.Clear();
        обновитьПосле = Time.fixedTime + 0.5f;
    }

    bool ВЗоне(Vector3 точка)
    {
        if (!_ограничитьЗоной) return true;
        Vector3 p = transform.InverseTransformPoint(точка), h = _размерЗоны * 0.5f;
        return Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.y) <= h.y && Mathf.Abs(p.z) <= h.z;
    }

    bool МожетКоснуться(Bounds тело)
    {
        if (!_ограничитьЗоной) return true;
        Vector3 h = _размерЗоны * 0.5f;
        Vector3 a = transform.TransformVector(Vector3.right * h.x);
        Vector3 b = transform.TransformVector(Vector3.up * h.y);
        Vector3 c = transform.TransformVector(Vector3.forward * h.z);
        Vector3 ext = new(Mathf.Abs(a.x) + Mathf.Abs(b.x) + Mathf.Abs(c.x),
            Mathf.Abs(a.y) + Mathf.Abs(b.y) + Mathf.Abs(c.y),
            Mathf.Abs(a.z) + Mathf.Abs(b.z) + Mathf.Abs(c.z));
        return new Bounds(transform.position, ext * 2).Intersects(тело);
    }

    static float Проекция(Vector3 ext, Vector3 ось) =>
        Mathf.Abs(ext.x * ось.x) + Mathf.Abs(ext.y * ось.y) + Mathf.Abs(ext.z * ось.z);

    bool Преграда(Collider c, Rigidbody исключить) =>
        c != null && c.enabled && (исключить == null || c.attachedRigidbody != исключить) && !c.transform.IsChildOf(transform);

    /// <summary>Сумма скоростей активных источников в указанной физической сцене, в м/с.</summary>
    public static Vector3 СуммарнаяСкоростьВоздуха(Vector3 точка, PhysicsScene сцена, Rigidbody исключить = null)
    {
        Vector3 скорость = Vector3.zero;
        foreach (Ветер источник in источники)
            if (источник != null && источник.isActiveAndEnabled &&
                источник.gameObject.scene.GetPhysicsScene().Equals(сцена))
                скорость += источник.СкоростьВоздуха(точка, исключить);
        return скорость;
    }

    // Запрос поля скорости отделён от расчёта силы на теле.
    public Vector3 СкоростьВоздуха(Vector3 точка, Rigidbody исключить = null)
    {
        if (!ВЗоне(точка)) return Vector3.zero;
        Vector3 dir = (Vector3)направление;
        float шум = _порывы > 0 ? Mathf.PerlinNoise(точка.x * 0.07f + Time.fixedTime * 0.3f, точка.z * 0.07f) * 2 - 1 : 0;
        float скорость = _скорость * (1 + шум * _порывы);
        if (скорость <= 0 || _качество == КачествоВетра.СвободныйПоток || _дальностьПроверки <= 0) return dir * скорость;
        PhysicsScene сцена = gameObject.scene.GetPhysicsScene();
        if (!сцена.IsValid()) return dir * скорость;

        int число;
        bool обтекание = _качество == КачествоВетра.Обтекание;
        while (true)
        {
            число = обтекание
                ? сцена.SphereCast(точка, _радиусОбтекания, -dir, попадания, _дальностьПроверки, _препятствия, QueryTriggerInteraction.Ignore)
                : сцена.Raycast(точка, -dir, попадания, _дальностьПроверки, _препятствия, QueryTriggerInteraction.Ignore);
            if (число < попадания.Length) break;
            System.Array.Resize(ref попадания, попадания.Length * 2);
        }

        float доля = 1, изгиб = 0;
        Vector3 отклонение = Vector3.zero;
        Vector3 бок = Vector3.Cross(Vector3.up, dir);
        if (бок.sqrMagnitude < 0.0001f) бок = Vector3.right;
        бок.Normalize();
        Vector3 верх = Vector3.Cross(dir, бок).normalized;
        void Учесть(Collider c, float расстояние, bool перекрыт)
        {
            Bounds b = c.bounds;
            float ширина = 2 * Проекция(b.extents, бок), высота = 2 * Проекция(b.extents, верх);
            float размер = Mathf.Max(0.25f, Mathf.Sqrt(ширина * высота));
            float восстановление = Mathf.Min(_дальностьПроверки, 4 * размер);
            if (перекрыт)
            {
                float t = Mathf.Clamp01(расстояние / Mathf.Max(0.01f, восстановление));
                t = t * t * (3 - 2 * t);
                доля = Mathf.Min(доля, 0.1f + 0.9f * t);
            }
            if (!обтекание) return;

            Vector3 отЦентра = точка - b.center;
            float s = Vector3.Dot(отЦентра, бок), u = Vector3.Dot(отЦентра, верх);
            float крайБок = Проекция(b.extents, бок) - Mathf.Abs(s);
            float крайВерх = Проекция(b.extents, верх) - Mathf.Abs(u);
            float край = Mathf.Min(крайБок, крайВерх);
            float вдоль = Mathf.Abs(Vector3.Dot(отЦентра, dir)) - Проекция(b.extents, dir);
            float влияние = Mathf.Exp(-Mathf.Max(0, вдоль) / Mathf.Max(0.5f, размер * 2))
                * Mathf.Exp(-Mathf.Abs(край) / Mathf.Max(_радиусОбтекания, размер * 0.35f));
            Vector3 наружу = крайБок < крайВерх ? бок * (s == 0 ? 0 : Mathf.Sign(s)) : верх * (u == 0 ? 0 : Mathf.Sign(u));
            if (влияние > изгиб) { изгиб = влияние; отклонение = наружу * влияние; }
        }

        for (int i = 0; i < число; i++)
        {
            Collider c = попадания[i].collider;
            if (!Преграда(c, исключить)) continue;
            if (!обтекание) { Учесть(c, попадания[i].distance, true); continue; }
            bool перекрыт = c.Raycast(new Ray(точка, -dir), out RaycastHit hit, _дальностьПроверки);
            Учесть(c, перекрыт ? hit.distance : попадания[i].distance, перекрыт);
        }
        if (обтекание)
        {
            while (true)
            {
                число = сцена.OverlapSphere(точка, _радиусОбтекания, рядом, _препятствия, QueryTriggerInteraction.Ignore);
                if (число < рядом.Length) break;
                System.Array.Resize(ref рядом, рядом.Length * 2);
            }
            for (int i = 0; i < число; i++)
            {
                Collider c = рядом[i];
                if (Преграда(c, исключить)) Учесть(c, 0, false);
            }
            // Малое поперечное возмущение появляется у края и в следе.
            float вихрь = _порывы > 0 && изгиб > 0 ? (Mathf.PerlinNoise(точка.x * 0.31f + Time.fixedTime * 0.7f, точка.z * 0.31f) * 2 - 1) * _порывы * изгиб : 0;
            dir = (dir + 0.8f * отклонение + верх * вихрь * 0.3f).normalized;
        }
        return dir * (скорость * доля);
    }

    static float Площадь(Collider c, Vector3 dir)
    {
        if (c is SphereCollider сфера)
        {
            Vector3 s = сфера.transform.lossyScale;
            float r = сфера.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            return Mathf.PI * r * r;
        }
        if (c is CapsuleCollider капсула)
        {
            Vector3 s = капсула.transform.lossyScale;
            int d = капсула.direction;
            float r = капсула.radius * Mathf.Max(Mathf.Abs(s[(d + 1) % 3]), Mathf.Abs(s[(d + 2) % 3]));
            float h = Mathf.Max(0, капсула.height * Mathf.Abs(s[d]) - 2 * r);
            Vector3 axis = капсула.transform.TransformDirection(d == 0 ? Vector3.right : d == 1 ? Vector3.up : Vector3.forward);
            float dot = Mathf.Clamp(Vector3.Dot(axis, dir), -1, 1);
            return Mathf.PI * r * r + 2 * r * h * Mathf.Sqrt(1 - dot * dot);
        }
        if (c is BoxCollider box)
        {
            Transform t = box.transform;
            Vector3 a = t.TransformVector(Vector3.right * box.size.x);
            Vector3 b = t.TransformVector(Vector3.up * box.size.y);
            Vector3 z = t.TransformVector(Vector3.forward * box.size.z);
            return Mathf.Abs(Vector3.Dot(dir, Vector3.Cross(a, b))) + Mathf.Abs(Vector3.Dot(dir, Vector3.Cross(b, z)))
                + Mathf.Abs(Vector3.Dot(dir, Vector3.Cross(z, a)));
        }
        Vector3 size = c.bounds.size;
        return Mathf.Abs(dir.x) * size.y * size.z + Mathf.Abs(dir.y) * size.x * size.z + Mathf.Abs(dir.z) * size.x * size.y;
    }

    bool ДействуетНа(Rigidbody тело) =>
        isActiveAndEnabled && gameObject.scene.GetPhysicsScene().Equals(тело.gameObject.scene.GetPhysicsScene()) &&
        (_слоиТел.value & (1 << тело.gameObject.layer)) != 0;

    static readonly float[] веса = { 0.2f, 0.2f, 0.2f, 0.2f, 0.2f };
    void FixedUpdate()
    {
        if (ведущий != this) return;
        if (Time.fixedTime >= обновитьПосле) ОбновитьТела();
        foreach (ТелоСцены запись in тела.Values)
        {
            Rigidbody тело = запись.тело;
            if (тело == null || тело.isKinematic || !тело.gameObject.activeInHierarchy) continue;
            Bounds bounds = new();
            bool есть = false;
            foreach (Collider c in запись.части)
            {
                if (c == null || !c.enabled || c.isTrigger || c.attachedRigidbody != тело) continue;
                if (!есть) { bounds = c.bounds; есть = true; } else bounds.Encapsulate(c.bounds);
            }
            if (!есть) continue;
            Vector3 исходный = Vector3.zero;
            int источников = 0;
            bool края = false, границаЗоны = false;
            float малыйРазмер = 0.25f;
            foreach (Ветер ветер in источники)
            {
                if (ветер == null || !ветер.ДействуетНа(тело) || !ветер.МожетКоснуться(bounds)) continue;
                исходный += (Vector3)ветер.направление * (float)ветер.скорость;
                источников++;
                края |= ветер._качество != КачествоВетра.СвободныйПоток || ветер._ограничитьЗоной;
                границаЗоны |= ветер._ограничитьЗоной;
                if (ветер._качество == КачествоВетра.Обтекание)
                    малыйРазмер = Mathf.Min(малыйРазмер, ветер._радиусОбтекания * 0.25f);
            }
            if (источников == 0) continue;
            Vector3 axis = исходный.sqrMagnitude > 0.0001f ? исходный.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(axis, side).normalized;
            // Для мелких тел пять почти совпадающих запросов дают мало новой
            // информации. Крупные тела и границы зон сохраняют пять проб.
            Vector3 size = bounds.size;
            bool малоеТело = !границаЗоны && Mathf.Max(size.x, Mathf.Max(size.y, size.z)) <= малыйРазмер;
            int samples = края && !малоеТело ? 5 : 1;
            for (int i = 0; i < samples; i++)
            {
                Vector3 p = bounds.center;
                if (i == 1) p += side * (0.7f * Проекция(bounds.extents, side));
                if (i == 2) p -= side * (0.7f * Проекция(bounds.extents, side));
                if (i == 3) p += up * (0.7f * Проекция(bounds.extents, up));
                if (i == 4) p -= up * (0.7f * Проекция(bounds.extents, up));
                Vector3 воздух = Vector3.zero;
                float cd = 0, предел = 0; int count = 0;
                foreach (Ветер ветер in источники)
                {
                    if (ветер == null || !ветер.ДействуетНа(тело) || !ветер.ВЗоне(p)) continue;
                    воздух += ветер.СкоростьВоздуха(p, тело);
                    cd += ветер._силаСопротивления; предел = Mathf.Max(предел, ветер._пределУскорения); count++;
                }
                if (count == 0) continue;
                cd /= count;
                Vector3 rel = воздух - тело.GetPointVelocity(p);
                float speed = rel.magnitude;
                if (speed < 0.0001f || cd <= 0) continue;
                Vector3 dir = rel / speed;
                float area = 0;
                foreach (Collider c in запись.части)
                    if (c != null && c.enabled && !c.isTrigger && c.attachedRigidbody == тело) area += Площадь(c, dir);
                float k = 0.5f * 1.225f * cd * area;
                // За шаг квадратичное сопротивление не меняет знак скорости.
                float force = k * speed * speed / (1 + k * speed * Time.fixedDeltaTime / тело.mass);
                force = Mathf.Min(force, тело.mass * предел) * (samples == 1 ? 1 : веса[i]);
                тело.AddForceAtPosition(dir * force, p, ForceMode.Force);
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.35f, 0.85f, 1);
        if (_ограничитьЗоной)
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, _размерЗоны);
            Gizmos.matrix = Matrix4x4.identity;
        }
        Vector3 конец = transform.position + (Vector3)направление * 3;
        Gizmos.DrawLine(transform.position, конец);
        Gizmos.DrawSphere(конец, 0.12f);
    }

#if UNITY_EDITOR
    [MenuItem("GameObject/Runity/3D/Окружение/Ветер", false, -766)]
    static void Создать(MenuCommand команда)
    {
        var объект = new GameObject("Ветер");
        RunityCustomObjects.РазместитьВИерархии(объект, команда.context as GameObject);
        Undo.RegisterCreatedObjectUndo(объект, "Создать ветер");
        объект.AddComponent<Ветер>();
        Selection.activeGameObject = объект;
    }
#endif
}

#if UNITY_EDITOR
[CustomEditor(typeof(Ветер)), CanEditMultipleObjects]
internal class ВетерEditor : RunityEditor<Ветер>
{
    static readonly string[] режимы = { "Свободный поток", "Ветровая тень", "Обтекание" };
    protected override void Отрисовать()
    {
        НаправлениеПоле("Направление ветра", x => x.направление, x => x.скорость);
        Поле("Наклон ветра (°)", x => x.наклон, (t, v) => EditorGUILayout.Slider(t, v, -90, 90));
        ОсновноеЕсли(true, nameof(Ветер.порывы), nameof(Ветер.качество), nameof(Ветер.силаСопротивления));
        Поле("Порывы", x => x.порывы, (t, v) => EditorGUILayout.Slider(t, v, 0, 1));
        Поле("Режим потока", x => x.качество, (t, v) => (КачествоВетра)EditorGUILayout.Popup(t, (int)v, режимы));
        Поле("Ограничить зоной", x => x.ограничитьЗоной, (t, v) => EditorGUILayout.Toggle(t, v));
        if (ЕстьВыбранный(x => x.ограничитьЗоной))
            ПолеДля(x => x.ограничитьЗоной, "Размер зоны (м)", x => x.размерЗоны, (t, v) => EditorGUILayout.Vector3Field(t, v));
        Отметить(nameof(Ветер.размерЗоны));
        Поле("Сопротивление", x => x.силаСопротивления, (t, v) => EditorGUILayout.FloatField(t, v));

        Отметить("слоиТел", "препятствия", "дальностьПроверки", "радиусОбтекания", "пределУскорения");
    }

    protected override bool ЕстьДополнительныеНастройки => true;
    protected override void ОтрисоватьДополнительно()
    {
        Поле("Слои тел", x => x.слоиТел, ПолеСлоёв);
        Поле("Слои препятствий", x => x.препятствия, ПолеСлоёв);
        Поле("Дальность поиска (м)", x => x.дальностьПроверки, (t, v) => EditorGUILayout.FloatField(t, v));
        if (ЕстьВыбранный(x => x.качество == КачествоВетра.Обтекание))
            ПолеДля(x => x.качество == КачествоВетра.Обтекание, "Радиус обтекания (м)", x => x.радиусОбтекания, (t, v) => EditorGUILayout.FloatField(t, v));
        Поле("Предел ускорения (м/с²)", x => x.пределУскорения, (t, v) => EditorGUILayout.FloatField(t, v));
    }
}
#endif
