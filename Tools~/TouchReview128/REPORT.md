# Касание compound trigger verification

Base 4ab7aca. Unity 6000.5.5f1, isolated Stage6BValidation batch, package worktree TouchReview128.

## Findings and change

Trigger callbacks provide the other collider but omit the local collider. The previous cleanup accepted intersecting AABBs as proof of contact. Two spheres or circles can have intersecting bounds without overlapping. Disabling the actually overlapping local shape could therefore leave an owner inside indefinitely.

The cleanup now uses ComputePenetration for supported 3D pairs and Collider2D.Distance for 2D pairs. It keeps existing callback counts until no eligible overlap remains, avoiding a second decrement when a delayed Exit arrives. Known local collision shapes are checked for enablement. Unsimulated 2D bodies and disabled 3D collision detection are excluded. The layer matrix is not used as a contact veto because per-collider and body layer overrides can permit contacts.

## Results

The Unity batch compiled and tested e09d61e05404dd536c836a1b334cb9a6c22b55c5. The log is D:/UnityProject/RunityTemp/Touch128PlayUnity2.log. Synthetic callback tests passed for 3D and 2D overlapping bounds and mode transition. A real Play Mode test passed for 3D and 2D native entry, mode switch and disabling the overlapping local shape while another shape's bounds still overlapped. The runner logged TOUCH128_SUMMARY PASS and TOUCH128_PLAY PASS. The cost probe ran 100 Update calls with 100 synthetic 3D contacts and one local sphere in 22.466 ms total, about 0.225 ms per Update. This is an Editor measurement without a baseline or allocation profile.

The subsequent e1fd397020ad9097273904d2c2d210ce2e0045ea change only removes the global layer and explicit pair ignore vetoes and was not separately compiled in this run. The test did not cover layer overrides.

## Limits

Local trigger pair identity is unavailable. Unsupported 3D shape pairs retain the bounds fallback. A geometrically overlapping shape that is explicitly ignored or excluded by layer overrides may still hold a contact until Unity reports Exit or no eligible overlap remains. Multiple shapes in a 2D composite and delayed Exit followed by immediate re-entry remain unverified. No full performance acceptance is claimed.

## Reproduction

Copy Tests~/TouchPlay128.cs into Assets, and TouchBatch128.cs and TouchPlayRunner128.cs into Assets/Editor in an isolated Unity project with this package. The runner creates a temporary scene and writes its result to D:/UnityProject/RunityTemp/Touch128PlayResult.txt. Run Unity with -batchmode -nographics -projectPath <isolated-project> -executeMethod TouchPlayRunner128.Run -logFile <log>. Do not pass -quit because the runner enters Play Mode and exits on completion. The scripts are intended for the Windows RunityTemp environment and require the package's dependencies.

## Exact source rerun

The integrator reran the fixtures in Unity 6000.5.5f1 against worktree `d4c354d8f734bae71647802ceed29f380876fdba` with the layer vetoes removed. Both synthetic geometry tests, the mode transition, and the native Play assertions passed. The same cost probe completed in 20.7269 ms total, about 0.207 ms per Update. Source log: `D:/UnityProject/RunityTemp/Stage6BTouchFinal.log`. Independent Luna review supports narrow integration and leaves general acceptance open for the limits above.
