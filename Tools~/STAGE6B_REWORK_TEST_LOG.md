# Протокол Unity и Python

Unity 6000.5.5f1. Код кандидата fe81107, тестовые уточнения внесены после этого коммита. Использован облегчённый пакет с теми же C# и asmdef, без полного набора ресурсов. Ниже сохранены маркеры фактических запусков.

## Stage6BReworkLite6.log

```text
RUNITY_REWORK_SKIP T05 subscriptions Requires Play Mode
RUNITY_REWORK_SKIP T05 textures Requires Play Mode
RUNITY_REWORK_PASS T06 particles
RUNITY_REWORK_PASS T06 prefab
RUNITY_REWORK_PASS T07 colliders
RUNITY_REWORK_PASS T08 grid
RUNITY_REWORK_PASS T08 refusal
RUNITY_REWORK_PASS T10 zone
RUNITY_REWORK_PASS legacy safety
RUNITY_REWORK_PASS legacy dependencies
RUNITY_REWORK_PASS stage6 regression
RUNITY_REWORK_PASS UI Undo
RUNITY_STAGE6B_BENCH_PASS
RUNITY_REWORK_PASS editor creation performance
Exiting without the bug reporter. Application will terminate with return code 0
```

## Stage6BReworkPlayFinal2.log

```text
```

## Stage6BReworkMutation.log

```text
RUNITY_MUTATION_DETECTED T10 Zero must clear timers during pause
RUNITY_MUTATION_DETECTED T06 Preset Undo failed
Exiting without the bug reporter. Application will terminate with return code 0
```

## Stage6BReworkBaseline.log

```text
RUNITY_STAGE6B_BENCH_PASS
Exiting without the bug reporter. Application will terminate with return code 0
```

Python unittest discovery — 58 тестов, 3 пропуска, ошибок нет. RUNITY_TEMP указывал на RunityTemp.

В первом успешном Play Mode запуске Unity Search Database записал ArgumentOutOfRangeException при индексировании на старте. Проверки видео и мигания завершились PASS. Это исключение среды не устранено. Первые попытки тестов обнаружили ошибки тестовой сцены и выбора экземпляра prefab, исправленные перед успешным запуском.

Мутации T10 и T06 выполнены в отдельной копии пакета удалением очистки таймеров и записи Undo соответственно. Ожидаемые ошибки проверок обнаружены. Исходный пакет мутациям не подвергался.

## Play Mode, раздельные маркеры

```text
RUNITY_REWORK_PASS T05 subscriptions Play Mode
RUNITY_REWORK_PASS T05 textures Play Mode
RUNITY_REWORK_PASS T09 blink Play Mode
RUNITY_STAGE6B_PLAY_PASS
```

## Компиляция Stage6BReworkLite4.log

```text
*** Tundra build success (3.18 seconds), 6 items updated, 836 evaluated
AssetDatabase: script compilation time: 6.521001s
```

## Компиляция Stage6BReworkLite6.log

```text
*** Tundra build success (3.97 seconds), 5 items updated, 836 evaluated
AssetDatabase: script compilation time: 5.040040s
```
