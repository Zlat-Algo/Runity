#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Карта из плиток: уровни рисуются кистью, как в графическом редакторе
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Tilemap), typeof(TilemapRenderer))]
[AddComponentMenu("  Runity/Графика/Тайлер", 602)]
public class Тайлер : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<Tilemap>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Tilemap оригинал => (Tilemap)оригинальныйКомпонент;
    TilemapRenderer отрисовщик => GetComponent<TilemapRenderer>();

    /// <summary>
    /// Цвет, на который умножаются все плитки
    /// </summary>
    public Цвет цвет
    {
        get => оригинал.color;
        set => оригинал.color = value;
    }

    /// <summary>
    /// Какой слой рисуется поверх других: чем больше число, тем выше
    /// </summary>
    public Число порядокОтрисовки
    {
        get => отрисовщик.sortingOrder;
        set => отрисовщик.sortingOrder = value;
    }

    /// <summary>
    /// Если "да", то сквозь плитки нельзя пройти
    /// </summary>
    public Флажок твёрдый
    {
        get => TryGetComponent(out TilemapCollider2D _);
        set
        {
            if (value && !твёрдый)
            {
                gameObject.AddComponent<TilemapCollider2D>();
            }
            else if (!value && TryGetComponent(out TilemapCollider2D коллайдер))
            {
                if (Application.isPlaying) Destroy(коллайдер);
                else DestroyImmediate(коллайдер);
            }
        }
    }

    /// <summary>
    /// Сколько плиток стоит на карте
    /// </summary>
    public Число количествоПлиток
    {
        get
        {
            int количество = 0;
            foreach (Vector3Int клетка in оригинал.cellBounds.allPositionsWithin)
            {
                if (оригинал.HasTile(клетка)) количество++;
            }
            return количество;
        }
    }

    /// <summary>
    /// Ставит плитку в клетку с указанными координатами
    /// </summary>
    public void Поставить(Число x, Число y, TileBase плитка)
    {
        оригинал.SetTile(new Vector3Int(x, y, 0), плитка);
    }

    /// <summary>
    /// Убирает плитку из клетки
    /// </summary>
    public void Убрать(Число x, Число y)
    {
        оригинал.SetTile(new Vector3Int(x, y, 0), null);
    }

    /// <summary>
    /// Заполняет плитками прямоугольник между двумя клетками
    /// </summary>
    public void Заполнить(Число x1, Число y1, Число x2, Число y2, TileBase плитка)
    {
        for (int x = Mathf.Min(x1, x2); x <= Mathf.Max(x1, x2); x++)
        {
            for (int y = Mathf.Min(y1, y2); y <= Mathf.Max(y1, y2); y++)
            {
                Поставить(x, y, плитка);
            }
        }
    }

    /// <summary>
    /// Убирает все плитки
    /// </summary>
    public void Очистить() => оригинал.ClearAllTiles();

    /// <summary>
    /// Даёт "да", если в этой клетке есть плитка
    /// </summary>
    public Флажок ЕстьПлитка(Число x, Число y) => оригинал.HasTile(new Vector3Int(x, y, 0));

    /// <summary>
    /// Даёт плитку из клетки. Если её нет, будет пусто
    /// </summary>
    public TileBase ПлиткаВКлетке(Число x, Число y) => оригинал.GetTile(new Vector3Int(x, y, 0));

    /// <summary>
    /// Какая клетка находится в этой точке мира
    /// </summary>
    public Направление2D КлеткаВТочке(Направление3D точка)
    {
        Vector3Int клетка = оригинал.WorldToCell(точка);
        return new Направление2D(клетка.x, клетка.y);
    }

    /// <summary>
    /// Даёт центр клетки в координатах мира
    /// </summary>
    public Направление3D ЦентрКлетки(Число x, Число y) => оригинал.GetCellCenterWorld(new Vector3Int(x, y, 0));
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Тайлер))]
internal class ТайлерEditor : RunityEditor<Тайлер>
{
    Grid выбраннаяСетка;
    int? количество;

    void Привязать(Grid сетка, bool создать)
    {
        if (targets.Length != 1 || EditorUtility.IsPersistent(компонент)) return;
        Transform карта = компонент.transform;
        if (PrefabUtility.IsPartOfPrefabInstance(карта) && PrefabUtility.GetOutermostPrefabInstanceRoot(карта.gameObject) != карта.gameObject)
        {
            Debug.LogWarning("Runity: измените родителя в режиме редактирования префаба.", компонент);
            return;
        }
        if (!создать && (сетка == null || сетка.transform.IsChildOf(карта) || сетка.gameObject.scene != карта.gameObject.scene)) return;
        Undo.IncrementCurrentGroup();
        int группа = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Привязать карту к сетке");
        Matrix4x4 до = карта.localToWorldMatrix;
        if (создать)
        {
            var объект = new GameObject("Grid");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(объект, карта.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(объект, "Создать сетку");
            Undo.SetTransformParent(объект.transform, карта.parent, "Создать сетку");
            Undo.RecordObject(объект.transform, "Настроить сетку");
            объект.transform.localPosition = карта.localPosition;
            объект.transform.localRotation = карта.localRotation;
            объект.transform.localScale = карта.localScale;
            сетка = Undo.AddComponent<Grid>(объект);
        }
        Undo.SetTransformParent(карта, сетка.transform, "Привязать карту");
        Matrix4x4 после = карта.localToWorldMatrix;
        for (int i = 0; i < 16; i++)
            if (Mathf.Abs(до[i] - после[i]) > 0.0001f)
            {
                Undo.RevertAllDownToGroup(группа);
                const string причина = "Преобразование родителей не позволяет сохранить мировое положение точно. Изменения отменены.";
                if (Application.isBatchMode) Debug.LogWarning(причина);
                else EditorUtility.DisplayDialog("Привязка карты", причина, "Понятно");
                return;
            }
        PrefabUtility.RecordPrefabInstancePropertyModifications(карта);
        Undo.CollapseUndoOperations(группа);
    }

    protected override void Отрисовать()
    {
        if (ЕстьВыбранный(x => x.GetComponentInParent<Grid>() == null))
        {
            Текст("Для размещения плиток нужна родительская сетка.", MessageType.Warning);
            using (new EditorGUI.DisabledScope(targets.Length != 1 || EditorUtility.IsPersistent(компонент)))
            {
                if (GUILayout.Button("Создать родительскую сетку")) Привязать(null, true);
                выбраннаяСетка = (Grid)EditorGUILayout.ObjectField("Существующая сетка", выбраннаяСетка, typeof(Grid), true);
                using (new EditorGUI.DisabledScope(выбраннаяСетка == null))
                    if (GUILayout.Button("Привязать к сетке")) Привязать(выбраннаяСетка, false);
            }
            Пробел();
        }

        Синхрополе("Цвет", x => x.цвет,
            (title, value) => EditorGUILayout.ColorField(title, value));

        Поле("Порядок отрисовки", x => x.порядокОтрисовки,
            (title, value) => EditorGUILayout.IntField(title, value));

        bool твёрдый = компонент.твёрдый;
        EditorGUI.showMixedValue = IsChanged(x => (bool)x.твёрдый);
        EditorGUI.BeginChangeCheck();
        bool новый = EditorGUILayout.Toggle("Твёрдый", твёрдый);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.IncrementCurrentGroup();
            int группа = Undo.GetCurrentGroup();
            foreach (Тайлер x in components)
            {
                var c = x.GetComponent<TilemapCollider2D>();
                if (новый && c == null) Undo.AddComponent<TilemapCollider2D>(x.gameObject);
                else if (!новый && c != null) Undo.DestroyObjectImmediate(c);
            }
            Undo.CollapseUndoOperations(группа);
        }
        EditorGUI.showMixedValue = false;
        Пробел();
        if (targets.Length == 1)
        {
            if (GUILayout.Button("Посчитать плитки")) количество = компонент.количествоПлиток;
            if (количество.HasValue) Текст("На момент подсчёта: " + количество.Value);
        }
        Кнопка("Открыть палитру", () => EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette"));
    }
}
#endif
