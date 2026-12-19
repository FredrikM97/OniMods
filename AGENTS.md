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
- **Offload Heavy Solvers:** When a system needs expensive matching, scoring, or sorting over many entities, copy pure value-type snapshots (`int` IDs, `Tag` hashes, cell indices, capacities) on the Main Thread, compute on a `Task.Run` worker thread, and apply results on the next simulation tick.
- **Cancel on Unload:** Always cancel or ignore in-flight background tasks if the world unloads or the save reloads before completion.
- **Time-Slice Main-Thread Work:** If work cannot leave the Main Thread, split large scans into fixed batches across `ISim200ms` ticks instead of spiking a single `ISim1000ms` frame.

## Algorithmic Time Complexity
- **Target $O(N)$ or $O(N \log N)$:** Ban nested loops ($O(N^2)$ or $O(N^3)$) over global collections (`Components.*`, `Grid.*`, drop-offs, critters, buildings, chores).
- **Pre-Index Lookups:** Build `Dictionary<K, V>`, `HashSet<T>`, or flat indexed arrays in a single $O(N)$ pass when state changes rather than scanning inside hot paths.
- **Single-Pass Scans:** Merge multiple loops over the same collection into one pass with state flags or buckets.
- **Use Enums/Hashes Over Strings:** Never compare strings (e.g., suit types, prefab names, method names) inside pathfinding, movement, or simulation loops; use `byte`/`enum` values, `Tag` hashes, or cached `ReferenceEquals` checks.
- **Filter Cheap-to-Expensive:** Always evaluate integer/tag/room checks before calling `IsReachable()` or room prober queries.

## Caching & Event-Driven Execution
- **Zero Hot-Path `GetComponent<T>()`:** Never call `GetComponent`, `GetComponentInParent`, or `FindObjectOfType` inside `Sim*ms`, `Update`, `Chore.Precondition` callbacks, movement hooks, or `FetchChore` patches. Cache component references by instance ID on `OnSpawn` / `Register` and remove them on `OnCleanUp` / `Unregister`.
- **Event-Driven Dirty Flags:** Subscribe to Klei events (`Subscribe` / `GameHashes`) or `GameScenePartitioner` cell events to set `isDirty = true`, skipping simulation scans when nothing changed.
- **Gate Closed Overlays:** Keep UI and overlay rendering (`Overlay.cs`, `UI/`) strictly gated behind active-view checks so closed overlays cost zero CPU.
- **Cache Harmony Reflection:** Store `AccessTools.FieldRefAccess` and `AccessTools.MethodDelegate` in `static readonly` fields; never use runtime `Traverse` or `FieldInfo` reflection in hot paths.

## Memory & Garbage Collection (Zero-Allocation Hot Paths)
- **Reuse Collections:** Never allocate `new List<>()`, `new HashSet<>()`, `new Dictionary<>()`, or arrays inside `Sim*ms`, `Update`, or pathfinding hooks. Keep `private readonly` fields and call `.Clear()` before reuse, or pre-compute immutable arrays only when underlying state changes.
- **Ban LINQ in Hot Paths:** Replace `.Where()`, `.Select()`, `.ToList()`, `.Exists()`, and capturing lambdas with explicit loops to eliminate hidden heap allocations.
- **Prefer Value Types:** Use `readonly struct` for transient per-tick records instead of heap-allocated classes.

## Harmony & Cross-Mod Compatibility
- **Never Overwrite Game Methods:** Never use destructive `[HarmonyPrefix]` patches that return `false` to skip original game logic unless strictly unavoidable and documented.
- **Consolidate Target Patches:** Never attach multiple separate Harmony patch classes to the same hot method (such as `MinionPathFinderAbilities.TraversePath`); combine them into one patch class to minimize wrapper dispatch overhead.
- **Prefer Additive Hooks:** Attach custom `KMonoBehaviour` components on `OnPrefabInit`/`OnSpawn` and use `[HarmonyPostfix]` or read-only (`void`) `[HarmonyPrefix]` patches so multiple mods can coexist on the same building or system.
- **Use Public Game APIs:** Trigger game actions through Klei's standard methods (e.g., `MarkForCapture`, `Subscribe`, `Trigger`) rather than mutating private state directly, so other mods receive normal game events.
- **Mono Runtime Safety:** Stick to APIs supported by ONI's Mono/.NET runtime; avoid unsupported reflection emit patterns or OS-specific P/Invoke calls.

## Mod Packaging, Lifecycle & Save Safety
- **Keep Mods Independent:** Never add direct assembly references between individual mod folders. Share helpers only via source-included shared files/projects if configured in `Directory.Build.*`.
- **Clean Up Everything:** Clear static singletons, cached dictionaries/lists, fixed-size arrays (`Array.Clear`), event subscriptions, and worker states in `OnCleanUp` / world unload to prevent leaks across save/load cycles.
- **Protect Metadata & Saves:** Never rename `[Serialize]` fields or modify `mod.yaml`, `mod_info.yaml`, `metadata.json`, or mod IDs unless explicitly requested.

## Repository-Wide Refactor Workflow
When asked to audit or improve the repository as a whole:
1. Inventory all `ISim*ms`, `Update`, pathfinding/movement/chore hooks, and Harmony patches across all mod folders.
2. Rank bottlenecks by worst-case time complexity, main-thread blocking, `GetComponent` frequency, Harmony patch risk, and GC allocations.
3. Extract duplicated caching, pooling, or reflection helpers into a shared compile-included utility layer only if multiple mods share identical patterns.
4. Present the audit findings and refactor plan before editing code.
