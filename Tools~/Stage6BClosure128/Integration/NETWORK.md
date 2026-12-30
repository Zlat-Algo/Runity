# Проверка сетевых событий

Unity 6000.5.5f1, Stage6BValidation, код пакета из `d4c354d8f734bae71647802ceed29f380876fdba` (совпадает с `e6b54ea` после нормализации пробельных строк). Два NetworkManager в одном Editor, UDP через 127.0.0.1. Сначала проверены порядок событий 0/1, добавление и удаление события 2. Затем 60 событий с чередующимися индексами отправлены в течение 62 секунд. На хосте и клиенте подтверждён порядок без потерь и повторов. Проверка не покрывает WAN, переподключение или многочасовой сеанс.

Исходный журнал: D:/UnityProject/RunityTemp/Stage6BNetworkSoak.log. SHA-256: `5f8f25cea71f666e39327ba13798c6ec2446d9532c1d0ba71cc4aa95f4be752c`.

    RUNITY_NETWORK_LOOPBACK_PASS two managers, UDP, ordered 0,1 appended 2 removed 2
    RUNITY_NETWORK_SOAK_PASS 60 ordered UDP events over 62 seconds

Для повторения скопировать Stage6BNetworkSoak.cs в Assets/Editor изолированного проекта, использовать существующий Assets/Stage6BNetworkFixture.prefab или подготовить его методом Stage6BNetworkSoak.Prepare. Запустить `-batchmode -nographics -executeMethod Stage6BNetworkSoak.RunBoth` без флага `-quit`.

## Видео

Два запуска диагностического видео по HTTP в изолированном проекте отклонены инструментом запуска команд до старта Unity с сообщением «blocked by policy». Локальный HTTP-сервер остановлен. Удалённое видео остаётся NOT RUN; прежние проверки локального видео сохраняют свой отдельный статус.
