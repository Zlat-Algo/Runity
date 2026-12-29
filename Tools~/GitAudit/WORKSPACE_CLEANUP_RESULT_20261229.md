# Очистка первой очереди — 2026-12-29

## Итог

Удалено 0 из 28 каталогов. Инструмент выполнения отклонил пакетное удаление и отдельную команду Remove-Item для Cognitive124Audit с сообщением «blocked by policy». Обход не выполнялся. Все 28 каталогов после попытки присутствуют.

## Контроль

Проверены абсолютные пути, атрибуты перенаправления, вложенные Git-метаданные и список worktree. В момент проверки процессов Unity и связанных инструментов не обнаружено. Корневой D:\UnityProject\RunityTemp исключён. Вложенный D:\UnityProject\RunityTemp\RunityTemp проверен отдельно, удаление не выполнено.

- Stage6 пропущен из-за TestPackage/.git.
- RegressionAudit-20261223-1311 пропущен из-за publish-main/.git.
- Остальные 26 прошли предварительный обход без обнаруженных перенаправлений и Git-метаданных, но удаление заблокировано инструментом. Каталоги `Cognitive124Audit`, `OfflineValidation`, `VisualReview127Project`, `Runity1261Warm`, `Validation1261`, `Runity126Clean`, `RunityValidation`, `Runity1261Events`, `RunityTemp`, `Runity128ImageProbe`, `Runity129BaselineProbe`, `Runity130Registry`, `Runity130RegistryMirror`, `Runity130SearchProbe`, `Runity126Build`, `Stage026-Install`, `Stage027-Install-8820c0d`, `Stage027-Migrate`, `Stage042-Verify`, `Stage043-Probe`, `Stage043-Verify`, `Stage045`, `Stage5Lean`, `Runity-1134-Verify`, `LifecycleUUM148454`, `UXPilot01`.

## Сохранено

В D:\UnityProject\RunityTemp\WorkspaceCleanupEvidence20261229 сохранены 178 файлов с проверкой SHA-256 и manifest.json. Отдельно скопированы и сверены ещё два скрипта UXPilot01. Материалы включают минимальный пример UUM-148454 с настройками и журналом, исходники и снимки UX-пилота, журнал Cognitive124Audit, сцену и рендеры WaterReview, результаты проверок RunityValidation и журналы импорта Runity130RegistryMirror. Целые проекты не архивировались. Данные не отправлялись на GitHub.

## Диск D

До сохранения материалов и попытки очистки свободно 8 336 932 864 Б. После попытки свободно 8 323 878 912 Б. Изменение −13 053 952 Б, включая запись сохранённых материалов и возможную фоновую активность. Удалением освобождено 0 Б.

Вторая очередь GitAudit, актуальные среды Stage6B, PackageCache, Git worktree и Witchy не изменялись. AGENTS.md, main, upm и Stage 7 не изменялись. Для завершения очистки требуется разрешённый инструмент удаления. Повторять проверку путей и процессов перед любой последующей попыткой.
