using UnityEngine;

// Вызов ограничен счётчиком, чтобы проверка не переполняла стек.
public class AuditEventsFixture : MonoBehaviour
{
    public События действия;
    public События вторые;
    public События третьи;
    public int вызовы;
    public int предел = 100;

    public void Повторить()
    {
        вызовы++;
        // Верхняя граница не даёт старой реализации переполнить стек при проверке.
        if (вызовы < предел) действия.Вызвать();
    }

    public void ПереходА()
    {
        вызовы++;
        if (вызовы < предел) вторые.Вызвать();
    }

    public void ПереходБ()
    {
        вызовы++;
        if (вызовы < предел) действия.Вызвать();
    }

    public void Начать()
    {
        вызовы++;
        вторые.Вызвать();
    }

    public void Продолжить()
    {
        вызовы++;
        третьи.Вызвать();
    }

    public void Бросить() => throw new System.InvalidOperationException("AuditEventsGuard expected exception");

    public void УдалитьПервое()
    {
        действия.события.RemoveAt(0);
    }

    public void Записать() => вызовы++;
}
