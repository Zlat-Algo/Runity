# Проверки машины состояний

Используйте отдельный проект в `D:\UnityProject\RunityTemp` с Runity в зависимостях. Скопируйте `Stage044Fixture.cs` в `Assets`, а `Stage044StateMachine.cs` и `Stage044PlayMode.cs` в `Assets/Editor`. Не переносите fixture в папку Editor.

Проверка сценариев, диагностики, сохранения сцены и сбора членов для линкера

```text
Unity.exe -batchmode -nographics -quit -projectPath <проект> -executeMethod Stage044StateMachine.Run -logFile <журнал>
```

В журнале ожидается `STAGE044 PASS`. Проверка реального запуска и обновления в Play Mode работает без `-quit`.

```text
Unity.exe -batchmode -nographics -projectPath <проект> -executeMethod Stage044PlayMode.Run -logFile <журнал>
```

В журнале ожидается `STAGE044 PLAYMODE PASS`. Обе команды возвращают ненулевой код при провале проверки. Тестовая сцена создаётся в проекте проверки и удаляется после выполнения.
