using System;
using UnityEngine;

// Пользовательский компонент для проверки старых и новых привязок.
public class Stage040Fixture : MonoBehaviour
{
    public bool ключ;
    public int уровень;
    public string имя = "Игрок";
    public GameObject переданный;
    public int вызовы;
    public События события;
    [КтоКоснулся("Участник события")] public События касание;

    public bool Готов => ключ && уровень > 0;
    public int Ошибка => throw new InvalidOperationException("Проверка ошибки чтения");
    public void Открыть() => вызовы++;
    public void Получить(GameObject объект) { переданный = объект; вызовы++; }
    public void ПолучитьЧисло(Число число) { уровень = число; вызовы++; }
    public virtual void LegacyOverride() => вызовы += 100;
    public void LegacyHidden() => вызовы += 100;
    public void LegacyOverload(int value) => вызовы += value;
}
