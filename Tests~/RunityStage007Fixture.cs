using UnityEngine;

// Копируется в отдельный проверочный проект вместе со сценарием этапа 007.
public class RunityStage007Fixture : MonoBehaviour
{
    public Таймер таймер;
    public int вызовы;

    public void Отметить() => вызовы++;
    public void Перезапустить()
    {
        вызовы++;
        таймер.ЗапуститьНа(10);
    }
    public void Остановить()
    {
        вызовы++;
        таймер.Остановить();
    }
}
