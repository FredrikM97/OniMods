# Agent instructions

## Git, Build & Testing
- Never create a git commit.
- Run tests or formatting checks (`python3 .github/scripts/check.py`) only when the user asks you to.
- When fixing a bug, add focused regression tests under `tests/` so the issue cannot return.
- Respect `Directory.Build.props`, `Directory.Build.targets`, and `ILRepack.targets`: match the repository's `<TargetFramework>` and `<LangVersion>`, and do not introduce newer C# syntax that breaks compilation against ONI's Mono/.NET runtime.

## Communication & Documentation
- Use plain, direct language with short sentences; skip filler and stiff wording.
- Use tables when they make rules, options, or trade-offs easier to compare.
- Keep the root `README.md` as a short repository overview and index linking to each mod's README.
- Never add release notes, workflows, or technical internals to the root `README.md` unless asked.
- Update READMEs only when user-facing behavior changes or when asked; never document every code edit.
- Write mod READMEs for players: explain what the mod solves, controls, options, and gameplay limits. Skip build steps and code details.

## Threading & Pathfinder Safety
- **Main Thread Boundary:** Never call UnityEngine APIs (`GameObject`, `Transform`, `GetComponent`), `KPrefabID`, `GameScenePartitioner`, or pathfinding (`IsReachable`) from background threads.
- **Pathfinder Worker Safety:** ONI's `PathProber.Run` and `PathFinder` run on background threads. Never enumerate `ConcurrentDictionary` or rely on mutable `Grid.*` arrays resizing safely inside pathfinding hooks; publish pre-indexed immutable snapshots from the Main Thread instead.
- **Offload Heavy Solvers:** When matching, scoring, or sorting over many entities becomes expensive, consider copying pure value-type snapshots (`int` IDs, `Tag` hashes, cell indices, capacities) on the Main Thread and processing them on a worker thread. Apply results on the Main Thread and ensure they are still valid.
- **Cancel on Unload:** Always cancel or ignore in-flight background tasks if the world unloads or the save reloads before completion.
- **Time-Slice Main-Thread Work:** When large operations cannot safely run in the background, consider splitting them across simulation ticks to avoid frame spikes.

## Algorithmic Time Complexity
- **Consider Complexity:** Prefer efficient algorithms, but consider collection size and execution frequency. Avoid expensive nested scans over global collections in frequently executed code.
- **Pre-Index Lookups:** Use `Dictionary<K, V>`, `HashSet<T>`, or indexed arrays when repeated lookups justify their memory and maintenance cost.
- **Single-Pass Scans:** Combine scans over the same collection when it meaningfully reduces work without making the code harder to maintain.
- **Use Enums/Hashes Over Strings:** Prefer `byte`/`enum` values, `Tag` hashes, or cached references over repeated string comparisons in performance-sensitive code.
- **Filter Cheap-to-Expensive:** Perform inexpensive checks before expensive operations such as `IsReachable()` or room prober queries.

## Caching & Event-Driven Execution
- **Cache Repeated Lookups:** Avoid repeated `GetComponent`, `GetComponentInParent`, or `FindObjectOfType` calls in frequently executed code. Cache references when appropriate and invalidate them on `OnCleanUp` / `Unregister`.
- **Event-Driven Dirty Flags:** Prefer Klei events (`Subscribe` / `GameHashes`) or `GameScenePartitioner` cell events to mark state as dirty and skip unnecessary updates.
- **Gate Closed Overlays:** Keep UI and overlay rendering (`Overlay.cs`, `UI/`) gated behind active-view checks so inactive overlays do not perform unnecessary work.
- **Cache Harmony Reflection:** Store frequently used `AccessTools.FieldRefAccess` and `AccessTools.MethodDelegate` references instead of repeatedly using `Traverse` or `FieldInfo` reflection in hot paths.

## Memory & Garbage Collection
- **Avoid Unnecessary Allocations:** Minimize temporary collections, arrays, delegates and objects in frequently executed methods. Reuse collections where appropriate.
- **Avoid LINQ in Hot Paths:** Prefer explicit loops over allocation-heavy LINQ operations in simulation, pathfinding and other frequently executed code.
- **Prefer Value Types:** Consider `readonly struct` for small, transient records when it reduces allocations without making the code harder to maintain.

## Harmony & Cross-Mod Compatibility
- **Avoid Overwriting Game Methods:** Avoid destructive `[HarmonyPrefix]` patches that return `false` to skip original game logic unless necessary and documented.
- **Consolidate Target Patches:** Avoid unnecessary separate Harmony patches targeting the same hot method. Consolidate related logic when it improves maintainability or performance.
- **Prefer Additive Hooks:** Attach custom `KMonoBehaviour` components on `OnPrefabInit`/`OnSpawn` and use `[HarmonyPostfix]` or read-only (`void`) `[HarmonyPrefix]` patches where practical.
- **Use Public Game APIs:** Trigger game actions through Klei's standard methods (e.g., `MarkForCapture`, `Subscribe`, `Trigger`) rather than mutating private state directly, so other mods receive normal game events.
- **Mono Runtime Safety:** Stick to APIs supported by ONI's Mono/.NET runtime; avoid unsupported reflection emit patterns or OS-specific P/Invoke calls.

## Mod Packaging, Lifecycle & Save Safety
- **Keep Mods Independent:** Never add direct assembly references between individual mod folders. Share helpers only via source-included shared files/projects if configured in `Directory.Build.*`.
- **Clean Up Everything:** Clear static singletons, cached dictionaries/lists, fixed-size arrays (`Array.Clear`), event subscriptions, and worker states in `OnCleanUp` / world unload to prevent leaks across save/load cycles.
- **Protect Metadata & Saves:** Never rename `[Serialize]` fields or modify `mod.yaml`, `mod_info.yaml`, `metadata.json`, or mod IDs unless explicitly requested.
- **Save Compatibility:** When changing serialized data, preserve compatibility with existing saves or provide an appropriate migration. Consider new games, existing saves, and world transitions.

## Repository-Wide Refactor Workflow
When asked to audit or improve the repository as a whole:
1. Inspect actual implementations, including Harmony patches, simulation methods, pathfinding hooks, and lifecycle handling across all mod folders.
2. Identify potential bottlenecks by execution frequency, collection sizes, main-thread blocking, repeated lookups, Harmony patch risks, and GC allocations.
3. Check save compatibility, cleanup, thread safety, and interactions between mods.
4. Extract duplicated caching, pooling, or reflection helpers into a shared compile-included utility layer only if multiple mods genuinely benefit.
5. Distinguish confirmed bugs from potential improvements. Reference relevant files and methods, and present findings and a refactor plan before editing code.
