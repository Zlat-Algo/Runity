# Stage 6B performance evidence

Candidate 4ab7aca965fefcb4fcd3c5a51981f0f543d4506c, baseline 9709a615bca16c2b5802de7c81da803a98fdfea9. The candidate package was exported from Git and 2,038 Runtime/Editor/package files matched Git blob hashes after CRLF normalization where needed. The candidate launch checked PackageInfo.resolvedPath before measurement. The baseline Unity log resolved Stage6BValidationBasePackage; selected source files match the baseline after CRLF normalization. See source-verification JSON files.

## Native-width GUI comparison

gui-base.json and gui-exact.json contain raw event timings. Each inspector has three successive series of 300 Layout and 300 Repaint events after 30 warmup events per phase. Unity 6000.5.5f1, DX11, dark, 400 points verified native width, 100% scale. Timing covers GUILayout area, InspectorTitlebar and OnInspectorGUI in a utility EditorWindow, not a docked Inspector. Times are milliseconds. The three series share one process per package. Both runs use the same common fixture and benchmark script, documented in fixture.patch.

| Inspector | Layout p95 baseline | Layout p95 candidate | Repaint p95 baseline | Repaint p95 candidate |
|---|---:|---:|---:|---:|
| ВыводЗначения | 2.446/2.751/2.709 | 2.931/2.289/2.419 | 4.258/5.397/5.796 | 9.585/4.066/3.782 |
| АниматорИгрока | 1.760/1.543/1.587 | 1.597/1.877/1.841 | 4.793/4.721/6.529 | 3.486/3.476/3.692 |
| Шарнир2D | 2.303/2.059/2.808 | 2.146/2.223/2.083 | 3.255/3.091/5.006 | 3.656/3.751/3.576 |
| Вода | 2.728/2.873/3.868 | 1.704/1.710/1.709 | 5.383/5.063/5.543 | 3.074/2.978/2.862 |

All 24 rows passed native-width and sample-count checks. GC.GetAllocatedBytesForCurrentThread failed the 4096-byte probe in both runs. GC is unavailable, not zero. No Inspector-specific allocation profile was obtained. Candidate CreateEditor measurements ran before its GUI session, while baseline GUI did not have that prelude. GUI timings are variable and the comparison is not a controlled independent-process study.

## CreateEditor

exact-create.json records candidate creation and destruction separately, 50 warmup pairs and 300×3 samples per inspector. Creation is not GUI drawing. Water creation medians were 0.2911/0.3185/0.2703 ms and p95 0.4936/0.6241/0.4916 ms. Destruction medians were approximately 0.0042 ms. Allocation probe failed. A same-harness baseline run also completed, as shown below.

Historical raw results in Tools~/Stage6BManualRework20261230/Performance/CreateEditor-{9709a61,d56b4b5,5227d3e}.json showed Water median of medians 0.2773 → 0.3866 ms and p95 0.5854/0.6618/0.6526 → 0.7502/1.3449/0.9888 ms. The earlier tail was not reproduced in the exact candidate run. Water edit-mode OnEnable and OnDisable paths are unchanged. Static GUIContent changes initialize once, and drawing changes are outside CreateEditor. No causal attribution established.

## Historical Layout/Repaint

Tools~/Stage6BPerformance/{BeforeLayout,AfterLayout}.json compared 9709a61 and eeee76c with 30 samples per event and a synthetic 400-point region in an 800-point view. Those files report zero GC but do not establish supported allocation measurement. The native-width measurements above address those four cases at 400 points in one detailed state. [The previous package report](PREVIOUS_PACKAGE.md) records the initial provenance correction.

Performance acceptance remains open pending judgment of residual variability and unsupported GC attribution.

### Same-method baseline CreateEditor

base-create.json and exact-create.json use the same phase timer in a Unity GUI process, 50 warmup pairs and 300×3 samples. The runtime package path was checked before measurement. Times below are creation p95 in milliseconds. Both GC probes returned unsupported.

| Inspector | Baseline p95 | Candidate p95 |
|---|---:|---:|
| ВыводЗначения | 0.8546/0.6288/0.6426 | 1.3909/0.5135/0.5283 |
| АниматорИгрока | 0.8055/0.6676/0.7545 | 0.7954/0.8630/0.4610 |
| Шарнир2D | 0.9229/0.9649/0.6629 | 0.5164/0.5253/0.5443 |
| Вода | 0.6154/0.6986/0.7056 | 0.4936/0.6241/0.4916 |

The [phase timer source](Perf128.cs) reproduces the separate CreateEditor and destruction measurements. Set `RUNITY_PERF128_OUT` and check `PackageInfo.resolvedPath` before invoking the timer in the isolated Editor. To verify the GUI fixture changes against this tree, run `git apply -p0 --check Tools~/Stage6BClosure128/Performance/fixture.patch`. The two resolved-path markers and phase completion markers are in `base-create-final.log` and `gui-exact-fresh.log` in the working evidence directory. The repeated Water p95 signal was lower than the baseline in all three series. This does not isolate a cause for the historical tail; no production optimization was made on that basis.
