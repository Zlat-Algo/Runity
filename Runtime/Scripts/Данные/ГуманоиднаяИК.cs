using UnityEngine;

/// <summary>Аналитическая обратная кинематика для цепочки из двух костей.</summary>
public static class ГуманоиднаяИК
{
    /// <summary>Решает цепочку с подсказкой направления локтя или колена. Цель и подсказка заданы в мировых координатах.</summary>
    public static bool Решить(Transform начало, Transform середина, Transform конец, Vector3 цель,
        Vector3 подсказка, Quaternion поворот, float вес = 1)
    {
        if (начало == null || середина == null || конец == null || начало == середина || середина == конец ||
            !середина.IsChildOf(начало) || !конец.IsChildOf(середина)) return false;
        Vector3 a = начало.position, b = середина.position, c = конец.position;
        float первая = Vector3.Distance(a, b), вторая = Vector3.Distance(b, c);
        if (первая < 0.00001f || вторая < 0.00001f) return false;
        вес = Mathf.Clamp01(вес);
        if (вес == 0) return true;
        Vector3 направление = цель - a;
        if (направление.sqrMagnitude < 0.0000000001f) направление = c - a;
        if (направление.sqrMagnitude < 0.0000000001f) направление = b - a;
        направление.Normalize();
        float запас = Mathf.Min(первая, вторая) * 0.0001f;
        float длина = Mathf.Clamp(Vector3.Distance(a, цель), Mathf.Abs(первая - вторая) + запас, первая + вторая - запас);
        Vector3 бок = Vector3.ProjectOnPlane(подсказка - a, направление);
        if (бок.sqrMagnitude < 0.00000001f) бок = Vector3.ProjectOnPlane(b - a, направление);
        if (бок.sqrMagnitude < 0.00000001f)
            бок = Vector3.Cross(направление, Mathf.Abs(направление.y) < 0.9f ? Vector3.up : Vector3.right);
        бок.Normalize();
        float проекция = Mathf.Clamp((первая * первая - вторая * вторая + длина * длина) / (2 * длина), -первая, первая);
        float высота = Mathf.Sqrt(Mathf.Max(0, первая * первая - проекция * проекция));
        Vector3 серединаЦель = a + направление * проекция + бок * высота;
        Vector3 конецЦель = a + направление * длина;
        Quaternion староеНачало = начало.rotation, стараяСередина = середина.rotation, старыйКонец = конец.rotation;
        начало.rotation = Quaternion.FromToRotation(b - a, серединаЦель - a) * староеНачало;
        середина.rotation = Quaternion.FromToRotation(конец.position - середина.position, конецЦель - середина.position) * середина.rotation;
        Quaternion новоеНачало = начало.rotation, новаяСередина = середина.rotation;
        начало.rotation = Quaternion.Slerp(староеНачало, новоеНачало, вес);
        середина.rotation = Quaternion.Slerp(стараяСередина, новаяСередина, вес);
        конец.rotation = Quaternion.Slerp(старыйКонец, поворот, вес);
        return true;
    }
}
