# UI previews

Render mod screens without starting the game:

```bash
python3 scripts/render_ui.py                          # every supported mod
python3 scripts/render_ui.py DuplicantPriorityGroups  # one mod
```

Images go to `dist/ui-previews/<Mod>/` as SVG, plus PNG when `rsvg-convert` is
installed. Hover over an element in the SVG to see its tooltip.
Each successful render replaces that mod's generated images and removes obsolete
SVGs and PNGs. Failed tests leave its previous previews intact. Unselected mods
and unrelated files are not changed.

Previews use the UI objects the real mod code builds in its tests. The preview
tests also run with the normal test suite. They fail when something sticks out
of its parent, gets cut off, overlaps a sibling, or has text that does not fit.
Long names shortened with an ellipsis are listed as notes instead. The footer
counts UI objects, texts and masks, so you can compare changes that add or
remove work for Unity.

## Game icons

Icons are drawn by hand unless real game sprites are available. To use the
real ones, export them from your own game copy as PNGs named after the game
sprite, such as `icon_priority_up.png` or `game_speed_play.png`, into
`dist/ui-sprites/`. The folder is ignored by git; never commit game art.

## Limits

- Game-owned widgets, such as priority buttons and portraits, use placeholder
  sizes from the test stubs.
- Fonts and Unity layout are approximated.
- All adapters share one font family and body/title/caption sizes through
  `UiTypography`. Explicit widget sizes, such as compact table headers, still apply.
- Check the final look, scaling and input in game.

## What is shared

| Path | Contents |
|------|----------|
| `UiPreview.cs`, `UiIcons.cs` | Layout, checks, SVG output and hand-drawn game icons |
| `PLibUi/` | Unity, Klei and PLib UI stubs, plus `PLibPreview`, which turns what PLib builds into a preview |

Nothing in this folder names a mod. Mod scenarios, mod icons and game objects
only one mod needs stay in that mod's test project.

## Add a preview to a mod

1. Link the shared code in the mod's test project. Add the `PLibUi` line only
   when the mod builds its UI with PLib:

   ```xml
   <Compile Include="../Shared/*.cs" Link="Shared/%(Filename)%(Extension)" />
   <Compile Include="../Shared/PLibUi/*.cs" Link="Shared/PLibUi/%(Filename)%(Extension)" />
   ```

2. Add tests marked `[Trait("Category", "UiPreview")]` that build the mod's UI,
   then call `PLibPreview.Dialog` or `PLibPreview.Panel` (or your own adapter),
   `UiPreview.Save`, and assert that `report.Problems` is empty. The render
   script finds the project by that trait.
3. Draw sprites only the mod uses with `UiIcons.Register` from the mod's test
   code, for example from the adapter's static constructor, as
   [PriorityIcons.cs](../DuplicantPriorityGroups.Tests/PriorityIcons.cs) does.
