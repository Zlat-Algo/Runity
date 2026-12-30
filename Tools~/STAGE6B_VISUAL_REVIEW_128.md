# Stage 6B visual review at 4ab7aca

## Scope and evidence

Reviewed the actual PNGs in Tools~/VisualReview127/ManualRework20261230 and the native JPGs in its Native directory. The PNGs are Inspector render captures. The native JPGs are docked Unity screenshots at earlier revisions as recorded in INDEX.md. No new native interactions were performed.

## Findings

- ГруппаЭлементов at 260 light and 400 dark has readable direction buttons and the spaced alignment caption «Слева сверху». The narrow fields remain legible.
- Шарнир2D at 260 dark wraps the automatic point checkbox label and shows the second point explanation beneath its fields. Частицы at 260 dark shows a readable preset label and explanatory warning. ФизическоеТело2D at 260 dark truncates the selected movement mode in the popup field. The popup contents were not captured.
- Вода at 260 dark shows the paused transfer warning wrapped within the width and the underwater checkbox next to its caption. The native 260 JPG shows the same warning in a docked Inspector. Light captures were absent in the published matrix.
- ВыводЗначения at 260 light and 800 dark shows the pair caption, object, selected member and separator. The generic information message remains visible even with a selected member and the constant-value button is present. The native picker JPG shows the nested Здоровье menu and distinguishable member names. It is from c115622. The native bound JPG is from bebc09a.
- At 4ab7aca the source selects «Источник максимума» for percentages, «Источник второго числа» for a pair and «Второй источник» for mixed selections. The label is drawn above the source controls. The 4e456ae change removes the repeated object label at narrow widths. A fresh visual capture at this revision is still needed to verify the final rendering.

## Attempted supplemental capture

A detached worktree at D:/UnityProject/RunityTemp/VisualReview127Source was created at 4ab7aca965fefcb4fcd3c5a51981f0f543d4506c. An isolated project at D:/UnityProject/RunityTemp/VisualReview127Project used a local copy of the capture runner restricted to Water at 260, 400 and 800 in light theme. The two graphics-enabled batch launches stalled before the capture method ran. Logs are D:/UnityProject/RunityTemp/WaterLight4ab7aca.log and WaterLight4ab7aca-retry.log. No supplemental images were produced.

The native computer-use helper timed out on list_windows after retry and JavaScript session reset. No native input was issued after recovery failed. Final docked Inspector, additional open menus, keyboard focus and scrolling remain NOT RUN. Visual acceptance remains partial.
