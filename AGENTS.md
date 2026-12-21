# Agent instructions

## Git, Build & Testing
- Never create a git commit.
- Run tests or formatting checks (`python3 .github/scripts/check.py`) only when the user asks you to.
- When fixing a bug, add focused regression tests under `tests/` so the issue cannot return.
- Register every new test project in `ONIMods.sln`. Make sure the test project source-links the production files you changed; otherwise the tests do not cover the change.
- Test projects target a modern .NET runtime with game stubs. Passing tests do not prove the code works on ONI's Mono runtime or against real game APIs.
- UI previews: use the shared `UiTypography` sizes instead of hard-coded font sizes. `python3 scripts/render_ui.py` replaces each mod's images and removes stale ones.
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
- **One Snapshot per Operation:** On worker threads, read each published snapshot once per operation. Never evaluate a predicate twice (for example, a count pass then a fill pass) when the main thread can publish a new snapshot in between.
- **Offload Heavy Solvers:** When matching, scoring, or sorting over many entities becomes expensive, consider copying pure value-type snapshots (`int` IDs, `Tag` hashes, cell indices, capacities) on the Main Thread and processing them on a worker thread. Apply results on the Main Thread and ensure they are still valid.
- **Cancel on Unload:** Always cancel or ignore in-flight background tasks if the world unloads or the save reloads before completion.
- **Time-Slice Main-Thread Work:** When large operations cannot safely run in the background, consider splitting them across simulation ticks to avoid frame spikes.

## Algorithmic Time Complexity
- **Consider Complexity:** Prefer efficient algorithms, but consider collection size and execution frequency. Avoid expensive nested scans over global collections in frequently executed code.
- **Pre-Index Lookups:** Use `Dictionary<K, V>`, `HashSet<T>`, or indexed arrays when repeated lookups justify their memory and maintenance cost.
- **Single-Pass Scans:** Combine scans over the same collection when it meaningfully reduces work without making the code harder to maintain.
- **Use Enums/Hashes Over Strings:** Prefer `byte`/`enum` values, `Tag` hashes, or cached references over repeated string comparisons in performance-sensitive code.
- **Filter Cheap-to-Expensive:** Perform inexpensive checks before expensive operations such as `IsReachable()` or room prober queries.
- **Gate by Demand First:** Before per-entity checks, build the set of what is actually wanted (for example requested `(world, species)` pairs) and skip everything outside it. Return early when there is no demand at all.
- **Stop Once Enough Is Found:** When only N results are needed, stop scanning once a proven-sufficient number of candidates exists instead of evaluating every entity. Keep already-committed work (existing orders, player choices) in a cheap first pass so the early stop never replaces it.
- **Read Cached Game State:** Prefer values the game already keeps current (for example `Pickupable.cachedCell`) over recomputing them (for example `Grid.PosToCell`, which reads the transform).

## Tick Rate & Polling
- **Pick the Slowest Safe Tick:** Match the `ISim*` interface to how fast the state really changes and how fast players need a reaction. The scheduler spreads separate components across frames, but one manager callback that loops over many buildings still does all that work in a single frame. Time-slice it yourself if that frame is too heavy.

| Interface | Use for |
|-----------|---------|
| `ISim33ms` / `ISim200ms` | Safety checks or visible feedback that must react almost immediately |
| `ISim1000ms` | Per-second sampling or cheap single-building state |
| `ISim4000ms` | Planning that rescans buildings, rooms, or many entities (for example drop-off demand) |

- **Events Over Polling:** If a change has a game event, react to it and keep only a slow tick as a fallback. Do not poll every second for something that changes every few cycles.
- **Guard Cycle-Based Work:** Work that depends on the cycle (pruning, daily totals) should return early when the cycle has not changed.
- **Back Off Failed Searches:** When a full search finds nothing usable, do not repeat it every tick. Wait for the next cycle, or for an event that could change the result (new entity, building or settings change). Keep cheap checks of already-committed work on the normal tick. Remember per-entity rejections that rarely change (for example a critter already in its own stable) for the same window with a generation stamp instead of a separate set.

## Caching & Event-Driven Execution
- **Cache Repeated Lookups:** Avoid repeated `GetComponent`, `GetComponentInParent`, or `FindObjectOfType` calls in frequently executed code. Cache references when appropriate and invalidate them on `OnCleanUp` / `Unregister`.
- **Invalidate on Content Changes:** A cache keyed by collection identity goes stale when the collection changes in place. Invalidate it when items are added, removed, or replaced, or when a lookup key changes. Prefer hooking the game method that signals the change over rescanning on every read.
- **Event-Driven Dirty Flags:** Prefer Klei events (`Subscribe` / `GameHashes`) or `GameScenePartitioner` cell events to mark state as dirty and skip unnecessary updates.
- **Index Instead of Scanning Registries:** Rather than looping over a whole `Components.*` registry each tick, keep your own index (for example by prefab tag) via `Cmps<T>.Register(onAdd, onRemove)`, which also replays existing items. Unregister in `OnCleanUp` and on unload. Only index by keys that stay fixed for the entity's lifetime: a prefab tag works, but position, world, or room do not.
- **Gate Closed Overlays:** Keep UI and overlay rendering (`Overlay.cs`, `UI/`) gated behind active-view checks so inactive overlays do not perform unnecessary work.
- **Cache Harmony Reflection:** Store frequently used `AccessTools.FieldRefAccess` and `AccessTools.MethodDelegate` references instead of repeatedly using `Traverse` or `FieldInfo` reflection in hot paths.

## Memory & Garbage Collection
- **Avoid Unnecessary Allocations:** Minimize temporary collections, arrays, delegates and objects in frequently executed methods. Reuse collections where appropriate.
- **Avoid LINQ in Hot Paths:** Prefer explicit loops over allocation-heavy LINQ operations in simulation, pathfinding and other frequently executed code.
- **Prefer Value Types:** Consider `readonly struct` for small, transient records when it reduces allocations without making the code harder to maintain.
- **Measure Before Claiming:** Back performance claims with allocation counts or profiling of representative cases. Do not state speed-ups you have not measured.

## Harmony & Cross-Mod Compatibility
- **Avoid Overwriting Game Methods:** Avoid destructive `[HarmonyPrefix]` patches that return `false` to skip original game logic unless necessary and documented.
- **Consolidate Target Patches:** Avoid unnecessary separate Harmony patches targeting the same hot method. Consolidate related logic when it improves maintainability or performance.
- **Prefer Additive Hooks:** Attach custom `KMonoBehaviour` components on `OnPrefabInit`/`OnSpawn` and use `[HarmonyPostfix]` or read-only (`void`) `[HarmonyPrefix]` patches where practical.
- **Use Public Game APIs:** Trigger game actions through Klei's standard methods (e.g., `MarkForCapture`, `Subscribe`, `Trigger`) rather than mutating private state directly, so other mods receive normal game events.
- **Mono Runtime Safety:** Stick to APIs supported by ONI's Mono/.NET runtime; avoid unsupported reflection emit patterns or OS-specific P/Invoke calls.

## Verifying Game Behavior
- **Read the Real Assemblies:** `lib/*.dll` are reference assemblies without method bodies. Decompile the full game DLLs under `/opt/oni-data/game/OxygenNotIncluded_Data/Managed` (for example `DOTNET_ROLL_FORWARD=Major ilspycmd --disable-updatecheck -t TypeName <dll>`). Many core types, such as `KPrefabID` and `SimAndRenderScheduler`, live in `Assembly-CSharp-firstpass.dll`.
- **Check Equality Semantics:** `KPrefabID.Equals`/`GetHashCode` compare the prefab tag, so different critters of the same species are "equal". Use a reference-identity comparer for per-entity sets and dictionaries.
- **Skip No-Op Game Calls:** Some game methods do real work even when nothing changes (for example `Capturable.MarkForCapture` always refreshes status and chores). Compare current state first.
- **Know Hidden Costs:** Small game helpers can hide `GetComponent` calls (for example `gameObject.HasTag`, used three times by `Capturable.IsCapturable`). Decompile before putting them early in a filter chain.
- **Stubs Must Match the Game:** When test stubs model a game API, copy its real semantics (equality, events, in-place mutation). A stub that behaves "nicer" than the game hides bugs.

## Mod Packaging, Lifecycle & Save Safety
- **Keep Mods Independent:** Never add direct assembly references between individual mod folders. Share helpers only via source-included shared files/projects if configured in `Directory.Build.*`.
- **Clean Up Save State:** Clear save- or session-owned state (static singletons, cached dictionaries/lists, fixed-size arrays via `Array.Clear`, event subscriptions, worker states) in `OnCleanUp` / world unload to prevent leaks across save/load cycles. Scene loads can skip `OnCleanUp`; consider also resetting statics from a `Game.OnDestroy` patch, but only when the next save cannot register a new instance first. Immutable caches that live for the whole application (for example reflection handles) may stay.
- **Protect Metadata & Saves:** Never rename `[Serialize]` fields or modify `mod.yaml`, `mod_info.yaml`, `metadata.json`, or mod IDs unless explicitly requested.
- **Save Compatibility:** When changing serialized data, preserve compatibility with existing saves or provide an appropriate migration. Consider new games, existing saves, and world transitions.

## Repository-Wide Refactor Workflow
When asked to audit or improve the repository as a whole:
1. Inspect actual implementations, including Harmony patches, simulation methods, pathfinding hooks, and lifecycle handling across all mod folders.
2. Identify potential bottlenecks by execution frequency, collection sizes, main-thread blocking, repeated lookups, Harmony patch risks, and GC allocations.
3. Check save compatibility, cleanup, thread safety, and interactions between mods.
4. Extract duplicated caching, pooling, or reflection helpers into a shared compile-included utility layer only if multiple mods genuinely benefit.
5. Distinguish confirmed bugs from potential improvements. Reference relevant files and methods, and present findings and a refactor plan before editing code.
