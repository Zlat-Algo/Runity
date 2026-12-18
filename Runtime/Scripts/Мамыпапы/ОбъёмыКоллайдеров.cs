using UnityEngine;

// Объёмы в мировых единицах. Пересекающиеся части суммируются как отдельные формы.
internal static class ОбъёмыКоллайдеров
{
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
            // Сетка может быть недоступна для чтения. Проверяем приготовленную физикой
            // выпуклую форму по регулярной сетке точек в локальных границах модели.
            Bounds границы = меш.sharedMesh.bounds;
            if (границы.size.x <= 0 || границы.size.y <= 0 || границы.size.z <= 0) return 0;
            Physics.SyncTransforms();
            const int шагов = 20;
            int внутри = 0;
            Transform место = меш.transform;
            Vector3 шаг = границы.size / шагов;
            for (int x = 0; x < шагов; x++)
            for (int y = 0; y < шагов; y++)
            for (int z = 0; z < шагов; z++)
            {
                Vector3 точка = место.TransformPoint(границы.min + Vector3.Scale(шаг, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f)));
                if ((меш.ClosestPoint(точка) - точка).sqrMagnitude < 0.0000000001f) внутри++;
            }
            float масштаб = Mathf.Abs(место.localToWorldMatrix.determinant);
            return границы.size.x * границы.size.y * границы.size.z * масштаб * внутри / (шагов * шагов * шагов);
        }
        return 0;
    }
}
