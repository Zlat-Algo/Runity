using UnityEngine;

// Скопируйте вместе со сценарием этапа 009 в отдельный проверочный проект.
public class RunityStage009Probe : MonoBehaviour
{
    public Спавнер спавнер;
    public ИгровоеМеню меню;
    public Собеседник собеседник;
    public ОкноДиалога окно;
    public Диалог диалог;
    public int вызовы;
    public int выходы;

    public void ПриКопии()
    {
        вызовы++;
        if (вызовы == 1) спавнер.СрочныйСпавн();
    }

    public void ОткрытьПаузу() => меню.Пауза();
    public void ВыключитьСобеседника() => собеседник.enabled = false;
    public void ПовторитьДиалог() { вызовы++; окно.Начать(диалог); }
    public void ПриКасании() => вызовы++;
    public void ПриВыходе() => выходы++;
}
