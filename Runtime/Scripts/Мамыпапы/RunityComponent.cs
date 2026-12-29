using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Unity.Mathematics;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

public class RunityComponent : Компонент
{
    //protected Флажок вРедакторе => !Application.isPlaying;

    public Component оригинальныйКомпонент { get; protected set; }

    protected TAsset НайтиАссет<TAsset>(string guid) where TAsset : UnityEngine.Object
    {
        #if UNITY_EDITOR
        return AssetDatabase.LoadAssetAtPath<TAsset>(AssetDatabase.GUIDToAssetPath(guid));
#else
        return null;
#endif
    }

    // Компонент, который тоже зависит от оригинала
    //protected Component twinComponent;

    protected virtual void OnEnable()
    {
        if (оригинальныйКомпонент == null) return;
        if (оригинальныйКомпонент is Behaviour behaviour)
            behaviour.enabled = true;
        else if (оригинальныйКомпонент is Renderer renderer)
            renderer.enabled = true;
        else if (оригинальныйКомпонент is Collider collider)
            collider.enabled = true;
        else
            Консоль.НапечататьПредупреждение("Пустое OnEnable", this);
    }
    protected virtual void OnDisable()
    {
        if (оригинальныйКомпонент == null) return;
        if (оригинальныйКомпонент is Behaviour behaviour)
            behaviour.enabled = false;
        else if (оригинальныйКомпонент is Renderer renderer)
            renderer.enabled = false;
        else if (оригинальныйКомпонент is Collider collider)
            collider.enabled = false;
        else
            Консоль.НапечататьПредупреждение("Пустое OnDisable", this);
    }
    /*protected virtual void OnDestroy()
    {
        if (оригинальныйКомпонент == null) return;
        if (gameObject == null) return;
#if !UNITY_EDITOR
        Destroy(оригинальныйКомпонент, .1f);
#endif
#if UNITY_EDITOR
        print(gameObject);
        gameObject.AddComponent<ComponentKiller>().SetTargets((twinComponent, оригинальныйКомпонент));
#endif
    }*/
}

#if UNITY_EDITOR
/// <summary>Разрешает редактору проверять сеттеры типа на временном объекте. Применяйте только к сеттерам без внешних эффектов.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class РазрешитьПроверкуСвязейAttribute : Attribute { }

// Узнаёт, какие настройки компонентов Unity меняет каждое свойство компонента Runity. Для этого один раз на каждый тип
// создаётся невидимый объект, свойства по очереди меняются, и смотрится, что изменилось у компонентов Unity
internal static class СвязиСUnity
{
    static readonly System.Collections.Generic.Dictionary<Type, System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<string>>> кэш =
        new System.Collections.Generic.Dictionary<Type, System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<string>>>();

    // Свойства, которые при изменении создают файлы в проекте - их не трогаем
    static readonly System.Collections.Generic.HashSet<string> опасные = new System.Collections.Generic.HashSet<string> { "Камера.отрисовка" };

    public static System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<string>> Связи(Type тип)
    {
        if (кэш.TryGetValue(тип, out var готовые)) return готовые;
        var связи = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<string>>();
        кэш[тип] = связи;
        // Для штатных типов используем известные пути Unity без вызова сеттеров.
        if (тип == typeof(Спрайтер))
        {
            void Связать(string поле, params string[] пути) =>
                связи[поле] = new System.Collections.Generic.HashSet<string>(пути.Select(п => "SpriteRenderer|" + п));
            Связать(nameof(Спрайтер.спрайт), "m_Sprite");
            Связать(nameof(Спрайтер.цвет), "m_Color");
            Связать(nameof(Спрайтер.отзеркалитьГоризонтально), "m_FlipX");
            Связать(nameof(Спрайтер.отзеркалитьВертикально), "m_FlipY");
            Связать(nameof(Спрайтер.режим), "m_DrawMode");
            Связать(nameof(Спрайтер.размер), "m_Size");
            Связать(nameof(Спрайтер.целыеКусочкиПлитки), "m_TileMode");
            return связи;
        }
        if (тип == typeof(Частицы))
        {
            void Связать(string поле, params string[] пути) =>
                связи[поле] = new System.Collections.Generic.HashSet<string>(пути.Select(п => "ParticleSystem|" + п));
            Связать(nameof(Частицы.цвет), "InitialModule.startColor");
            Связать(nameof(Частицы.размер), "InitialModule.startSize");
            Связать(nameof(Частицы.скорость), "InitialModule.startSpeed");
            Связать(nameof(Частицы.времяЖизни), "InitialModule.startLifetime");
            Связать(nameof(Частицы.количествоВСекунду), "EmissionModule.rateOverTime");
            Связать(nameof(Частицы.гравитация), "InitialModule.gravityModifier");
            Связать(nameof(Частицы.повторять), "looping");
            Связать(nameof(Частицы.играетНаСтарте), "playOnAwake");
            Связать(nameof(Частицы.оставлятьШлейф), "moveWithTransform");
            return связи;
        }
        // Мотор и пределы шарнира содержат несколько независимых настроек.
        // Связываем отдельные части, чтобы остальные оставались в «Прочем».
        if (тип == typeof(Шарнир) || тип == typeof(Шарнир2D))
        {
            string оригинал = тип == typeof(Шарнир) ? "HingeJoint" : "HingeJoint2D";
            void Связать(string поле, string путь) => связи[поле] = new() { оригинал + "|" + путь };
            if (тип == typeof(Шарнир))
            {
                Связать(nameof(Шарнир.скоростьМотора), "m_Motor.targetVelocity");
                Связать(nameof(Шарнир.силаМотора), "m_Motor.force");
                Связать(nameof(Шарнир.минимальныйУгол), "m_Limits.min");
                Связать(nameof(Шарнир.максимальныйУгол), "m_Limits.max");
            }
            else
            {
                Связать(nameof(Шарнир2D.скоростьМотора), "m_Motor.m_MotorSpeed");
                Связать(nameof(Шарнир2D.силаМотора), "m_Motor.m_MaximumMotorForce");
                Связать(nameof(Шарнир2D.минимальныйУгол), "m_AngleLimits.m_LowerAngle");
                Связать(nameof(Шарнир2D.максимальныйУгол), "m_AngleLimits.m_UpperAngle");
            }
            return связи;
        }
        if (тип == typeof(Камера))
        {
            void Связать(string поле, params string[] пути) =>
                связи[поле] = new System.Collections.Generic.HashSet<string>(пути.Select(п => "Camera|" + п));
            Связать(nameof(Камера.перспектива), "m_Orthographic");
            Связать(nameof(Камера.размер), "m_OrthographicSize");
            Связать(nameof(Камера.близостьОтрисовки), "m_NearClipPlane");
            Связать(nameof(Камера.дальностьОтрисовки), "m_FarClipPlane");
            Связать(nameof(Камера.уголОбзора), "m_FieldOfView");
            Связать(nameof(Камера.слои), "m_CullingMask", "m_CullingMask.m_Bits");
            Связать(nameof(Камера.порядок), "m_Depth");
            Связать(nameof(Камера.областьЭкрана), "m_NormalizedViewPortRect");
            Связать(nameof(Камера.залитьФонЦветом), "m_ClearFlags");
            Связать(nameof(Камера.фоновыйЦвет), "m_BackGroundColor");
            return связи;
        }
        if (тип == typeof(Свет))
        {
            void Связать(string поле, params string[] пути) =>
                связи[поле] = new System.Collections.Generic.HashSet<string>(пути.Select(п => "Light|" + п));
            Связать(nameof(Свет.тип), "m_Type");
            Связать(nameof(Свет.цвет), "m_Color");
            Связать(nameof(Свет.яркость), "m_Intensity");
            Связать(nameof(Свет.дальность), "m_Range");
            Связать(nameof(Свет.уголКонуса), "m_SpotAngle");
            Связать("уголПрожектора", "m_SpotAngle");
            Связать(nameof(Свет.тени), "m_Shadows.m_Type");
            return связи;
        }
        // Эти свойства уже показаны в основном инспекторе физического тела.
        // Имена соответствуют сериализованным полям Rigidbody в Unity.
        if (тип == typeof(ФизическоеТело))
        {
            связи[nameof(ФизическоеТело.подчиняетсяФизике)] = new() { "Rigidbody|m_IsKinematic" };
            связи[nameof(ФизическоеТело.замедлениеПриДвижении)] = new() { "Rigidbody|m_LinearDamping", "Rigidbody|m_Drag", "Rigidbody|m_LinearDrag" };
            связи[nameof(ФизическоеТело.замедлениеПриВращении)] = new() { "Rigidbody|m_AngularDamping", "Rigidbody|m_AngularDrag" };
            связи[nameof(ФизическоеТело.масса)] = new() { "Rigidbody|m_Mass" };
            связи[nameof(ФизическоеТело.гравитация)] = new() { "Rigidbody|m_UseGravity" };
            связи[nameof(ФизическоеТело.центрТяжести)] = new() { "Rigidbody|m_CenterOfMass" };
            связи[nameof(ФизическоеТело.автоЦентрТяжести)] = new() { "Rigidbody|m_ImplicitCom" };
            return связи;
        }
        if (тип == typeof(ФизическоеТело2D))
        {
            связи[nameof(ФизическоеТело2D.замедлениеПриДвижении)] = new() { "Rigidbody2D|m_LinearDamping", "Rigidbody2D|m_LinearDrag", "Rigidbody2D|m_Drag" };
            связи[nameof(ФизическоеТело2D.замедлениеПриВращении)] = new() { "Rigidbody2D|m_AngularDamping", "Rigidbody2D|m_AngularDrag" };
            связи[nameof(ФизическоеТело2D.материал)] = new() { "Rigidbody2D|m_Material" };
            связи[nameof(ФизическоеТело2D.масса)] = new() { "Rigidbody2D|m_Mass" };
            связи[nameof(ФизическоеТело2D.гравитация)] = new() { "Rigidbody2D|m_GravityScale" };
            связи[nameof(ФизическоеТело2D.режим)] = new() { "Rigidbody2D|m_BodyType" };
            return связи;
        }
        // Произвольный сеттер может менять общие объекты или файлы. Без явного разрешения его не вызываем.
        if (!Attribute.IsDefined(тип, typeof(РазрешитьПроверкуСвязейAttribute), false)) return связи;
        // Компонент может запомнить себя в статическом поле (например, главная камера) - потом вернём как было
        var статические = new System.Collections.Generic.List<(FieldInfo поле, object значение)>();
        for (Type т = тип; т != null && т != typeof(MonoBehaviour); т = т.BaseType)
            foreach (FieldInfo поле in т.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (!поле.IsInitOnly && !поле.IsLiteral) статические.Add((поле, поле.GetValue(null)));
        GameObject проба = new GameObject("Runity проба") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            Component компонент = проба.AddComponent(тип);
            if (компонент == null) return связи;
            var было = Снимок(проба);
            foreach (PropertyInfo свойство in тип.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!свойство.CanRead || !свойство.CanWrite || свойство.GetIndexParameters().Length > 0 || свойство.GetSetMethod() == null) continue;
                if (свойство.DeclaringType == typeof(RunityComponent) || !typeof(RunityComponent).IsAssignableFrom(свойство.DeclaringType)) continue;
                if (опасные.Contains(тип.Name + "." + свойство.Name)) continue;
                foreach (int попытка in new[] { 0, 1 })
                {
                    try
                    {
                        object старое = свойство.GetValue(компонент);
                        object новое = Другое(старое, свойство.PropertyType, попытка);
                        if (новое == null) break;
                        свойство.SetValue(компонент, новое);
                    }
                    catch (Exception) { break; }
                    var стало = Снимок(проба);
                    System.Collections.Generic.HashSet<string> изменённые = new System.Collections.Generic.HashSet<string>();
                    foreach (var пара in стало)
                        if (!было.TryGetValue(пара.Key, out string прежнее) || прежнее != пара.Value) ДобавитьСРодителями(изменённые, пара.Key);
                    было = стало;
                    if (изменённые.Count == 0) continue;
                    связи[свойство.Name] = изменённые;
                    break;
                }
            }
        }
        catch (Exception) { }
        finally
        {
            UnityEngine.Object.DestroyImmediate(проба);
            foreach (var (поле, значение) in статические)
            {
                try { поле.SetValue(null, значение); } catch (Exception) { }
            }
        }
        return связи;
    }

    static void ДобавитьСРодителями(System.Collections.Generic.HashSet<string> куда, string ключ) => куда.Add(ключ);

    // Значения всех настроек компонентов Unity на объекте
    static System.Collections.Generic.Dictionary<string, string> Снимок(GameObject объект)
    {
        var снимок = new System.Collections.Generic.Dictionary<string, string>();
        foreach (Component чужой in объект.GetComponents<Component>())
        {
            if (чужой == null || чужой is Transform || чужой is Компонент) continue;
            SerializedObject данные = new SerializedObject(чужой);
            SerializedProperty п = данные.GetIterator();
            for (bool есть = п.Next(true); есть; есть = п.Next(true))
            {
                if (п.isArray && п.propertyType != SerializedPropertyType.String) continue;
                string значение = п.propertyType switch
                {
                    SerializedPropertyType.Integer => п.longValue.ToString(),
                    SerializedPropertyType.Boolean => п.boolValue.ToString(),
                    SerializedPropertyType.Float => п.doubleValue.ToString("R"),
                    SerializedPropertyType.String => п.stringValue,
                    SerializedPropertyType.Enum => п.intValue.ToString(),
                    SerializedPropertyType.ObjectReference => п.objectReferenceValue != null ? п.objectReferenceValue.GetHashCode().ToString() : "-",
                    SerializedPropertyType.LayerMask => п.intValue.ToString(),
                    _ => null
                };
                if (значение != null) снимок[чужой.GetType().Name + "|" + п.propertyPath] = значение;
            }
        }
        return снимок;
    }

    // Чуть другое значение того же типа. Вторая попытка - в другую сторону, если первую не пустило ограничение
    static object Другое(object старое, Type тип, int попытка)
    {
        double сдвиг = попытка == 0 ? 0.37 : -0.29;
        if (тип == typeof(bool)) return !(bool)старое;
        if (тип == typeof(float)) return (float)((float)старое + сдвиг);
        if (тип == typeof(double)) return (double)старое + сдвиг;
        if (тип == typeof(int)) return (int)старое + (попытка == 0 ? 1 : -1);
        if (тип.IsEnum)
        {
            Array значения = Enum.GetValues(тип);
            if (значения.Length < 2) return null;
            int где = Array.IndexOf(значения, старое);
            return значения.GetValue((где + (попытка == 0 ? 1 : значения.Length - 1)) % значения.Length);
        }
        if (тип == typeof(Color)) { Color ц = (Color)старое; return new Color(1 - ц.r, 1 - ц.g, 1 - ц.b, попытка == 0 ? ц.a : 1 - ц.a); }
        if (тип == typeof(Vector2)) return (Vector2)старое + Vector2.one * (float)сдвиг;
        if (тип == typeof(Vector3)) return (Vector3)старое + Vector3.one * (float)сдвиг;
        // Типы Runity (Флажок, Дробное, Число, Направление): через их превращение в обычный тип и обратно
        foreach (Type обычный in new[] { typeof(bool), typeof(double), typeof(float), typeof(int), typeof(Vector3), typeof(Vector2), typeof(Color) })
        {
            MethodInfo туда = Превращение(тип, тип, обычный), обратно = Превращение(тип, обычный, тип);
            if (туда == null || обратно == null) continue;
            object новое = Другое(туда.Invoke(null, new[] { старое }), обычный, попытка);
            return новое == null ? null : обратно.Invoke(null, new[] { новое });
        }
        return null;
    }

    static MethodInfo Превращение(Type где, Type из, Type в) => где.GetMethods(BindingFlags.Public | BindingFlags.Static)
        .FirstOrDefault(м => м.Name == "op_Implicit" && м.ReturnType == в && м.GetParameters().Length == 1 && м.GetParameters()[0].ParameterType == из);
}

internal abstract class RunityEditor<T> : Editor where T : RunityComponent
{
    readonly System.Collections.Generic.Dictionary<string, float> шириныСобытий = new();

    /// <summary>
    /// Здесь каждый компонент рисует свои поля. Справка добавляется под ними автоматически
    /// </summary>
    protected abstract void Отрисовать();

    // Поля, события и кнопки, которые уже нарисованы в инспекторе. Их не нужно повторять в "Скрытом"
    readonly System.Collections.Generic.HashSet<string> видимые = new System.Collections.Generic.HashSet<string>();
    readonly System.Collections.Generic.HashSet<string> отрисованныеПоля = new();
    readonly System.Collections.Generic.List<Action> дополнительныеПоля = new();
    bool рисуемПрочее;
    readonly System.Collections.Generic.HashSet<string> главноеСейчас = new();
    Func<T, bool> областьВыбора;

    // Редактируем зависимые поля только у объектов, для которых они применимы.
    protected void ДляВыбранных(Func<T, bool> условие, Action действие)
    {
        Func<T, bool> прежнее = областьВыбора;
        областьВыбора = прежнее == null ? условие : объект => прежнее(объект) && условие(объект);
        try { действие(); }
        finally { областьВыбора = прежнее; }
    }

    bool ВОбласти(T объект) => областьВыбора == null || областьВыбора(объект);

    protected void ПолеДля<TValue>(Func<T, bool> условие, string title,
        Expression<Func<T, TValue>> свойство, Func<GUIContent, TValue, TValue> редактор)
        => ДляВыбранных(условие, () => Поле(title, свойство, редактор));

    protected void СинхрополеДля<TValue>(Func<T, bool> условие, string title,
        Expression<Func<T, TValue>> свойство, Func<GUIContent, TValue, TValue> редактор)
        => ДляВыбранных(условие, () => Синхрополе(title, свойство, редактор));


    // При смешанном выборе показываем объединение применимых настроек.
    protected bool ЕстьВыбранный(Func<T, bool> условие)
    {
        foreach (UnityEngine.Object объект in targets)
            if (объект is T выбранный && ВОбласти(выбранный) && условие(выбранный)) return true;
        return false;
    }

    // Дополнительное поле становится основным, когда оно участвует в текущей задаче.
    protected void ОсновноеЕсли(bool условие, params string[] имена)
    {
        if (условие)
            foreach (string имя in имена) главноеСейчас.Add(имя.TrimStart('_'));
    }

    void ВРежимеПрочего(Action действие)
    {
        bool прежнийРежим = рисуемПрочее;
        рисуемПрочее = true;
        try { действие(); }
        finally { рисуемПрочее = прежнийРежим; }
    }

    bool ПеренестиВПрочее(string имя, Action нарисовать)
    {
        if (рисуемПрочее || главноеСейчас.Contains(имя.TrimStart('_')) ||
            !ПолитикаИнспектора.ВПрочем(target.GetType(), имя)) return false;
        видимые.Add(имя.TrimStart('_'));
        Func<T, bool> сохранённаяОбласть = областьВыбора;
        дополнительныеПоля.Add(() =>
        {
            Func<T, bool> прежняя = областьВыбора;
            областьВыбора = сохранённаяОбласть;
            try { ВРежимеПрочего(нарисовать); }
            finally { областьВыбора = прежняя; }
        });
        return true;
    }

    float измереннаяШиринаИнспектора, ожидаемаяШиринаИнспектора;
    protected float ШиринаИнспектора => измереннаяШиринаИнспектора > 40
        ? измереннаяШиринаИнспектора : Mathf.Max(40, EditorGUIUtility.currentViewWidth - 40 - EditorGUI.indentLevel * 15);

    public sealed override void OnInspectorGUI()
    {
        serializedObject.UpdateIfRequiredOrScript();
        видимые.Clear();
        отрисованныеПоля.Clear();
        дополнительныеПоля.Clear();
        главноеСейчас.Clear();
        // Unity defaults to a fixed label width. Restore the caller's GUI state.
        float прежняяШирина = EditorGUIUtility.labelWidth;
        Rect замер = EditorGUILayout.GetControlRect(false, 0, GUILayout.ExpandWidth(true));
        // Layout и Repaint должны использовать один план. Новый замер
        // применяется только в начале следующего прохода Layout.
        if (Event.current.type == EventType.Layout && ожидаемаяШиринаИнспектора > 40)
            измереннаяШиринаИнспектора = ожидаемаяШиринаИнспектора;
        if (Event.current.type == EventType.Repaint && замер.width > 40 &&
            Mathf.Abs(ожидаемаяШиринаИнспектора - замер.width) > .5f)
        {
            ожидаемаяШиринаИнспектора = замер.width;
            Repaint();
        }
        float доступно = измереннаяШиринаИнспектора > 40 ? измереннаяШиринаИнспектора :
            Mathf.Max(40, EditorGUIUtility.currentViewWidth - 40 - EditorGUI.indentLevel * 15);
        EditorGUIUtility.labelWidth = Mathf.Clamp(доступно * .45f, 64, 280);
        try
        {
            Отрисовать();
            // Прочее перечитывает SerializedObject. Сохраняем поля, которые
            // специализированный инспектор нарисовал после блока событий.
            serializedObject.ApplyModifiedProperties();
            Пробел();
            ОтрисоватьПрочее();
            Справка.ОтобразитьВИнспекторе(target.GetType(), видимые);
        }
        finally { EditorGUIUtility.labelWidth = прежняяШирина; }
    }

    // Три уровня настроек: сверху - главное (рисует сам компонент), в «Прочем» - все остальные настройки этого компонента
    // и компонентов Unity, на которых он построен, а в «Скрытом» - то, что доступно только из кода и событий
    readonly System.Collections.Generic.Dictionary<Type, Editor> встроенные = new System.Collections.Generic.Dictionary<Type, Editor>();

    // Эти компоненты Unity слишком сложные для простого списка настроек - для них показывается их собственный инспектор
    static readonly System.Collections.Generic.HashSet<string> сложные = new System.Collections.Generic.HashSet<string> { "ParticleSystem", "Animator", "PlayerInput", "NetworkManager", "UnityTransport", "NetworkObject", "VideoPlayer", "TilemapRenderer" };

    protected virtual bool ЕстьДополнительныеНастройки => false;
    protected virtual void ОтрисоватьДополнительно() { }

    void ОтрисоватьПрочее()
    {
        СохранитьИПеречитать();
        System.Collections.Generic.List<SerializedProperty> свои = new System.Collections.Generic.List<SerializedProperty>();
        SerializedProperty свойство = serializedObject.GetIterator();
        for (bool есть = свойство.NextVisible(true); есть; есть = свойство.NextVisible(false))
        {
            // Настройка, для которой нет вызова редактора, всё равно доступна в «Прочее».
            if (!ПоказыватьСвоёПоле(target.GetType(), свойство.name, видимые)) continue;
            свои.Add(свойство.Copy());
        }

        var занятые = ЗанятыеНастройки();
        var оригиналы = СобратьОригиналы(занятые);
        if (свои.Count == 0 && оригиналы.Count == 0 && дополнительныеПоля.Count == 0 && !ЕстьДополнительныеНастройки) return;

        string ключ = "Runity.Прочее." + target.GetType().Name;
        bool открыто = SessionState.GetBool(ключ, false);
        bool новое = EditorGUILayout.Foldout(открыто, new GUIContent("Прочее", "Остальные настройки компонента и его основы Unity"), true);
        if (новое != открыто) SessionState.SetBool(ключ, новое);
        if (!новое)
        {
            foreach (var оригинал in оригиналы) оригинал.данные?.Dispose();
            return;
        }

        EditorGUI.indentLevel++;
        // Сначала рисуем явно заданные настройки. Только после этого известно,
        // какие сериализованные поля и настройки Unity ещё нужно показать.
        foreach (Action нарисовать in дополнительныеПоля) нарисовать();
        ВРежимеПрочего(ОтрисоватьДополнительно);
        if (дополнительныеПоля.Count > 0 || ЕстьДополнительныеНастройки)
        {
            foreach (var оригинал in оригиналы) оригинал.данные?.Dispose();
            занятые = ЗанятыеНастройки();
            оригиналы = СобратьОригиналы(занятые);
        }
        СохранитьИПеречитать();
        foreach (SerializedProperty поле in свои)
        {
            if (!ПоказыватьСвоёПоле(target.GetType(), поле.name, видимые) ||
                !отрисованныеПоля.Add(поле.propertyPath)) continue;
            string имя = поле.name.TrimStart('_');
            GUIContent подпись = Подпись(ПереводНастроек.ИзИмени(поле.name), имя);
            EditorGUILayout.PropertyField(поле, подпись, true);
        }
        serializedObject.ApplyModifiedProperties();
        foreach (var оригинал in оригиналы)
        {
            Type тип = оригинал.тип;
            var части = оригинал.части;
            Пробел();
            string русское = ОписаниеНастроек.Компонент(тип.Name) ?? (АналогиRunity.Аналог(тип) is Type аналог ? ObjectNames.NicifyVariableName(аналог.Name) : ObjectNames.NicifyVariableName(тип.Name));
            EditorGUILayout.LabelField(new GUIContent(русское, $"Настройки компонента Unity {тип.Name}, на котором построен этот компонент"), EditorStyles.boldLabel);
            if (оригинал.данные == null)
            {
                встроенные.TryGetValue(тип, out Editor редактор);
                Editor.CreateCachedEditor(части, null, ref редактор);
                встроенные[тип] = редактор;
                редактор.OnInspectorGUI();
                continue;
            }
            foreach (var настройка in оригинал.поля)
                НастройкаUnity(настройка, тип.Name, занятые);
            if (тип == typeof(ParticleSystem))
                EditorGUILayout.HelpBox("Остальные модули доступны в компоненте Particle System Unity на этом объекте.", MessageType.Info);
            оригинал.данные.ApplyModifiedProperties();
            оригинал.данные.Dispose();
        }
        EditorGUI.indentLevel--;
    }

    System.Collections.Generic.List<(Type тип, UnityEngine.Object[] части, SerializedObject данные, System.Collections.Generic.List<SerializedProperty> поля)> СобратьОригиналы(System.Collections.Generic.HashSet<string> занятые)
    {
        var оригиналы = new System.Collections.Generic.List<(Type тип, UnityEngine.Object[] части, SerializedObject данные, System.Collections.Generic.List<SerializedProperty> поля)>();
        foreach (Type тип in ТипыОригиналов())
        {
            UnityEngine.Object[] части = components.Select(к => (UnityEngine.Object)
                (тип.IsInstanceOfType(к.оригинальныйКомпонент) ? к.оригинальныйКомпонент : к.GetComponent(тип)))
                .Where(к => к != null).ToArray();
            if (части.Length == 0) continue;
            if (тип != typeof(ParticleSystem) && сложные.Contains(тип.Name) && !занятые.Any(ключ => ключ.StartsWith(тип.Name + "|", StringComparison.Ordinal)))
            {
                оригиналы.Add((тип, части, null, null));
                continue;
            }
            var данные = new SerializedObject(части);
            var поля = new System.Collections.Generic.List<SerializedProperty>();
            SerializedProperty настройка = данные.GetIterator();
            for (bool есть = настройка.NextVisible(true); есть; есть = настройка.NextVisible(false))
            {
                if (настройка.propertyPath == "m_Material" &&
                    (target is Коллайдер3D && typeof(Collider).IsAssignableFrom(тип) ||
                     target is Коллайдер2D && typeof(Collider2D).IsAssignableFrom(тип))) continue;
                if (ЕстьНастройкаUnity(настройка, тип.Name, занятые)) поля.Add(настройка.Copy());
            }
            if (поля.Count > 0) оригиналы.Add((тип, части, данные, поля));
            else данные.Dispose();
        }
        return оригиналы;
    }

    internal static bool ПоказыватьСвоёПоле(Type тип, string поле, System.Collections.Generic.IEnumerable<string> показанные) =>
        поле != "m_Script" && !показанные.Any(имя => СвязиИнспектора.СвоёПоле(тип, имя, поле));

    // Настройка компонента Unity с понятным русским названием и описанием. Составные настройки (цвета кнопки, пределы шарнира)
    // раскрываются по частям, чтобы и внутри всё было по-русски. События и списки рисуются как в Unity
    // Проверяем те же условия, что при рисовании, до создания заголовка.
    static bool ЕстьНастройкаUnity(SerializedProperty настройка, string компонент, System.Collections.Generic.HashSet<string> занятые)
    {
        // Модули частиц редактируются специализированным инспектором Unity.
        // Здесь показываем только простые общие настройки без повторения полей Runity.
        if (компонент == nameof(ParticleSystem) && !настройкиЧастиц.Contains(настройка.propertyPath)) return false;
        if (настройка.name == "m_Script" || настройка.name == "m_ObjectHideFlags" ||
            (компонент == "AudioListener" && настройка.name == "m_Enabled")) return false;
        string ключ = компонент + "|" + настройка.propertyPath;
        if (занятые.Contains(ключ) || ОписаниеНастроек.Найти(компонент, настройка.displayName).имя == null) return false;
        if (!СоставнаяНастройка(настройка)) return !занятые.Any(з => з.StartsWith(ключ + "."));
        var часть = настройка.Copy();
        var конец = настройка.GetEndProperty();
        for (bool есть = часть.NextVisible(true); есть && !SerializedProperty.EqualContents(часть, конец); есть = часть.NextVisible(false))
            if (ЕстьНастройкаUnity(часть, компонент, занятые)) return true;
        return false;
    }

    static readonly System.Collections.Generic.HashSet<string> настройкиЧастиц = new()
    {
        "lengthInSec", "simulationSpeed", "stopAction", "cullingMode", "prewarm",
        "useUnscaledTime", "autoRandomSeed", "randomSeed", "scalingMode"
    };

    static bool СоставнаяНастройка(SerializedProperty настройка) =>
        настройка.propertyType == SerializedPropertyType.Generic && !настройка.isArray && настройка.hasVisibleChildren
        && настройка.FindPropertyRelative("m_PersistentCalls") == null;

    void НастройкаUnity(SerializedProperty настройка, string компонент, System.Collections.Generic.HashSet<string> занятые)
    {
        // То, что уже показано среди главных полей компонента Runity, второй раз не показываем
        string ключ = компонент + "|" + настройка.propertyPath;
        if (!ЕстьНастройкаUnity(настройка, компонент, занятые)) return;
        var (имя, описание) = ОписаниеНастроек.Найти(компонент, настройка.displayName);
        if (имя == null) return;
        GUIContent подпись = new GUIContent(имя, описание);
        bool составная = СоставнаяНастройка(настройка);
        if (!составная)
        {
            // Вектор или цвет: его части (x, y, z) могли быть изменены главным полем
            if (занятые.Any(з => з.StartsWith(ключ + "."))) return;
            if (!НарисоватьАдаптивноеПоле(настройка, подпись, ключ))
                EditorGUILayout.PropertyField(настройка, подпись, true);
            return;
        }

        настройка.isExpanded = EditorGUILayout.Foldout(настройка.isExpanded, подпись, true);
        if (!настройка.isExpanded) return;
        EditorGUI.indentLevel++;
        SerializedProperty часть = настройка.Copy();
        SerializedProperty конец = настройка.GetEndProperty();
        for (bool есть = часть.NextVisible(true); есть && !SerializedProperty.EqualContents(часть, конец); есть = часть.NextVisible(false))
            НастройкаUnity(часть, компонент, занятые);
        EditorGUI.indentLevel--;
    }

    // Настройки Unity («Компонент|путь»), которые меняют уже нарисованные главные поля. Вместе с родительскими путями:
    // если главное поле меняет часть составной настройки, вся она тоже считается показанной, только если других частей нет
    System.Collections.Generic.HashSet<string> ЗанятыеНастройки()
    {
        System.Collections.Generic.HashSet<string> занятые = new System.Collections.Generic.HashSet<string>();
        var связи = СвязиСUnity.Связи(target.GetType());
        foreach (var связь in связи)
            if (видимые.Contains(связь.Key)) занятые.UnionWith(связь.Value);

        foreach (Type тип in ТипыОригиналов())
        {
            Component оригинал = тип.IsInstanceOfType(компонент.оригинальныйКомпонент)
                ? компонент.оригинальныйКомпонент : компонент.GetComponent(тип);
            if (оригинал == null) continue;
            using (var данные = new SerializedObject(оригинал))
            {
                SerializedProperty поле = данные.GetIterator();
                for (bool есть = поле.NextVisible(true); есть; есть = поле.NextVisible(
                    !поле.isArray && поле.propertyType == SerializedPropertyType.Generic && поле.hasVisibleChildren))
                    if (видимые.Any(имя => !связи.ContainsKey(имя) &&
                        СвязиИнспектора.НастройкаUnity(target.GetType(), имя, тип, поле.propertyPath)))
                        занятые.Add(тип.Name + "|" + поле.propertyPath);
            }
        }
        return занятые;
    }

    // Компоненты Unity, на которых построен этот компонент Runity: его оригинал и всё, что он требует
    System.Collections.Generic.List<Type> ТипыОригиналов()
    {
        System.Collections.Generic.List<Type> типы = new System.Collections.Generic.List<Type>();
        void Добавить(Component найденный)
        {
            if (найденный == null || найденный is Компонент || найденный is Transform || типы.Contains(найденный.GetType())) return;
            типы.Add(найденный.GetType());
        }

        Добавить(компонент.оригинальныйКомпонент);
        // У нескольких коллайдеров одного типа каждая обёртка имеет свой оригинал.
        if (компонент is Коллайдер3D || компонент is Коллайдер2D) return типы;
        foreach (RequireComponent требование in target.GetType().GetCustomAttributes(typeof(RequireComponent), true))
        {
            foreach (Type нужный in new[] { требование.m_Type0, требование.m_Type1, требование.m_Type2 })
                if (нужный != null) Добавить(компонент.GetComponent(нужный));
        }
        return типы;
    }

    void OnDisable()
    {
        foreach (Editor редактор in встроенные.Values) if (редактор != null) DestroyImmediate(редактор);
        встроенные.Clear();
    }

    /// <summary>
    /// Подпись поля со всплывающей подсказкой из комментария к члену класса
    /// </summary>
    protected GUIContent Подпись(string title, string имяЧлена)
    {
        видимые.Add(имяЧлена);
        Type тип = target.GetType();
        return ПолитикаИнспектора.Подпись(тип, имяЧлена, title, Справка.Описание(тип, имяЧлена));
    }

    /// <summary>
    /// Отмечает члены класса, нарисованные вручную, чтобы они не попали в "Скрытое"
    /// </summary>
    protected void Отметить(params string[] имена)
    {
        foreach (string имя in имена) видимые.Add(имя);
    }

    /// <summary>
    /// Кнопка, которая вызывает метод у всех выделенных компонентов. Подсказка берётся из описания метода
    /// </summary>
    protected void Кнопка(string message, Expression<Action<T>> метод)
    {
        string имя = ((MethodCallExpression)метод.Body).Method.Name;
        if (GUILayout.Button(Подпись(message, имя)))
        {
            Action<T> вызов = метод.Compile();
            foreach (T component in components)
            {
                Undo.RecordObject(component, message);
                вызов(component);
                EditorUtility.SetDirty(component);
            }
        }
    }

    protected TAsset НайтиАссет<TAsset>(string guid) where TAsset : UnityEngine.Object
    {
        #if UNITY_EDITOR
        return AssetDatabase.LoadAssetAtPath<TAsset>(AssetDatabase.GUIDToAssetPath(guid));
#else
        return null;
#endif
    }

    protected void Текст(string message, MessageType type = MessageType.None)
    {
        EditorGUILayout.HelpBox(message, type);
    }

    protected void ПредупреждениеПроУправление()
    {
        // Управление создаётся само при запуске игры, поэтому предупреждать не о чем

    }

    protected void Кнопка(string message, Action callback)
    {
        MethodInfo метод = callback.Method;
        bool методКомпонента = !метод.Name.Contains("<") && метод.DeclaringType.IsAssignableFrom(target.GetType());
        GUIContent подпись = методКомпонента ? Подпись(message, метод.Name) : new GUIContent(message);

        if (GUILayout.Button(подпись))
        {
            callback();
        }
    }

    /// <summary>
    /// Кнопка для статического метода. Подсказка берётся из описания метода с указанным именем
    /// </summary>
    protected void КнопкаМетода(string message, string имяМетода, Action callback)
    {
        if (GUILayout.Button(Подпись(message, имяМетода)))
        {
            callback();
        }
    }

    protected void Кнопка(string message, string tooltip, Action callback)
    {
        if (GUILayout.Button(new GUIContent(message, tooltip)))
        {
            callback();
        }
    }

    protected bool МиниКнопка(string message, string tooltip)
    {
        return GUILayout.Button(new GUIContent(message, tooltip), EditorStyles.miniButton, GUILayout.Width(25));
    }

    protected void МиниКнопка(string message, string tooltip, Action callback)
    {
        if (GUILayout.Button(new GUIContent(message, tooltip), EditorStyles.miniButton, GUILayout.Width(25)))
        {
            callback();
        }
    }

    protected void Пробел()
    {
        EditorGUILayout.Space();
    }

    protected void Пробел(float ширина)
    {
        EditorGUILayout.Space(ширина);
    }

    // Поле принимает материал Unity и содержащий его ассет Runity.
    protected Material ПолеМатериала(GUIContent title, Material value)
    {
        string path = value != null ? AssetDatabase.GetAssetPath(value) : null;
        UnityEngine.Object owner = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadMainAssetAtPath(path);
        UnityEngine.Object shown = owner is Материал ? owner : value;
        UnityEngine.Object next = EditorGUILayout.ObjectField(title, shown, typeof(UnityEngine.Object), false);
        if (next is Материал runity) return runity.оригинал != null ? runity.оригинал : value;
        return next == null ? null : next as Material ?? value;
    }

    // Поле материала коллайдера: принимает и физический материал Unity, и Физический Материал Runity
    protected PhysicsMaterial ПолеФизическогоМатериала(GUIContent title, PhysicsMaterial value)
    {
        UnityEngine.Object новое = EditorGUILayout.ObjectField(title, ВладелецМатериала(value), typeof(UnityEngine.Object), false);
        if (новое is ФизическийМатериал русский) return русский.для3D;
        return новое == null ? null : новое as PhysicsMaterial ?? value;
    }

    protected PhysicsMaterial2D ПолеФизическогоМатериала2D(GUIContent title, PhysicsMaterial2D value)
    {
        UnityEngine.Object новое = EditorGUILayout.ObjectField(title, ВладелецМатериала(value), typeof(UnityEngine.Object), false);
        if (новое is ФизическийМатериал русский) return русский.для2D;
        return новое == null ? null : новое as PhysicsMaterial2D ?? value;
    }

    // Если материал Unity лежит внутри Физического Материала Runity, в поле показывается сам Физический Материал
    static UnityEngine.Object ВладелецМатериала(UnityEngine.Object материал)
    {
        if (материал == null) return null;
        string путь = AssetDatabase.GetAssetPath(материал);
        UnityEngine.Object главный = string.IsNullOrEmpty(путь) ? null : AssetDatabase.LoadMainAssetAtPath(путь);
        return главный is ФизическийМатериал ? главный : материал;
    }

    protected TObj ПолеОбъекта<TObj>(GUIContent title, UnityEngine.Object obj, bool fromScene = false) where TObj : UnityEngine.Object
    {
        return (TObj)EditorGUILayout.ObjectField(title, obj, typeof(TObj), fromScene);
    }

    void СохранитьИПеречитать()
    {
        serializedObject.ApplyModifiedProperties();
        serializedObject.Update();
    }

    protected void НачатьСобытия() => СохранитьИПеречитать();

    protected void ОтобразитьСобытие(string отображаемоеНазвание, string названиеСобытия)
    {
        ОтобразитьСвойство(отображаемоеНазвание, названиеСобытия, true);
    }

    /// <summary>
    /// Рисует сериализованное поле или список полей стандартным способом Unity
    /// </summary>
    protected void ОтобразитьСвойство(string отображаемоеНазвание, string названиеПоля, bool событие = false)
    {
        if (ПеренестиВПрочее(названиеПоля, () =>
        {
            СохранитьИПеречитать();
            ОтобразитьСвойство(отображаемоеНазвание, названиеПоля, событие);
            serializedObject.ApplyModifiedProperties();
        })) return;
        if (!отрисованныеПоля.Add(названиеПоля)) return;
        видимые.Add(названиеПоля.TrimStart('_'));
        НарисоватьСвойство(serializedObject.FindProperty(названиеПоля), отображаемоеНазвание, названиеПоля, событие);
    }

    protected void ОтобразитьСвойствоДля(Func<T, bool> условие, string название, string поле, bool событие = false)
    {
        ДляВыбранных(условие, () =>
        {
            T[] выбранные = components;
            if (выбранные.Length == 0) return;
            if (выбранные.Length == targets.Length)
            {
                ОтобразитьСвойство(название, поле, событие);
                return;
            }
            if (!отрисованныеПоля.Add(поле)) return;
            видимые.Add(поле.TrimStart('_'));
            using var данные = new SerializedObject(выбранные.Cast<UnityEngine.Object>().ToArray());
            данные.Update();
            НарисоватьСвойство(данные.FindProperty(поле), название, поле, событие);
            данные.ApplyModifiedProperties();
        });
    }

    void НарисоватьСвойство(SerializedProperty поле, string отображаемоеНазвание, string названиеПоля, bool событие)
    {
        if (поле == null) return;
        var подпись = Подпись(отображаемоеНазвание, названиеПоля.TrimStart('_'));
        if (поле != null && событие)
        {
            // Width belongs to this editor instance. The same target can be
            // displayed in several inspectors with different available widths.
            var drawer = new СобытияDrawer();
            if (!шириныСобытий.TryGetValue(названиеПоля, out float ширина))
                ширина = Mathf.Max(40, EditorGUIUtility.currentViewWidth - 128 - EditorGUI.indentLevel * 15);
            using (new ПодписиЛогикиСобытия.ШиринаПоля(ширина))
            {
                float высота = drawer.GetPropertyHeight(поле, подпись);
                Rect rect = EditorGUILayout.GetControlRect(false, высота);
                if (Event.current.type != EventType.Layout)
                {
                    float фактическая = EditorGUI.IndentedRect(rect).width;
                    if (фактическая > 40)
                    {
                        if (Mathf.Abs(ширина - фактическая) > .5f)
                        {
                            шириныСобытий[названиеПоля] = фактическая;
                            ПодписиЛогикиСобытия.ОбновитьРаскладку();
                        }
                        using (new ПодписиЛогикиСобытия.ШиринаПоля(фактическая))
                        {
                            float нужно = drawer.GetPropertyHeight(поле, подпись);
                            if (Mathf.Abs(нужно - rect.height) > .5f)
                            {
                                if (EventGeometryAudit.Deferred != null && Event.current.type == EventType.Repaint)
                                    EventGeometryAudit.Deferred.Invoke(поле.propertyPath);
                                ПодписиЛогикиСобытия.ОбновитьРаскладку();
                            }
                            // The allocated rectangle belongs to this GUI pass.
                            // Keep the field interactive while the next layout catches up.
                            using (new ПодписиЛогикиСобытия.ШиринаПоля(ширина))
                                drawer.OnGUI(rect, поле, подпись);
                        }
                        return;
                    }
                }
                drawer.OnGUI(rect, поле, подпись);
            }
        }
        else if (!НарисоватьАдаптивноеПоле(поле, подпись))
            EditorGUILayout.PropertyField(поле, подпись, true);
    }

    // Native property drawers retain their own height and expansion rules. For
    // single-line values, use the same measured plan for height and rendering.
    readonly System.Collections.Generic.Dictionary<string, float> шириныПолей =
        new System.Collections.Generic.Dictionary<string, float>();

    bool НарисоватьАдаптивноеПоле(SerializedProperty поле, GUIContent подпись, string ключ = null)
    {
        if (поле.hasVisibleChildren || поле.isArray && поле.propertyType != SerializedPropertyType.String)
            return false;
        switch (поле.propertyType)
        {
            case SerializedPropertyType.Integer:
            case SerializedPropertyType.Boolean:
            case SerializedPropertyType.Float:
            case SerializedPropertyType.String:
            case SerializedPropertyType.Enum:
            case SerializedPropertyType.ObjectReference:
                break;
            default: return false;
        }
        float строка = EditorGUIUtility.singleLineHeight;
        if (EditorGUI.GetPropertyHeight(поле, GUIContent.none, true) > строка + .5f) return false;
        ключ ??= поле.propertyPath;
        if (!шириныПолей.TryGetValue(ключ, out float ширина))
            ширина = Mathf.Max(40, EditorGUIUtility.currentViewWidth - 40 - EditorGUI.indentLevel * 15);
        if (поле.propertyType == SerializedPropertyType.Boolean)
        {
            float высотаФлажка = ВысотаФлажка(подпись, Mathf.Max(1, ширина - 22));
            Rect областьФлажка = EditorGUILayout.GetControlRect(false, высотаФлажка);
            ЗапомнитьШиринуПоля(ключ, областьФлажка, ширина);
            EditorGUI.BeginProperty(областьФлажка, подпись, поле);
            try
            {
                EditorGUI.BeginChangeCheck();
                bool значениеФлажка = EditorGUI.ToggleLeft(областьФлажка, подпись, поле.boolValue, EditorStyles.wordWrappedLabel);
                if (EditorGUI.EndChangeCheck()) поле.boolValue = значениеФлажка;
            }
            finally { EditorGUI.EndProperty(); }
            return true;
        }

        float минимумЗначения =
            поле.propertyType == SerializedPropertyType.Integer || поле.propertyType == SerializedPropertyType.Float ? 65 : 110;
        var (имя, единица) = ПолитикаИнспектора.РазобратьЕдиницу(подпись.text);
        bool числовое = поле.propertyType == SerializedPropertyType.Float || поле.propertyType == SerializedPropertyType.Integer;
        if (числовое && единица != null)
        {
            подпись = new GUIContent(подпись);
            подпись.text = имя;
            минимумЗначения += ПолитикаИнспектора.ШиринаСтиля(EditorStyles.miniLabel, единица) + 6;
        }
        else единица = null;
        if (поле.propertyType == SerializedPropertyType.Enum && поле.enumValueIndex >= 0 &&
            поле.enumValueIndex < поле.enumDisplayNames.Length)
            минимумЗначения = Mathf.Max(минимумЗначения,
                ПолитикаИнспектора.ШиринаСтиля(EditorStyles.popup, поле.enumDisplayNames[поле.enumValueIndex]) + 20);
        var план = ПолитикаИнспектора.ПланСтроки(подпись, ширина, минимумЗначения);
        GUIStyle стиль = EditorStyles.wordWrappedLabel;
        float высота = план.сверху ? план.высота + EditorGUIUtility.standardVerticalSpacing + строка : строка;
        Rect область = EditorGUILayout.GetControlRect(false, высота);
        Rect r = Event.current.type == EventType.Layout ? new Rect(0, 0, ширина, высота) : EditorGUI.IndentedRect(область);
        ЗапомнитьШиринуПоля(ключ, область, ширина);
        int отступ = EditorGUI.indentLevel;
        EditorGUI.indentLevel = 0;
        EditorGUI.BeginProperty(r, подпись, поле);
        try
        {
            Rect значение;
            if (план.сверху)
            {
                GUI.Label(new Rect(r.x, r.y, r.width, план.высота), подпись, стиль);
                значение = new Rect(r.x, r.y + план.высота + EditorGUIUtility.standardVerticalSpacing, r.width, строка);
            }
            else
            {
                GUI.Label(new Rect(r.x, r.y, план.колонка, строка), подпись, EditorStyles.label);
                значение = new Rect(r.x + план.колонка, r.y, Mathf.Max(0, r.width - план.колонка), строка);
            }
            if (единица != null)
            {
                float ширинаЕдиницы = ПолитикаИнспектора.ШиринаСтиля(EditorStyles.miniLabel, единица) + 4;
                Rect суффикс = new Rect(значение.xMax - ширинаЕдиницы, значение.y, ширинаЕдиницы, строка);
                значение.width = Mathf.Max(0, значение.width - ширинаЕдиницы - 2);
                GUI.Label(суффикс, единица, EditorStyles.miniLabel);
            }
            EditorGUI.PropertyField(значение, поле, GUIContent.none);
        }
        finally
        {
            EditorGUI.EndProperty();
            EditorGUI.indentLevel = отступ;
        }
        return true;
    }
    void ЗапомнитьШиринуПоля(string ключ, Rect область, float ширина)
    {
        if (Event.current.type != EventType.Repaint) return;
        float текущая = EditorGUI.IndentedRect(область).width;
        if (текущая > 40 && Mathf.Abs(текущая - ширина) > .5f)
        {
            шириныПолей[ключ] = текущая;
            Repaint();
        }
    }

    /// <summary>
    /// Рисует выбор нескольких тегов для поля типа Теги
    /// </summary>
    protected void ОтобразитьТеги(string отображаемоеНазвание, string названиеПоля)
    {
        СохранитьИПеречитать();
        ОтобразитьСвойство(отображаемоеНазвание, названиеПоля);
        serializedObject.ApplyModifiedProperties();
    }

    /// <summary>
    /// Выпадающий список с физическими слоями
    /// </summary>
    protected LayerMask ПолеСлоёв(GUIContent title, LayerMask value)
    {
        int маска = EditorGUILayout.MaskField(title, UnityEditorInternal.InternalEditorUtility.LayerMaskToConcatenatedLayersMask(value), UnityEditorInternal.InternalEditorUtility.layers);
        return UnityEditorInternal.InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(маска);
    }

    protected void ЗакончитьСобытия()
    {
        serializedObject.ApplyModifiedProperties();
    }

    protected void НачатьГоризонтальнуюГруппу() => EditorGUILayout.BeginHorizontal();
    protected void ЗакончитьГоризонтальнуюГруппу() => EditorGUILayout.EndHorizontal();

    protected T компонент
    {
        get
        {
            if (областьВыбора != null)
                foreach (UnityEngine.Object объект in targets)
                    if (объект is T выбранный && ВОбласти(выбранный)) return выбранный;
            return (T)target;
        }
    }

    protected T[] components
    {
        get
        {
            if (областьВыбора == null)
            {
                T[] result = new T[targets.Length];
                for (int i = 0; i < targets.Length; i++) result[i] = (T)targets[i];
                return result;
            }
            return targets.OfType<T>().Where(ВОбласти).ToArray();
        }
    }

    protected bool IsChanged<TValue>(Func<T, TValue> getter)
    {
        if (targets.Length < 2)
            return false;

        TValue первое = getter(компонент);

        foreach (T объект in components)
        {
            if (!Equals(первое, getter(объект)))
                return true;
        }

        return false;
    }

    protected void ChangeOriginals(string title, Func<T, UnityEngine.Object> getOriginal, Action<T> changeAction)
    {
        foreach (T component in components)
        {
            UnityEngine.Object original =
                getOriginal(component);

            if (original == null)
                continue;

            Undo.RecordObject(
                original,
                title
            );

            changeAction(component);

            EditorUtility.SetDirty(original);
        }
    }

    // Отражение не умеет неявные преобразования: Дробное в float, Число в int, Флажок в bool и обратно.
    // Поэтому все значения полей читаются и записываются через эти функции
    protected static void Записать(PropertyInfo свойство, object цель, object значение) => свойство.SetValue(цель, Привести(значение, свойство.PropertyType));

    protected static object Привести(object значение, Type тип)
    {
        if (значение == null || тип.IsInstanceOfType(значение)) return значение;
        Type из = значение.GetType();

        MethodInfo оператор = Оператор(из, тип);
        if (оператор != null) return оператор.Invoke(null, new[] { значение });

        // Через простой тип: например, Дробное -> float -> double
        foreach (Type промежуточный in new[] { typeof(float), typeof(int), typeof(bool), typeof(string), typeof(double) })
        {
            MethodInfo первый = Оператор(из, промежуточный);
            if (первый == null) continue;
            object простое = первый.Invoke(null, new[] { значение });
            if (тип.IsInstanceOfType(простое)) return простое;
            MethodInfo второй = Оператор(промежуточный, тип);
            if (второй != null) return второй.Invoke(null, new[] { простое });
            if (тип.IsPrimitive && промежуточный.IsPrimitive) return Convert.ChangeType(простое, тип);
        }

        if (тип.IsEnum && из.IsPrimitive) return Enum.ToObject(тип, значение);
        return Convert.ChangeType(значение, тип);
    }

    static MethodInfo Оператор(Type из, Type в)
    {
        foreach (Type владелец in new[] { в, из })
        {
            foreach (MethodInfo метод in владелец.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if ((метод.Name == "op_Implicit" || метод.Name == "op_Explicit") && метод.ReturnType == в && метод.GetParameters()[0].ParameterType == из)
                    return метод;
            }
        }
        return null;
    }

    // Поле может менять данные обёртки, компонента Unity или обоих. Записываем
    // оба объекта до вызова сеттера, включая компоненты без оригинала Unity.
    void ИзменитьИзИнспектора(string название, Action<T> изменить)
    {
        foreach (T компонент in components)
        {
            Component оригинал = компонент.оригинальныйКомпонент;
            UnityEngine.Object[] объекты = оригинал != null && оригинал != компонент
                ? new UnityEngine.Object[] { компонент, оригинал }
                : new UnityEngine.Object[] { компонент };
            Undo.RecordObjects(объекты, "Изменить " + название);
            изменить(компонент);
            foreach (UnityEngine.Object объект in объекты)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(объект);
                EditorUtility.SetDirty(объект);
            }
        }
    }

    protected void НаправлениеПоле(string title, Expression<Func<T, Направление3D>> направление,
        Expression<Func<T, Дробное>> скорость = null)
    {
        PropertyInfo свойство = GetPropertyInfo(направление);
        if (ПеренестиВПрочее(свойство.Name, () => НаправлениеПоле(title, направление, скорость))) return;
        Func<T, Направление3D> прочитать = направление.Compile();
        GUIContent подпись = Подпись(title, свойство.Name);
        PropertyInfo свойствоСкорости = скорость != null ? GetPropertyInfo(скорость) : null;
        Func<T, Дробное> прочитатьСкорость = скорость?.Compile();
        if (свойствоСкорости != null) Отметить(свойствоСкорости.Name);
        EditorGUI.showMixedValue = IsChanged(прочитать);
        Vector3 новое = РегуляторНаправления.Поле(подпись, прочитать(компонент), ШиринаИнспектора, out bool изменено, область =>
        {
            if (свойствоСкорости == null) return;
            EditorGUI.showMixedValue = IsChanged(прочитатьСкорость);
            EditorGUI.BeginChangeCheck();
            float значение = EditorGUI.FloatField(область, new GUIContent("", "Скорость в метрах в секунду."), (float)прочитатьСкорость(компонент));
            if (EditorGUI.EndChangeCheck()) ИзменитьИзИнспектора("Скорость (м/с)", к => Записать(свойствоСкорости, к, (Дробное)Mathf.Max(0, значение)));
            GUI.Label(new Rect(область.x, область.y + 18, область.width, 16),
                new GUIContent("Скорость", "Скорость в метрах в секунду."), EditorStyles.miniLabel);
        });
        EditorGUI.showMixedValue = false;
        if (изменено) ИзменитьИзИнспектора(title, к =>
        {
            Vector3 прежнее = прочитать(к);
            float длина = new Vector2(прежнее.x, прежнее.z).magnitude;
            if (длина < .0001f) длина = Mathf.Abs(прежнее.y) > .0001f ? .0001f : 1;
            Vector3 горизонт = new Vector3(новое.x, 0, новое.z).normalized * длина;
            Записать(свойство, к, (Направление3D)new Vector3(горизонт.x, прежнее.y, горизонт.z));
        });
    }

    protected TValue Поле<TValue>(string title, Expression<Func<T, TValue>> property, Func<GUIContent, TValue, TValue> drawer)
    {
        PropertyInfo propertyInfo = GetPropertyInfo(property);
        if (ПеренестиВПрочее(propertyInfo.Name, () => Поле(title, property, drawer)))
            return (TValue)Привести(propertyInfo.GetValue(компонент), typeof(TValue));

        TValue Get(T component)
        {
            return (TValue)Привести(propertyInfo.GetValue(component), typeof(TValue));
        }

        void Set(T component, TValue value)
        {
            Записать(propertyInfo, component, value);
        }

        EditorGUI.showMixedValue = IsChanged(Get);

        EditorGUI.BeginChangeCheck();

        TValue value = НарисоватьСОбязательностью(propertyInfo, title, Get(компонент), drawer);

        if (EditorGUI.EndChangeCheck())
        {
            ИзменитьИзИнспектора(title, component => Set(component, value));
        }

        EditorGUI.showMixedValue = false;

        return value;
    }

    /*protected Диапазон ПолеСДиапазоном(string title, Expression<Func<T, Диапазон>> property)
    {
        PropertyInfo propertyInfo = GetPropertyInfo(property);

        Диапазон Get(T component)
        {
            return (Диапазон)propertyInfo.GetValue(component);
        }

        void Set(T component, Диапазон value)
        {
            Записать(propertyInfo, component, value);
        }

        EditorGUI.showMixedValue = IsChanged(Get);

        EditorGUI.BeginChangeCheck();

        НачатьГоризонтальнуюГруппу();

        Диапазон value = Get(компонент);

        /*Диапазон value = drawer(
            new GUIContent(title),
            Get(component)
        );*/

        /*if (value.диапазон)
        {
            GUILayout.Label(title);
            GUILayout.Label(" от ", GUILayout.Width(25));
            value.минимальное = EditorGUILayout.FloatField(value.минимальное, GUILayout.Width(75));
            GUILayout.Label(" до ", GUILayout.Width(25));
            value.максимальное = EditorGUILayout.FloatField(value.максимальное, GUILayout.Width(75));
            if (МиниКнопка("↕", "Случайное"))
            {
                value.диапазон = false;
                //Set(component, value);
            }
        }
        else
        {
            value.минимальное = EditorGUILayout.FloatField(new GUIContent(title), value.минимальное);
            if (МиниКнопка("=", "Постоянное"))
            {
                value.диапазон = true;
                //Set(component, value);
            }
        }
        ЗакончитьГоризонтальнуюГруппу();

        if (EditorGUI.EndChangeCheck())
        {
            foreach (T component in components)
            {
                Undo.RecordObject(
                    component,
                    $"Change {title}"
                );

                Set(component, value);

                EditorUtility.SetDirty(component);
            }
        }

        EditorGUI.showMixedValue = false;

        return value;
    }*/

    /// <summary>
    /// Число, которое бывает постоянным или случайным из диапазона. Кнопка ↕ переключает: одно число или «от ... до»
    /// </summary>
    protected (Дробное, Дробное) ПолеСДиапазоном(string title, Expression<Func<T, float>> propertyMin, Expression<Func<T, float>> propertyMax, Expression<Func<T, bool>> propertyMode)
    {
        PropertyInfo мин = GetPropertyInfo(propertyMin);
        PropertyInfo макс = GetPropertyInfo(propertyMax);
        PropertyInfo режим = GetPropertyInfo(propertyMode);
        GUIContent подпись = Подпись(title, мин.Name);
        Отметить(макс.Name, режим.Name);

        float от = (float)Привести(мин.GetValue(компонент), typeof(float));
        float до = (float)Привести(макс.GetValue(компонент), typeof(float));
        bool случайно = (bool)Привести(режим.GetValue(компонент), typeof(bool));
        EditorGUI.showMixedValue = components.Any(к => !Equals(мин.GetValue(к), мин.GetValue(компонент)) || !Equals(макс.GetValue(к), макс.GetValue(компонент)));

        EditorGUI.BeginChangeCheck();
        НачатьГоризонтальнуюГруппу();
        if (случайно)
        {
            GUILayout.Label(подпись);
            GUILayout.Label(" от ", GUILayout.Width(25));
            от = EditorGUILayout.FloatField(от, GUILayout.Width(60));
            GUILayout.Label(" до ", GUILayout.Width(25));
            до = EditorGUILayout.FloatField(до, GUILayout.Width(60));
        }
        else от = EditorGUILayout.FloatField(подпись, от);
        bool новыйРежим = GUILayout.Toggle(случайно, new GUIContent("↕", случайно ? "Сейчас время случайное из диапазона. Нажмите, чтобы было одно число" : "Нажмите, чтобы время выбиралось случайно из диапазона «от ... до»"), EditorStyles.miniButton, GUILayout.Width(22));
        ЗакончитьГоризонтальнуюГруппу();
        EditorGUI.showMixedValue = false;

        if (EditorGUI.EndChangeCheck())
        {
            от = Mathf.Max(0, от);
            до = Mathf.Max(от, до);
            foreach (T component in components)
            {
                Undo.RecordObject(component, $"Change {title}");
                Записать(мин, component, от);
                // Одно число: верхняя граница равна нижней, чтобы старые проекты не считали время случайным
                Записать(макс, component, новыйРежим ? до : от);
                Записать(режим, component, новыйРежим);
                EditorUtility.SetDirty(component);
            }
        }
        return (от, до);
    }

    protected bool2 СинхрополеСДвойнымBool(string title, Expression<Func<T, bool>> propertyFirst, Expression<Func<T, bool>> propertySecond)
    {
        PropertyInfo propertyFirstInfo = GetPropertyInfo(propertyFirst);
        PropertyInfo propertySecondInfo = GetPropertyInfo(propertySecond);

        bool2 Get(T component)
        {
            return new bool2(
                (bool)Привести(propertyFirstInfo.GetValue(component), typeof(bool)),
                (bool)Привести(propertySecondInfo.GetValue(component), typeof(bool)));
        }

        void Set(T component, bool2 value)
        {
            Записать(propertyFirstInfo, component, value.x);
            Записать(propertySecondInfo, component, value.y);
        }

        bool2 value = Get(компонент);
        bool Первое(T к) => Get(к).x;
        bool Второе(T к) => Get(к).y;
        Rect rect = EditorGUILayout.GetControlRect();
        rect = EditorGUI.PrefixLabel(rect, Подпись(title, propertyFirstInfo.Name));
        Отметить(propertySecondInfo.Name);
        const float width = 30;
        EditorGUI.showMixedValue = IsChanged(Первое);
        EditorGUI.BeginChangeCheck();
        bool x = EditorGUI.ToggleLeft(new Rect(rect.x, rect.y, width, rect.height), "X", value.x);
        if (EditorGUI.EndChangeCheck())
            ИзменитьИзИнспектора(title, к => Записать(propertyFirstInfo, к, x));
        EditorGUI.showMixedValue = IsChanged(Второе);
        EditorGUI.BeginChangeCheck();
        bool y = EditorGUI.ToggleLeft(new Rect(rect.x + width + 10, rect.y, width, rect.height), "Y", value.y);
        if (EditorGUI.EndChangeCheck())
            ИзменитьИзИнспектора(title, к => Записать(propertySecondInfo, к, y));
        EditorGUI.showMixedValue = false;
        value.x = x;
        value.y = y;

        return value;
    }

    // Обязательное поле, которое ещё не заполнили, подсвечивается красным, например «Кого копирует» у Спавнера
    protected bool ФлажокПоле(GUIContent подпись, bool значение)
    {
        float ширина = Mathf.Max(1, ШиринаИнспектора - EditorGUI.indentLevel * 15 - 22);
        float высота = ВысотаФлажка(подпись, ширина);
        Rect область = EditorGUILayout.GetControlRect(false, высота);
        return EditorGUI.ToggleLeft(область, подпись, значение, EditorStyles.wordWrappedLabel);
    }

    protected Флажок ФлажокПоле(GUIContent подпись, Флажок значение) => ФлажокПоле(подпись, (bool)значение);

    static float ВысотаФлажка(GUIContent подпись, float ширина) =>
        Mathf.Max(EditorGUIUtility.singleLineHeight,
            ПолитикаИнспектора.ВысотаСтиля(EditorStyles.wordWrappedLabel, подпись.text, ширина));

    TValue НарисоватьСОбязательностью<TValue>(PropertyInfo propertyInfo, string title, TValue текущее, Func<GUIContent, TValue, TValue> drawer)
    {
        GUIContent подпись = Подпись(title, propertyInfo.Name);
        bool пустоеОбязательное = propertyInfo.IsDefined(typeof(ОбязательноеAttribute), true) && ОтрисовкаАтрибутов.Пустое(текущее);
        float ширина = измереннаяШиринаИнспектора > 40 ? измереннаяШиринаИнспектора :
            Mathf.Max(40, EditorGUIUtility.currentViewWidth - 40 - EditorGUI.indentLevel * 15);
        var (имя, единица) = ПолитикаИнспектора.РазобратьЕдиницу(подпись.text);
        bool число = typeof(TValue) == typeof(float) || typeof(TValue) == typeof(int) ||
            typeof(TValue) == typeof(Дробное) || typeof(TValue) == typeof(Число);
        if (!число) единица = null;
        if (единица != null) подпись.text = имя;
        float ширинаЕдиницы = единица == null ? 0 : ПолитикаИнспектора.ШиринаСтиля(EditorStyles.miniLabel, единица) + 8;
        float минимум = текущее is Enum перечисление ? ПолитикаИнспектора.ШиринаЗначения(перечисление) :
            typeof(TValue) == typeof(bool) || typeof(TValue) == typeof(Флажок) ? 22 : 65;
        bool флажок = drawer.Equals((Func<GUIContent, bool, bool>)ФлажокПоле) ||
            drawer.Equals((Func<GUIContent, Флажок, Флажок>)ФлажокПоле);
        var план = флажок ? default : ПолитикаИнспектора.ПланСтроки(подпись, ширина, минимум + ширинаЕдиницы);
        float прежняяКолонка = EditorGUIUtility.labelWidth;
        Color былЦвет = GUI.color;
        if (пустоеОбязательное)
        {
            подпись.tooltip = ОтрисовкаАтрибутов.ПодсказкаОбязательного(подпись.tooltip);
            подпись.text = "Заполните: " + подпись.text;
            if (!флажок) план = ПолитикаИнспектора.ПланСтроки(подпись, ширина, минимум + ширинаЕдиницы);
            GUI.color = ОтрисовкаАтрибутов.цветОбязательного;
        }
        try
        {
            if (флажок) return drawer(подпись, текущее);
            EditorGUIUtility.labelWidth = typeof(TValue) == typeof(bool) || typeof(TValue) == typeof(Флажок)
                ? Mathf.Min(ПолитикаИнспектора.ШиринаСтиля(EditorStyles.label, подпись.text) + 6, план.колонка) : план.колонка;
            if (план.сверху)
            {
                Rect область = EditorGUILayout.GetControlRect(false, план.высота);
                GUI.Label(область, подпись, EditorStyles.wordWrappedLabel);
            }
            GUIContent метка = план.сверху ? GUIContent.none : подпись;
            TValue результат;
            if (единица == null) результат = drawer(метка, текущее);
            else
            {
                EditorGUILayout.BeginHorizontal();
                try
                {
                    результат = drawer(метка, текущее);
                    GUILayout.Label(единица, EditorStyles.miniLabel, GUILayout.Width(ширинаЕдиницы - 4));
                }
                finally { EditorGUILayout.EndHorizontal(); }
            }
            if (пустоеОбязательное) ОтрисовкаАтрибутов.Обвести(GUILayoutUtility.GetLastRect());
            return результат;
        }
        finally
        {
            EditorGUIUtility.labelWidth = прежняяКолонка;
            GUI.color = былЦвет;
        }
    }

    PropertyInfo GetPropertyInfo<TValue>(Expression<Func<T, TValue>> property)
    {
        // Если тип поля и свойства разный (например, float и Дробное), C# оборачивает свойство в преобразование
        Expression тело = property.Body;
        while (тело is UnaryExpression преобразование && (тело.NodeType == ExpressionType.Convert || тело.NodeType == ExpressionType.ConvertChecked)) тело = преобразование.Operand;
        PropertyInfo propertyInfo = (тело as MemberExpression)?.Member as PropertyInfo;
        if (propertyInfo == null)
            throw new ArgumentException("GUIField ожидает свойство.");
        return propertyInfo;
    }

    protected TValue Синхрополе<TValue>(string title, Expression<Func<T, TValue>> property, Func<GUIContent, TValue, TValue> drawer, bool записатьОбёртку = false)
    {
        PropertyInfo propertyInfo = GetPropertyInfo(property);
        if (ПеренестиВПрочее(propertyInfo.Name, () => Синхрополе(title, property, drawer, записатьОбёртку)))
            return (TValue)Привести(propertyInfo.GetValue(компонент), typeof(TValue));

        TValue Get(T component)
        {
            return (TValue)Привести(propertyInfo.GetValue(component), typeof(TValue));
        }

        void Set(T component, TValue value)
        {
            Записать(propertyInfo, component, value);
        }

        EditorGUI.showMixedValue =
            IsChanged(Get);

        EditorGUI.BeginChangeCheck();

        TValue value = НарисоватьСОбязательностью(propertyInfo, title, Get(компонент), drawer);

        if (EditorGUI.EndChangeCheck())
        {
            ИзменитьИзИнспектора(title, component => Set(component, value));
        }

        EditorGUI.showMixedValue = false;

        return value;
    }

    protected TEnum EnumField<TEnum>(string title, Expression<Func<T, TEnum>> property, Action<T, TEnum> setter) where TEnum : Enum
    {
        Func<T, TEnum> getter = property.Compile();
        if (ПеренестиВПрочее(GetPropertyInfo(property).Name, () => EnumField(title, property, setter)))
            return getter(компонент);
        GUIContent подпись = Подпись(title, GetPropertyInfo(property).Name);

        EditorGUI.showMixedValue =
            IsChanged(getter);

        EditorGUI.BeginChangeCheck();

        TEnum value = (TEnum)ПолитикаИнспектора.ВыборЗначения(
            подпись,
            getter(компонент)
        );

        if (EditorGUI.EndChangeCheck())
        {
            ИзменитьИзИнспектора(title, объект => setter(объект, value));
        }

        EditorGUI.showMixedValue = false;

        return value;
    }
}
#endif
