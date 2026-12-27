using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Лестница, лиана или канат: пока игрок внутри этой зоны, клавиши W и S поднимают и опускают его, а гравитация не тянет вниз.
/// Работает с Персонажем (3D) и с физическим телом 2D (Передвижение 2D). Нужен коллайдер-триггер
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Персонажи/Лестница", 106)]
public class Лестница : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable()
    {
        // Выключенная лестница отпускает всех, кто на ней
        foreach (GameObject кто in new List<GameObject>(лезут)) Отпустить(кто);
    }

    [SerializeField] Дробное _скоростьЛазания = 3;
    /// <summary>
    /// С какой скоростью игрок поднимается и спускается
    /// </summary>
    public Дробное скоростьЛазания { get => _скоростьЛазания; set => _скоростьЛазания = value; }

    [SerializeField] Теги _теги = new Теги("Player");
    /// <summary>
    /// Кто может лазить. По умолчанию - игрок
    /// </summary>
    public Теги теги => _теги;

    readonly List<GameObject> лезут = new List<GameObject>();
    readonly Dictionary<Rigidbody2D, float> гравитация2D = new Dictionary<Rigidbody2D, float>();

    void Reset()
    {
        if (TryGetComponent(out Collider коллайдер)) коллайдер.isTrigger = true;
        if (TryGetComponent(out Collider2D коллайдер2D)) коллайдер2D.isTrigger = true;
    }

    static GameObject Владелец(Component коллайдер, Rigidbody тело, Rigidbody2D тело2D) =>
        тело != null ? тело.gameObject : тело2D != null ? тело2D.gameObject : коллайдер.gameObject;

    void OnTriggerEnter(Collider other) => Взять(Владелец(other, other.attachedRigidbody, null));
    void OnTriggerExit(Collider other) => Отпустить(Владелец(other, other.attachedRigidbody, null));
    void OnTriggerEnter2D(Collider2D other) => Взять(Владелец(other, null, other.attachedRigidbody));
    void OnTriggerExit2D(Collider2D other) => Отпустить(Владелец(other, null, other.attachedRigidbody));

    void Взять(GameObject кто)
    {
        if (кто == null || лезут.Contains(кто) || !_теги.Подходит(кто)) return;
        лезут.Add(кто);
        if (кто.TryGetComponent(out Персонаж персонаж)) персонаж.лестница = this;
        if (кто.TryGetComponent(out Rigidbody2D тело2D) && !гравитация2D.ContainsKey(тело2D))
        {
            гравитация2D[тело2D] = тело2D.gravityScale;
            тело2D.gravityScale = 0;
            тело2D.linearVelocityY = 0;
        }
    }

    void Отпустить(GameObject кто)
    {
        if (кто == null || !лезут.Remove(кто)) return;
        if (кто.TryGetComponent(out Персонаж персонаж) && персонаж.лестница == this) персонаж.лестница = null;
        if (кто.TryGetComponent(out Rigidbody2D тело2D) && гравитация2D.TryGetValue(тело2D, out float была))
        {
            тело2D.gravityScale = была;
            гравитация2D.Remove(тело2D);
        }
    }

    // Скорость лазания для клавиш W и S (или стрелок). Пока идёт разговор или пауза - на месте
    internal float СкоростьПоКлавишам() => !Управление.игрокУправляет ? 0
        : ((Управление.вперёдУдерживается ? 1 : 0) - (Управление.назадУдерживается ? 1 : 0)) * (float)скоростьЛазания;

    void FixedUpdate()
    {
        лезут.RemoveAll(кто => кто == null);
        // Клавиша W на лестнице лезет, а не прыгает - и ещё немного после того, как игрок с неё сошёл
        foreach (GameObject кто in лезут)
            if (кто.TryGetComponent(out Прыжок прыжок)) прыжок.лестницаДо = Time.time + 0.3f;
        foreach (KeyValuePair<Rigidbody2D, float> пара in гравитация2D)
            if (пара.Key != null) пара.Key.linearVelocityY = СкоростьПоКлавишам();
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Лестница))]
internal class ЛестницаEditor : RunityEditor<Лестница>
{
    protected override void Отрисовать()
    {

        bool ЕстьТриггер(Лестница x) =>
            System.Array.Exists(x.GetComponents<Collider>(), c => c.enabled && c.isTrigger) ||
            System.Array.Exists(x.GetComponents<Collider2D>(), c => c.enabled && c.isTrigger);
        if (ЕстьВыбранный(x => !ЕстьТриггер(x)))
            Текст("Добавьте включённый коллайдер на всю высоту лестницы и включите у него «Триггер».", MessageType.Warning);

        Пробел();

        Поле("Скорость лазания (м/с)", x => x.скоростьЛазания, (title, value) => EditorGUILayout.FloatField(title, value));
        ОтобразитьТеги("Кто лазит", "_теги");
    }
}
#endif
