using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

// Объёмы в мировых единицах. Пересекающиеся части суммируются как отдельные формы.
internal static class ОбъёмыКоллайдеров
{
    // Unity не сообщает об изменении вершин сетки при неизменных bounds и vertexCount.
    // Для таких изменений вызывается явный сброс из ФизическоеТело.
    internal sealed class ОбразецСетки
    {
        public Bounds границы;
        public int вершин;
        public float объёмЛокально;
        public readonly Vector3[] точки = new Vector3[8];
        public readonly float[] доли = new float[8];
    }

    // Ключи живут столько же, сколько сами Mesh. Большая сцена не вытесняет
    // активные формы, а выгруженные сетки не удерживаются статическим кешем.
    static ConditionalWeakTable<Mesh, Dictionary<MeshColliderCookingOptions, ОбразецСетки>> кеш = new();
    internal static int Версия { get; private set; }

    internal static void Сбросить(Mesh сетка)
    {
        if (сетка != null) кеш.Remove(сетка);
        Версия++;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void СброситьКеш()
    {
        кеш = new ConditionalWeakTable<Mesh, Dictionary<MeshColliderCookingOptions, ОбразецСетки>>();
        Версия = 0;
    }

    internal static ОбразецСетки ПолучитьОбразец(MeshCollider меш)
    {
        if (меш == null || !меш.convex || меш.sharedMesh == null || !меш.enabled) return null;
        Mesh сетка = меш.sharedMesh;
        if (!кеш.TryGetValue(сетка, out Dictionary<MeshColliderCookingOptions, ОбразецСетки> варианты))
        {
            варианты = new Dictionary<MeshColliderCookingOptions, ОбразецСетки>();
            кеш.Add(сетка, варианты);
        }
        MeshColliderCookingOptions ключ = меш.cookingOptions;
        Bounds границы = сетка.bounds;
        if (варианты.TryGetValue(ключ, out ОбразецСетки образец) &&
            образец.границы.Equals(границы) && образец.вершин == сетка.vertexCount) return образец;

        образец = new ОбразецСетки { границы = границы, вершин = сетка.vertexCount };
        if (границы.size.x > 0 && границы.size.y > 0 && границы.size.z > 0)
        {
            // Интегрируем сечения выпуклой формы лучами с двух сторон. Центры
            // октантов остаются внутри формы, а веса дают их доли объёма.
            Physics.SyncTransforms();
            const int шагов = 32;
            Vector3 шаг = границы.size / шагов;
            var суммы = new Vector3[8];
            var объёмы = new float[8];
            float всего = 0;
            Transform место = меш.transform;
            float запас = Mathf.Max(0.001f, границы.size.x * 0.1f);
            for (int y = 0; y < шагов; y++)
            for (int z = 0; z < шагов; z++)
            {
                float Y = границы.min.y + шаг.y * (y + 0.5f), Z = границы.min.z + шаг.z * (z + 0.5f);
                Vector3 слева = место.TransformPoint(new Vector3(границы.min.x - запас, Y, Z));
                Vector3 справа = место.TransformPoint(new Vector3(границы.max.x + запас, Y, Z));
                Vector3 луч = справа - слева;
                float длина = луч.magnitude;
                if (длина <= 0) continue;
                луч /= длина;
                if (!меш.Raycast(new Ray(слева, луч), out RaycastHit вход, длина) ||
                    !меш.Raycast(new Ray(справа, -луч), out RaycastHit выход, длина)) continue;
                float a = Mathf.Clamp(место.InverseTransformPoint(вход.point).x, границы.min.x, границы.max.x);
                float b = Mathf.Clamp(место.InverseTransformPoint(выход.point).x, границы.min.x, границы.max.x);
                if (b <= a) continue;
                int октант = (y >= шагов / 2 ? 2 : 0) | (z >= шагов / 2 ? 4 : 0);
                void Сечение(float начало, float конец, int номер)
                {
                    float объём = (конец - начало) * шаг.y * шаг.z;
                    if (объём <= 0) return;
                    суммы[номер] += new Vector3((начало + конец) * 0.5f, Y, Z) * объём;
                    объёмы[номер] += объём;
                    всего += объём;
                }
                Сечение(a, Mathf.Min(b, границы.center.x), октант);
                Сечение(Mathf.Max(a, границы.center.x), b, октант | 1);
            }
            if (всего > 0)
            {
                образец.объёмЛокально = всего;
                for (int i = 0; i < 8; i++) if (объёмы[i] > 0)
                {
                    образец.точки[i] = суммы[i] / объёмы[i];
                    образец.доли[i] = объёмы[i] / всего;
                }
            }
        }
        варианты[ключ] = образец;
        return образец;
    }
    // lossyScale может немного меняться при одном лишь повороте Transform.
    // Такие погрешности не должны пересчитывать массу и дорогую сетку.
    internal static bool МасштабОдинаков(Vector3 a, Vector3 b) =>
        Mathf.Approximately(Mathf.Abs(a.x), Mathf.Abs(b.x)) &&
        Mathf.Approximately(Mathf.Abs(a.y), Mathf.Abs(b.y)) &&
        Mathf.Approximately(Mathf.Abs(a.z), Mathf.Abs(b.z));

    internal static bool Поддерживается(Collider часть) => часть is BoxCollider || часть is SphereCollider ||
        часть is CapsuleCollider || (часть is MeshCollider меш && меш.convex && меш.sharedMesh != null);

    internal static float Объём(Collider часть)
    {
        Vector3 s = часть.transform.lossyScale;
        s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        if (часть is BoxCollider коробка)
        {
            Vector3 размер = Vector3.Scale(коробка.size, s);
            return Mathf.Abs(размер.x * размер.y * размер.z);
        }
        if (часть is SphereCollider сфера)
        {
            float r = сфера.radius * Mathf.Max(s.x, Mathf.Max(s.y, s.z));
            return 4f / 3f * Mathf.PI * r * r * r;
        }
        if (часть is CapsuleCollider капсула)
        {
            int d = капсула.direction;
            float r = капсула.radius * Mathf.Max(s[(d + 1) % 3], s[(d + 2) % 3]);
            float h = Mathf.Max(0, капсула.height * s[d] - 2 * r);
            return Mathf.PI * r * r * (h + 4f / 3f * r);
        }
        if (часть is MeshCollider меш && меш.convex && меш.sharedMesh != null && меш.enabled)
        {
            ОбразецСетки образец = ПолучитьОбразец(меш);
            return образец != null ? образец.объёмЛокально * Mathf.Abs(меш.transform.localToWorldMatrix.determinant) : 0;
        }
        return 0;
    }
}
