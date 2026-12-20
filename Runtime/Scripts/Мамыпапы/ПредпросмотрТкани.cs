#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Временные объекты не входят в сцену или префаб. Геометрия совпадает с игровой.
[InitializeOnLoad]
internal static class ПредпросмотрТкани
{
    sealed class Запись
    {
        public GameObject объект;
        public Mesh mesh;
        public MeshRenderer renderer;
        public Vector3[] локальные, мировые;
        public Matrix4x4 матрица;
        public int отпечаток;
    }

    static readonly Dictionary<Ткань, Запись> записи = new();
    static readonly List<Ткань> удалить = new();
    static double следующаяПроверка;

    static ПредпросмотрТкани()
    {
        EditorApplication.update += Обновить;
        AssemblyReloadEvents.beforeAssemblyReload += Очистить;
        EditorApplication.quitting += Очистить;
        EditorApplication.playModeStateChanged += _ => Очистить();
        EditorSceneManager.sceneSaving += (_, __) => Очистить();
    }

    static void Обновить()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (записи.Count != 0) Очистить();
            return;
        }
        if (EditorApplication.timeSinceStartup < следующаяПроверка) return;
        следующаяПроверка = EditorApplication.timeSinceStartup + 0.2;
        удалить.Clear();
        foreach (var пара in записи)
            if (пара.Key == null || !пара.Key.isActiveAndEnabled || !пара.Key.НуженПредпросмотр ||
                !пара.Key.gameObject.scene.IsValid() || !пара.Key.gameObject.scene.isLoaded)
                удалить.Add(пара.Key);
        foreach (Ткань ткань in удалить) Удалить(ткань);

        foreach (Ткань ткань in Object.FindObjectsByType<Ткань>(FindObjectsInactive.Exclude))
        {
            if (!ткань.isActiveAndEnabled || !ткань.НуженПредпросмотр || EditorUtility.IsPersistent(ткань) ||
                !ткань.gameObject.scene.IsValid() || !ткань.gameObject.scene.isLoaded) continue;
            if (!записи.TryGetValue(ткань, out Запись запись))
            {
                var объект = new GameObject("Предпросмотр ткани") { hideFlags = HideFlags.HideAndDontSave };
                if (объект.scene != ткань.gameObject.scene) SceneManager.MoveGameObjectToScene(объект, ткань.gameObject.scene);
                var filter = объект.AddComponent<MeshFilter>();
                var renderer = объект.AddComponent<MeshRenderer>();
                запись = new Запись { объект = объект, renderer = renderer };
                записи.Add(ткань, запись);
                SceneVisibilityManager.instance.DisablePicking(объект, true);
                Заполнить(ткань, запись, filter);
            }
            else if (запись.отпечаток != ткань.ОтпечатокПолотна)
                Заполнить(ткань, запись, запись.объект.GetComponent<MeshFilter>());

            Matrix4x4 матрица = ткань.transform.localToWorldMatrix;
            if (матрица != запись.матрица)
            {
                запись.матрица = матрица;
                for (int i = 0; i < запись.локальные.Length; i++)
                    запись.мировые[i] = матрица.MultiplyPoint3x4(запись.локальные[i]);
                запись.mesh.vertices = запись.мировые;
                запись.mesh.RecalculateNormals();
                запись.mesh.RecalculateBounds();
                SceneView.RepaintAll();
            }
            запись.объект.layer = ткань.gameObject.layer;
            запись.renderer.sharedMaterial = ткань.МатериалПолотна;
        }
    }

    static void Заполнить(Ткань ткань, Запись запись, MeshFilter filter)
    {
        if (запись.mesh != null) Object.DestroyImmediate(запись.mesh);
        запись.mesh = ткань.СоздатьПредпросмотр();
        filter.sharedMesh = запись.mesh;
        запись.локальные = запись.mesh.vertices;
        запись.мировые = new Vector3[запись.локальные.Length];
        запись.отпечаток = ткань.ОтпечатокПолотна;
        // После перестроения пересчитываем мировые вершины даже при единичной матрице.
        запись.матрица = Matrix4x4.zero;
    }

    static void Удалить(Ткань ткань)
    {
        if (!записи.TryGetValue(ткань, out Запись запись)) return;
        записи.Remove(ткань);
        if (запись.объект != null) Object.DestroyImmediate(запись.объект);
        if (запись.mesh != null) Object.DestroyImmediate(запись.mesh);
    }

    static void Очистить()
    {
        foreach (Запись запись in записи.Values)
        {
            if (запись.объект != null) Object.DestroyImmediate(запись.объект);
            if (запись.mesh != null) Object.DestroyImmediate(запись.mesh);
        }
        записи.Clear();
    }
}
#endif
