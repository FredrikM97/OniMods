# Duplicant Footprints

A standalone overlay inspired by
[Traffic Visualizer](https://steamcommunity.com/sharedfiles/filedetails/?id=2208398090),
with individual inspection and history saved with the colony. Does not change
errands or pathfinding, or require Traffic Visualizer.

## Use

1. Extract the DuplicantFootprints ZIP from `dist/` under Klei's `mods/Local/`, enable the mod,
   and restart. Remove any earlier development version before installing.
2. Select a Duplicant and click **View footprints** in their lower-right
   **Errands** details panel, or open **Duplicant Footprints** in the overlay menu
   (suit icon).
3. Choose **Scope: Colony / Individual** and **Heatmap: Traffic / Time spent**.
   Individual inspection stays pinned when you click elsewhere.
4. Search the roster by name or world; sort by name, moving-time percentage,
   or crossings. The dropdown contains at most 25 matches per page.
   **Previous / Next** step through all filtered matches without moving the
   camera. **Locate** explicitly moves to the pinned Duplicant, across worlds
   if necessary, without changing your zoom. Search, filters, and paging never
   unpin them.
5. **Refresh rankings** updates names, locations, and statistics. Rankings use
   history in the viewed world and stay stable while browsing. The roster
   defaults to the viewed world; choose **All worlds** to broaden it.

Colors run green-yellow-red; black means no activity for the chosen metric.
**Scale: This view** rescales each view independently. **Shared colony peak**
uses the combined colony maximum in the viewed world, giving individuals a
common scale. Hover tiles for counts and seconds. **Moving time %** includes
all navigation, not just work commutes. Changing the picker does not change
the viewed world; use Locate or the game's world selector to view another.

In the mod's **Options**, choose a **History length** of **1**, **5** (default),
or **10** cycles, including the current cycle. Reducing it permanently discards
older records; increasing it does not restore them.

## Tracking and performance

Tracking starts when installed. Crossings count reached path cells; time is
sampled every 200 ms of simulation time. Teleports are not interpolated.
History stores sparse per-Duplicant, per-cycle tile totals, not replayable
trails. Departed Duplicants' data contributes to colony totals until expiry.
The legend shows retained tile-record count, not a byte-size estimate.
Longer histories and larger colonies increase memory use and save sizes.

Views update at most once per second while recording, or immediately after a
view change. Unchanged paused views reuse snapshots; changing metrics reuses
aggregated history. This clean rename starts fresh history and settings; no
development-version migration is provided. Large-save profiling and actual
in-game UI/save-load verification are still required; back up saves before enabling.

## Build

With game assemblies in `lib/` or `ONI_MANAGED_DIR`:

```sh
bash scripts/package.sh DuplicantFootprints
```

Built against game build 764025.
