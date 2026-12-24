using UnityEngine;

// Копируется в обычную сборку изолированного проверочного проекта.
[DefaultExecutionOrder(-1000)]
public sealed class Stage065CameraPlayProbe : MonoBehaviour
{
    public Персонаж player;
    public КамераВокругИгрока orbit;
    public bool finished;
    public string failure;
    float elapsed, startYaw, startDistance;
    Vector3 startPosition;
    int phase = -1;

    void Update()
    {
        if (finished) return;
        int next = Mathf.Min(14, (int)(elapsed / 1.5f));
        if (next != phase)
        {
            if (phase >= 0)
            {
                float distance = Vector3.ProjectOnPlane(player.transform.position - startPosition, Vector3.up).magnitude;
                float yaw = Mathf.Abs(Mathf.DeltaAngle(startYaw, orbit.transform.eulerAngles.y));
                int movement = phase % 7;
                if (movement != 6 && distance < 0.3f) failure = "Нет перемещения, этап " + phase;
                if ((movement == 0 || movement == 3 || movement == 6) && yaw > 12f)
                    failure = "Самопроизвольный поворот, этап " + phase + ": " + yaw;
                if (phase >= 7 && yaw > 12f) failure = "Поворот без автоследования, этап " + phase + ": " + yaw;
                if (phase == 1 && yaw < 30f) failure = "Нет непрерывного доворачивания";
                if (movement == 6 && distance > 0.2f) failure = "Движение после остановки";
            }
            phase = next;
            if (phase >= 14) { finished = true; return; }
            orbit.следоватьЗаДвижением = phase < 7;
            startPosition = player.transform.position;
            startYaw = orbit.transform.eulerAngles.y;
        }
        Vector3 forward = КамераВокругИгрока.НаправлениеДвижения(player.transform);
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 direction = (phase % 7) switch
        {
            0 => forward, 1 => -right, 2 => right, 3 => -forward,
            4 => (forward + right).normalized,
            5 => Vector3.Slerp(forward, right, Mathf.PingPong(elapsed * 2, 1)),
            _ => Vector3.zero
        };
        if (direction.sqrMagnitude > 0) player.ИдтиВ(direction);
        elapsed += Time.deltaTime;
    }
}
