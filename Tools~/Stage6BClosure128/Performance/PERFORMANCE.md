# Stage 6B performance evidence

Reviewed 4ab7aca965fefcb4fcd3c5a51981f0f543d4506c. Performance acceptance remains open.

## Historical Layout/Repaint comparison

Source Tools~/Stage6BPerformance/{BeforeLayout,AfterLayout}.json. These rows compare 9709a61 and eeee76c, not 4ab7aca. 30 samples per event, synthetic 400-point region in an 800-point view. Values are p95 milliseconds. GC zero in these files cannot establish zero allocations.

| Inspector | Layout before → after | Repaint before → after |
|---|---:|---:|
| ВыводЗначения | 2.3928 → 4.2596 | 3.5010 → 6.9791 |
| АниматорИгрока | 1.3135 → 2.4821 | 2.6618 → 4.4288 |
| Шарнир2D | 1.7840 → 3.2414 | 2.6860 → 3.8844 |
| Вода | 2.7054 → 3.0047 | 4.3903 → 5.0426 |

## CreateEditor historical raw reanalysis

Source Tools~/Stage6BManualRework20261230/Performance/CreateEditor-{9709a61,d56b4b5,5227d3e}.json. Three series each, 300 samples per series. Water median of series medians 0.2773 → 0.3866 ms. Water p95 by series 0.5854/0.6618/0.6526 → 0.7502/1.3449/0.9888 ms. Allocation counters recorded −1. Creation timing excludes destruction; it does not measure GUI. The observed increase is a signal with unisolated editor and background effects. Water edit-mode OnEnable and OnDisable paths are unchanged. Static GUIContent changes initialize once, and drawing changes are not measured by CreateEditor. No causal attribution established.

## New run

A separate isolated candidate package was extracted from 4ab7aca. Perf128.cs measures creation and destruction separately, with 50 warmup iterations and three series of 300 per inspector, checking the thread allocation counter against a 4096-byte allocation. Unity 6000.5.5f1 batch launch was attempted. Baseline startup timed out before executeMethod, after initial imports, and was stopped. Candidate startup was in progress at the time of this report. No new GUI timings or GC results are claimed.

## Свежий запуск с предыдущим пакетом

Unity batch завершился с кодом 0. [Сырые данные](CreateEditor-PriorPackage.json) содержат отдельные CreateEditor и DestroyImmediate. У Воды медианы CreateEditor по трём сериям 0,2703/0,2724/0,2944 мс, p95 0,4826/0,5117/0,6433 мс. Прежний пик 1,345 мс в этой серии не воспроизведён. Проба счётчика аллокаций не прошла, поэтому GC помечен как недоступный. Для вывода о сопоставимой производительности нужна база из того же прогона и отдельное парное измерение GUI.

Update on provenance: the attempted manifest substitution did not match the entry. The Unity package-resolution log shows `Stage6BManualRework/CandidatePackage`, whose output-source inspector still renders the previous «Объект» caption. This run previously had the wrong 4ab7aca label. It cannot establish the latest candidate performance, including the GUI run captured with the same package path. Treat the results as an additional measurement on the previous local package pending a verified pin.
