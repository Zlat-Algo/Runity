using System.Collections.Generic;
using UnityEngine;

// Упругость и трение, заданные прямо в коллайдере, превращаются в физические материалы Unity.
// Одинаковые настройки получают один общий материал: так материалов столько, сколько разных сочетаний, а не коллайдеров
internal static class МатериалыКоллайдеров
{
    static readonly Dictionary<(int, int), PhysicsMaterial> материалы3D = new Dictionary<(int, int), PhysicsMaterial>();
    static readonly Dictionary<(int, int), PhysicsMaterial2D> материалы2D = new Dictionary<(int, int), PhysicsMaterial2D>();

    // Настоящая упругость материалов, созданных здесь: физика 3D хранит не больше единицы, остальное добавляет УсилениеОтскока
    internal static readonly Dictionary<PhysicsMaterial, float> настоящаяУпругость = new Dictionary<PhysicsMaterial, float>();

    static (int, int) Ключ(float трение, float упругость) => (Mathf.RoundToInt(трение * 100), Mathf.RoundToInt(упругость * 100));

    internal static PhysicsMaterial Для3D(float трение, float упругость)
    {
        var ключ = Ключ(трение, упругость);
        if (материалы3D.TryGetValue(ключ, out PhysicsMaterial материал) && материал != null) return материал;
        материал = new PhysicsMaterial($"Трение {трение:0.##}, упругость {упругость:0.##}")
        {
            dynamicFriction = трение,
            staticFriction = трение,
            bounciness = Mathf.Min(1, упругость),
            // Скользкий коллайдер делает скользким касание (лёд), а цепкий - цепким (резина): побеждает тот, кто отличается от обычного
            frictionCombine = трение < 0.6f ? PhysicsMaterialCombine.Minimum : PhysicsMaterialCombine.Maximum,
            // Упругость коллайдера - это то, как от него отскакивают: батут отталкивает, даже если упавший на него мяч не прыгучий
            bounceCombine = PhysicsMaterialCombine.Maximum,
        };
        материалы3D[ключ] = материал;
        настоящаяУпругость[материал] = упругость;
        return материал;
    }

    internal static PhysicsMaterial2D Для2D(float трение, float упругость)
    {
        var ключ = Ключ(трение, упругость);
        if (материалы2D.TryGetValue(ключ, out PhysicsMaterial2D материал) && материал != null) return материал;
        материал = new PhysicsMaterial2D($"Трение {трение:0.##}, упругость {упругость:0.##}") { friction = трение, bounciness = упругость };
        материалы2D[ключ] = материал;
        return материал;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить()
    {
        материалы3D.Clear();
        материалы2D.Clear();
        настоящаяУпругость.Clear();
    }
}
