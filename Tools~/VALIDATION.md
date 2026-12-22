# Проверка Runity

Из корня пакета в PowerShell запустите

```powershell
python -B Tools~/verify.py --unity "D:/Unity/6000.5.5f1/Editor/Unity.exe" --require-unity --il2cpp --timeout 1200
```

Скрипт собирает UPM-снимок, создаёт изолированный проект, выполняет импорт, Edit Mode и Play Mode. Флаг `--il2cpp` дополнительно собирает Windows x64 с IL2CPP и High stripping, запускает игрока и проверяет вызовы событий и чтение значений. Для сборки нужны Windows Build Support (IL2CPP), Visual Studio с C++ и Windows SDK. Код 1 означает ошибку, код 2 означает пропуск обязательной проверки.

В сборке проверочного игрока временно исключаются ресурсы визуализации Runity. Это сокращает перебор вариантов шейдеров. После сборки ресурсы возвращаются в снимок. Исходники runtime и сгенерированные привязки участвуют в сборке.

Временные материалы и отчёт находятся в `RunityTemp/RunityValidation`. Путь можно задать через `RUNITY_TEMP`. Скрипт удаляет только собственные файлы и кэш проверочного проекта. Для повторного запуска Unity без Python и .NET проверок используйте `--unity-only`. Для проверки исходников используйте `--skip-unity`.

Если реестр Unity недоступен или долго отвечает, можно использовать кеш существующего проекта с совпадающей версией Unity

```powershell
python -B Tools~/verify.py --unity-only --require-unity --il2cpp --unity "D:/Unity/6000.5.5f1/Editor/Unity.exe" --offline-lock "D:/UnityProject/Witchy/Packages/packages-lock.json" --package-cache "D:/UnityProject/Witchy/Library/PackageCache" --timeout 1200
```

Этот режим создаёт локальные ссылки на пакеты, версии которых указаны в исходном lock-файле. В отчёте он отмечается как offline cache overrides. Для проверки обычного разрешения зависимостей запустите команду без двух параметров кеша. `--import-timeout` задаёт предел времени импорта в секундах.

Перед выпуском обновите версию по AGENTS.md, закоммитьте изменения и соберите снимок командой `python -B Tools~/build_upm.py <пустая-папка>` в RunityTemp. Отправьте main и upm обычным push и сравните содержимое. Tests~, Tools~ и .github исключены из снимка.
