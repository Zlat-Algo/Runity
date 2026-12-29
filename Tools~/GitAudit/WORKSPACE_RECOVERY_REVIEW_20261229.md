# Пересмотр восстановления рабочей среды — 2026-12-29

## Решение для согласования

Заменяет предложение чистить отдельные кэши из [исходного плана](WORKSPACE_RECOVERY_20261229.md). Приоритет — целые устаревшие проекты и их контейнеры. Ничего не удалено, не перемещено и не архивировано. Unity не запускалась. Исходные файлы Witchy, main, upm и Stage 7 не изменялись. Опубликована только документация в review/1.27.

Первая очередь ниже содержит 28 непересекающихся корневых каталогов. Для десяти каталогов с доступными замерами суммарно 19 115 597 123 Б (около 17.80 GiB). Это верхняя оценка логического объёма выбранных строк до сохранения нужных материалов, не гарантированный выигрыш. Остальные строки первой очереди в эту сумму не входят. Для второй очереди три корня дают 6 335 715 529 Б (5,90 GiB) до сохранения доказательств. Итого по измеренным строкам двух очередей около 23.70 GiB. Фактическое освобождение зависит от hardlink, сжатия, работающих процессов и сохраняемых данных.

**Полностью воспроизводимых проектов с доказанной идентичностью всех исходников не установлено.** Девять небольших кандидатов проверены по Assets, ProjectSettings и Packages против blobs локальных review/1.27, stage6b-work, stage6b-rework, gitaudit-gr-review-127 и gitaudit-remediation-127. Совпадение содержимого могло быть без совпадения пути. Для текстов дополнительно сравнивался LF. Несовпавшие файлы есть даже у пустых проектов из-за ProjectSettings. Исторические коммиты и все внешние источники этим сравнением не исчерпаны. Метаданные GUID, зависимости, содержимое корня и игнорируемые файлы требуют отдельной проверки. Это не доказательство утраты файла повсюду.

Списывать устаревшие проекты предлагается по решению о ненужности их уникальных фикстур и результатов. Не требуется хранить старый проект ради гипотетического повторения. Перед согласованным удалением проверить ссылки на нужные результаты и выбрать, что сохранить отдельно. Данные не переносились. Если владелец хочет сохранить конкретную уникальную фикстуру, её следует выделить с .meta и зависимостями, затем пересмотреть удаление корня.

## Единый список предлагаемого удаления

Все пути относительно `D:\\UnityProject\\RunityTemp`. Первая очередь — предложить удаление целиком после согласования потери указанных старых данных и проверки отсутствия активных писателей. Прочерк означает, что замер не завершён. Байтам исходного плана 29 декабря присвоен статус оценки, а не свежего замера.

| Первая очередь | Логические байты |
|---|---:|
| `Cognitive124Audit` | — |
| `OfflineValidation` | 3 953 673 775 |
| `VisualReview127Project` | 2 990 559 684 |
| `Runity1261Warm` | 2 870 774 664 |
| `Validation1261` | 2 610 396 196 |
| `Runity126Clean` | 2 068 734 134 |
| `RunityValidation` | 1 393 227 507 |
| `Stage6` | 1 302 719 076 |
| `Runity1261Events` | 984 911 315 |
| `RegressionAudit-20261223-1311` | 918 380 399 |
| `RunityTemp` | — |
| `Runity128ImageProbe` | — |
| `Runity129BaselineProbe` | — |
| `Runity130Registry` | — |
| `Runity130RegistryMirror` | — |
| `Runity130SearchProbe` | — |
| `Runity126Build` | 22 220 373 |
| `Stage026-Install` | — |
| `Stage027-Install-8820c0d` | — |
| `Stage027-Migrate` | — |
| `Stage042-Verify` | — |
| `Stage043-Probe` | — |
| `Stage043-Verify` | — |
| `Stage045` | — |
| `Stage5Lean` | — |
| `Runity-1134-Verify` | — |
| `LifecycleUUM148454` | — |
| `UXPilot01` | — |

Крупные источники риска первой очереди. OfflineValidation и Validation1261 содержат вложенные RunityValidation с отчётами и результатами IL2CPP/событий. RunityValidation и RunityTemp содержат журналы, JSONL, пакеты и сборки. RegressionAudit содержит AuditRunner.cs, Python-скрипты и probes. Stage6 и VisualReview127Project содержат визуальные материалы и фикстуры. Сверить нужные результаты с опубликованными индексами и решить, какие уникальные старые материалы списать. Runity1261Warm/Events содержат Fixtures. Установочные и проверочные Stage026–045 содержат собственные тестовые сцены и скрипты. Корневые каталоги могут включать больше данных, чем вложенный проект.

Вторая очередь — целиком после сохранения необходимых доказательств и проверки отсутствия активных процессов. Согласовать отдельно.

| Каталог | Логические байты | Что требуется выделить |
|---|---:|---|
| GitAuditFull127 | 3 837 389 939 | GR3/GR4, probe-input/output, исходные сцены, скрипты, логи импорта и исходные снимки |
| GitAuditGR127Trial | 1 295 517 527 | journal/payload, before/after, third versions, ручное восстановление и Unity-логи |
| GitAuditUnityProbe127Fresh | 1 202 808 063 | baseline/candidate, comparison.json, structural.json и вложенный candidate-project |

Вторая очередь требует проверки полноты доказательств. В GR127Trial rollback-result показывает 19 конфликтов и raw_snapshot_restored=false, manual-recovery-result — 19 сохранённых третьих версий и true. В target70584 журнал неполон. NTFS-проверка выявила потерю ACL/ADS. Хеш основного потока не подтверждает сохранность метаданных. GitAuditFull127RollbackJournal оставить вместе с доказательствами до решения. GitAuditUnityProbe127 также держать до сверки результатов GR.

## Классификация 34 маркеров Unity

R — старая проверка, включена через родительский корень в первую очередь. H — удержать либо рассмотреть во второй очереди с указанными условиями. Размеры вложенных строк не суммировать с родителями. Инвентаризация исходного плана ограничена глубиной двух уровней, некоторые проекты используют отдельные маркеры .runity-project.

| Проект | Решение | Байты проекта | Основание |
|---|---|---:|---|
| `Cognitive124Audit` | R | — | Audit.unity, AuditImage.png, Key/Potion и анимации. Предлагается списать старые фикстуры после явного решения владельца. |
| `GitAuditFull127` | H | 3 837 389 939 | GR3/GR4, исходные сцены, probe-input/output, логи и экспериментальные данные. Кандидат второй очереди после выделения доказательств. |
| `GitAuditUnityProbe127` | H | — | Пробники сериализации GR. Сверить логи и результаты с опубликованными GR-отчётами перед списанием. |
| `GitAuditUnityProbe127Fresh` | H | — | baseline/candidate, structural.json, comparison.json и логи. Родитель содержит вложенный candidate-project. |
| `GitAuditUnityProbe127Fresh/candidate-project` | H | — | Отдельная копия кандидата GR. Входит в предыдущую строку по объёму. |
| `LifecycleUUM148454` | R | — | EditMeDuringPlayMode.cs, фикстура UUM. Списать при отказе от старой проверки. |
| `RegressionAudit-20261223-1311/probes` | R | — | AuditEventsDerived/Fixture, AuditPlayModeFixture. Отчёты и скрипты находятся также в родителе. |
| `Release1261` | H | — | Связанный Git worktree, detached HEAD 90ce859. Не удалять как обычный каталог. |
| `Runity-1134-Verify` | R | — | Историческая проверка 1.13.4. Проверить локальные исходники перед списанием. |
| `Runity1261Events` | R | — | Fixtures и результаты событий 1.26.1. Сохранить только нужные опубликованные результаты. |
| `Runity1261Warm` | R | 2 870 774 664 | Старый прогретый проект 1.26.1, Fixtures и результаты. Не нужен ради возможного повторного запуска. |
| `Runity126Build/project` | R | — | Старый импорт. Учитывать import.log и upm-cache в родителе. |
| `Runity126Clean/project` | R | — | Пустой Assets по осмотру. ProjectSettings и Packages не совпали с выбранными Git-деревьями. |
| `Runity128ImageProbe` | R | 5 524 874 | ImageCrashProbe, ImageProbeRunner, Stage039Transactions. Устаревший сценарий, решить судьбу фикстур. |
| `Runity129BaselineProbe/minimal-project` | R | — | Минимальная копия базовой проверки. В родителе base.tar и скрипты. |
| `Runity129BaselineProbe/project` | R | — | Исправленный вариант проверки. В родителе скрипты offline-registry/run-target и логи. |
| `Runity130Registry/project` | R | 53 751 | Assets пуст; настройки и manifest отдельно. Изучить report.json и import.log в родителе. |
| `Runity130RegistryMirror/project` | R | 111 252 | Стандартные URP/Network assets с .meta; сохранить нужный resume-report из родителя. |
| `Runity130SearchProbe/project` | R | 69 459 | Stage059SearchIsolation.cs и .meta. Устаревшую фикстуру можно списать по согласованию. |
| `RunityValidation/project` | R | — | Events1261Review, GraphicalReview, WaterReview и сцены. Нужные результаты находятся в родителе. |
| `Stage026-Install` | R | — | Старая установка 026. Сопоставить результаты с Stage026-Results. |
| `Stage027-Install-8820c0d` | R | — | Старая установка 027, источник версии указан в имени. |
| `Stage027-Migrate` | R | — | Stage027References.controller, Runtime/Editor. Уникальность исходников требует решения. |
| `Stage042-Verify` | R | — | Stage041Fixture.cs и Stage042Fixture.cs, историческая фикстура. |
| `Stage043-Probe` | R | — | Probe.unity, Rect.unity и Stage043Fixture.cs. |
| `Stage043-Verify` | R | — | Stage043Fixture.cs. Git-клоны Stage043-Main/UpmWork сюда не входят. |
| `Stage045/verify` | R | 56 276 770 | Stage045WindowChecks.cs; родитель содержит compare-скрипты, stub и логи. |
| `Stage5Lean/Project` | R | — | Project плюс Package, event-catalog и логи компиляции в родителе. |
| `Stage6/VisualReview127Project` | R | — | Старые визуальные Fixtures и Stage6Probes. Нужные кадры сверить с опубликованным индексом. |
| `Stage6BValidation` | H | 696 413 415 | Текущая проверка Stage 6B, .meta и Editor отличаются от выбранных Git-деревьев. Сохранить актуальные логи/результаты. |
| `Stage6BValidationBase` | H | 70 106 | Базовый вариант Stage 6B. Сопоставить используемые исходники и версии с протоколом приёмки. |
| `Stage6BValidationLite` | H | 376 408 977 | Lite содержит DisabledEditor и отдельные тестовые скрипты. Выделить результаты текущего прохода. |
| `UXPilot01` | R | — | UXPilot содержит уникальные изображения и сцены. Списать только с явным решением владельца. |
| `VisualReview127Project` | R | 2 990 559 684 | Исторический визуальный проект, Fixtures и visual-types.txt. Нужные снимки сверить с публикацией. |

## Остальные каталоги

Каждый из 150 верхних каталогов отнесён к одной группе. Первая очередь указана выше. Следующие группы не входят в её сумму.

### Удержать до отдельного решения

`GitAuditDocs127` (230 105 476 Б), `GitAuditFull127` (3 837 389 939 Б), `GitAuditFull127OldPackageCache` (1 219 008 462 Б), `GitAuditFull127RollbackJournal` (11 258 Б), `GitAuditGR127` (175 302 924 Б), `GitAuditGR127Trial` (1 295 517 527 Б), `GitAuditRemediation127` (174 471 584 Б), `GitAuditReview127` (64 808 760 Б), `GitAuditUnityProbe127`, `GitAuditUnityProbe127Fresh` (1 202 808 063 Б), `PackageCache` (1 504 442 857 Б), `Preserved` (862 223 318 Б), `Release1240` (173 510 022 Б), `Release1261`, `Runity1260ReleaseGit` (57 006 120 Б), `Runity1261Publish` (7 455 631 Б), `Runity1261PublishMain` (125 957 684 Б), `Runity126ReleaseMain` (118 939 200 Б), `Runity126ReleaseUpm` (4 605 513 Б), `Runity126RemoteVerify` (62 410 114 Б), `Runity129Release`, `Runity129RemoteVerify`, `Stage043-Main`, `Stage043-UpmWork`, `Stage053Release`, `Stage6B`, `Stage6BLegacyAssets`, `Stage6BRework`, `Stage6BValidation` (696 413 415 Б), `Stage6BValidationBase`, `Stage6BValidationLite`, `stage6-editor`, `stage6-editor-src`, `stage6-integration`, `stage6-runtime`.

### Доказательства и исходные материалы

`GitAudit-20261228` (499 361 Б), `Results` (160 164 733 Б), `Runity126Checks` (1 397 967 Б), `Runity126Final` (724 403 013 Б), `Runity129Evidence`, `Runity129ValidationPreserved`, `Runity130Evidence`, `Runity130Probe`, `Stage024-Results`, `Stage026-Results`, `Stage027-Results`, `Stage028-Results`, `Stage053Validation`, `Stage6B-After`, `Stage6B-After-initial`, `Stage6B-After125`, `Stage6B-AfterEvents`, `Stage6B-AfterLight`, `Stage6B-AfterLightTimed`, `Stage6B-AllCheck`, `Stage6B-Before`, `Stage6B-Before125`, `Stage6B-BeforeEvents`, `Stage6B-BeforeLightTimed`, `Stage6B-CombinedAfter`, `Stage6B-CombinedBefore`, `Stage6B-FinalAfter`, `Stage6B-FinalBefore`, `Stage6BVisualDec29`, `UXPilotIndependent`.

### Условные вторичные кандидаты

`BaseNetwork127Compile` (2 533 651 Б), `DirectCompile` (2 459 584 Б), `Events1261Baseline0185438` (4 136 358 Б), `Events1261Baseline90ce859` (4 128 994 Б), `GitAuditFull127LibraryFirst` (4 518 301 Б), `GitAuditFull127LibrarySecond` (47 503 871 Б), `GitAuditPythonDeps` (749 326 Б), `Inventory127Build` (42 866 202 Б), `Movement127Compile` (8 148 Б), `Physics127Compile` (2 421 708 Б), `Release125Candidate` (116 723 085 Б), `Review124Snapshot` (116 722 523 Б), `Review1251Package` (116 751 271 Б), `Runity1260ReleaseSnapshot` (116 751 271 Б), `Runity1261Compile` (2 338 434 Б), `Runity1261PublishUpmSnapshot` (116 889 056 Б), `Runity1261Registry` (0 Б), `Runity1261UPM` (116 764 777 Б), `Runity1262Release` (634 624 852 Б), `Runity126FinalSnapshot` (116 504 133 Б), `Runity126ReleaseSnapshot` (116 504 133 Б), `Runity127Upm` (116 506 540 Б), `Runity127UpmFinal` (116 506 604 Б), `Runity127UpmRelease` (116 506 784 Б), `Runity128ImageProbeWarm` (117 355 828 Б), `Runity128UpmSnapshot` (116 537 261 Б), `Runity129Compile`, `Runity129UpmSnapshot`, `Stage021-native-upm`, `Stage021-stable-upm`, `Stage021-upm`, `Stage026-Upm-e065788`, `Stage027-Upm-8820c0d`, `Stage028-Upm-884b7ed9`, `Stage042-UPM`, `Stage043-UPM`, `Stage046-upm`, `Stage047-upm`, `Stage048`, `Stage049`, `Stage050`, `Stage053UpmSnapshot`, `Stage6BBehaviorCandidatePackage`, `Stage6BBehaviorCompile`, `Stage6BCompile`, `Stage6BMutationPackage`, `Stage6BOfflineCompile`, `Stage6BPerfBasePackage`, `Stage6BPerfCandidatePackage`, `Stage6BReworkVisual`, `Stage6BValidationBasePackage`, `Stage6BValidationLitePackage`, `UPM1261`, `VisualReview127Baseline`, `__pycache__`, `icon-python` (2 790 370 Б), `pip-cache` (1 431 547 Б).

Для группы доказательств сохранить только необходимые опубликованные результаты и уникальные исходники после решения владельца. Старые Stage6B-* содержат PNG и capture.json, их происхождение и SHA важны для приёмки. Не подменять ими отсутствующие новые PNG Stage 6B. UXPilotIndependent содержит изображения. Preserved/README.md перечисляет старые локальные изменения, включая 1118 и 1131. Stage6BLegacyAssets содержит сцены и .meta, ожидаемые текущими тестами.

Группа условных вторичных кандидатов содержит компиляторные выходы, снимки пакетов, визуальные базы и зависимости. Удалять целые корни только после сравнения с конкретным опубликованным Git tree, проверки локальных исходников и результатов. GitAuditFull127LibraryFirst/Second — самостоятельные старые библиотеки, проверить диагностическую ценность. Старые offline-кэши и PackageCache не считать восстановимыми без доступных пакетов и lock-файлов. UXPilotIndependent и VisualReview127Baseline проверить на уникальные изображения/исходники. Размеры вторичных кандидатов не включены в оценку выигрыша.

## Git и ограничения

Проверены 20 верхнеуровневых Git-каталогов с GIT_OPTIONAL_LOCKS=0, без fetch/reset/clean. GitAuditDocs127 имеет 2 untracked, GitAuditGR127 — 7, Runity1261PublishMain — 5. В Release1240 unborn HEAD и 2141 tracked изменения. Runity126ReleaseUpm имеет index.lock, locked, 2129 tracked и 827 untracked. Runity126RemoteVerify имеет 2129 tracked изменений. stage6-runtime имеет unborn HEAD, 2716 untracked и index.lock. GitAuditReview127, Runity1261Publish, Runity129RemoteVerify и stage6-editor имеют unborn HEAD. Нулевой status не доказывает публикацию коммитов.

Release1261, GitAuditGR127, GitAuditRemediation127, Stage6B и Stage6BRework связаны с общей базой Git. Последние два имеют чистый статус и HEAD в локальных remote refs. Для Release1261, Stage043-Main, Stage043-UpmWork и Stage053Release публикация локальных коммитов не подтверждена cached refs. Не удалять связанные worktree обычным удалением каталога. Отдельно согласовать судьбу коммитов, индекса, locks и регистрации worktree. Ни fetch, ни синхронизация не выполнялись.

В корне RunityTemp дополнительно 437 файлов, 433 592 442 логических Б. Логи, скрипты, индексы и неизвестные файлы в предложение удаления каталогов не включены. Общий объём исходного плана 41,19 GiB для каталогов не является текущим точным замером. Свободное место при этом проходе сообщалось как 8 342 118 400 Б. Измерения больших деревьев ограничены нагрузкой диска. Для недомеренных строк размер не выдумывался.

## Предложение для AGENTS.md

Предлагается согласовать изменения раздела «Временные материалы». Сам AGENTS.md не изменён.

- По умолчанию используй Witchy для чтения, статического анализа и проверок без записи. Учитывай запреты пользователя и грязное дерево. Не запускай Unity или операции импорта в Witchy, если они могут изменить файлы без разрешения.
- Изоляцию создавай при обоснованной необходимости записи, разрушительного теста, несовместимых зависимостей или невозможности безопасно использовать Witchy. Сначала оцени существующий подходящий проект. Укажи причину, путь, SHA/манифест, владельца и условие удаления.
- После прохода публикуй результаты и минимальные доказательства в репозитории. Предлагай удалить весь временный проект после проверки уникальных файлов и Git-состояния. Не сохраняй устаревший проект только ради возможного повторного запуска.
- Учитывай незакоммиченные, untracked, ignored, локальные коммиты, журналы восстановления, GUID, ACL/ADS и внешние ссылки. До удаления пользовательских и неизвестных данных получай согласование. Связанные worktree требуют отдельного решения по регистрации Git.
- Веди реестр временных проектов и периодически пересматривай его. Отмечай размер, состояние, доказательства и план удаления. Не создавай очередную полную копию для рутинной проверки.

## Следующий шаг

Согласовать первую очередь и судьбу перечисленных уникальных старых материалов. Отдельно согласовать набор доказательств второй очереди и сохранение Git worktree. Перед фактическим удалением повторно проверить пути, процессы, статус Git и объёмы. Никаких удалений этим отчётом не разрешается. Независимый сабагент проверил критерии и Git-состояние, два других собрали инвентаризацию и замеры.
