# Liquid Mass Guard

Helps protect against extreme liquid buildup that can cause severe lag. When a
liquid tile contains at least 1,000,000 kg and its mass changes by at least
1,000 kg per simulated second on average between checks, the mod requests
removal of all liquid measured in that tile and its four adjacent tiles, and
shows a red warning. Click the warning to visit the tile.

Enable **Dry run** in the mod options to show the warning without removing any
liquid. Dry run is disabled by default.

This is a heuristic: legitimate liquid in and around a detected tile can also be
removed. Other stable compressed tiles are left alone. Each tile is checked
about every five simulated seconds, so brief changes can be missed and runaway
liquid can cause lag before the next check. Removal while paused depends on
the game processing the request; if needed, resume the game. Save a backup
before using this mod.
