using UnityEngine;

// Копируется в Assets проверочного проекта для проверки пользовательских компонентов.
public sealed class Stage023Fixture : MonoBehaviour
{
    public sealed class Подпись
    {
        public override string ToString() => "Готово";
    }

    public float очки;
    [SerializeField] int _жетоны;
    [SerializeField] int _скрытыеМонеты;
    public int жетоны => _жетоны;
    public float ТолькоЧтение => очки * 2;
    public int ДругойСчёт => 17;
    public Подпись Пользовательское => new();
    public bool активен => очки > 0;
    public float Ошибка => throw new System.InvalidOperationException();
}
