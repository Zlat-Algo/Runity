# Functional acceptance at e149014

Unity 6000.5.5f1, isolated VisualReview127Project. Package exported from e149014.
All 3,878 Git blobs checked, with 2,031 CRLF-only conversions and zero mismatches.

- Context copy PASS. Invoked the actual Runity context callbacks via reflection on Rigidbody2D wrappers. Mass transferred and Undo/Redo restored values. This is a callback test, and the menu was not clicked.
- Mixed copy PASS. Unity EditorUtility.CopySerialized preserved an event list with a literal and a component-bound argument, including target and source references. Changing the source and invoking the copied event resolved the new value. SerializedObject mixed selection edit and Undo passed. Native Inspector clipboard interaction remains NOT RUN.
- Four packaged scenes loaded in Play Mode with zero missing scripts. Башня 647 components, Деревня 1061, Меню 96, Сетевая игра 207. First pass observed 40 editor updates per scene, so this is a brief smoke test. Network gameplay and interactive gameplay remain unverified.
- Six catalog menu routes remain NOT RUN as native clicks. Metadata checks are separate evidence. Actual search and menu navigation remain NOT RUN.

Sources Functional149Runner.cs and Functional149Mixed.cs. Logs Functional149Copy.log and Functional149PlayRetry.log. A second run checking 120 distinct runtime frames and counting runtime errors is in progress, see Functional149PlayFrames.log when complete.
