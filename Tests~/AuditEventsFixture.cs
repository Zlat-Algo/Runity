using UnityEngine;

// Вызов ограничен счётчиком, чтобы проверка не переполняла стек.
public class AuditEventsFixture : MonoBehaviour
{
    public События действия;
    public int вызовы;

    public void Повторить()
    {
        вызовы++;
        if (вызовы < 40) действия.Вызвать();
    }

    public void УдалитьПервое()
    {
        действия.события.RemoveAt(0);
    }

    public void Записать() => вызовы++;
}
