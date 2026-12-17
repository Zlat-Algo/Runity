using UnityEngine;

namespace RunityStage006
{
    // Для проверки сериализации скопируйте этот файл в Runtime/Scripts пакета в тестовом проекте.
    public class RunityStage006Fixture : MonoBehaviour
    {
        public Событие событие;
        public int вызовы;
        public GameObject полученныйОбъект;
        public Sprite полученныйСпрайт;
        public Объект ОбъектСвойство { get; set; }
        public Спрайт СпрайтСвойство { get; set; }

        public void ПринятьОбъект(Объект староеИмя)
        {
            полученныйОбъект = староеИмя;
            вызовы++;
        }

        public void ПринятьСпрайт(Спрайт спрайт)
        {
            полученныйСпрайт = спрайт;
            вызовы++;
        }
    }
}
