# UI previews

Render mod screens without starting the game:

```bash
python3 scripts/render_ui.py                          # every supported mod
python3 scripts/render_ui.py DuplicantPriorityGroups  # one mod
```

Images go to `dist/ui-previews/<Mod>/` as SVG, plus PNG when `rsvg-convert` is
installed. Hover over an element in the SVG to see its tooltip.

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
- Check the final look, scaling and input in game.

## Add another mod

1. Link `../Shared/UiPreview.cs` in the mod's test project.
2. Write an adapter that turns its stub `GameObject`s into `UiNode`s. See
   [PriorityPreview.cs](../DuplicantPriorityGroups.Tests/PriorityPreview.cs)
   or [SuitNetworksPreview.cs](../SuitNetworks.Tests/SuitNetworksPreview.cs).
3. Add tests marked `[Trait("Category", "UiPreview")]` that build a screen,
   then call `UiPreview.Layout`, `UiPreview.Save`, and assert that
   `report.Problems` is empty.
