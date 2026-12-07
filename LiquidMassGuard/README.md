# Liquid Mass Guard

Helps protect against extreme liquid buildup that can cause severe lag. When a
liquid tile contains at least 1,000,000 kg and its mass changes by at least
1,000 kg per simulated second, the mod requests removal of the liquid and
notifies you. Click the notification to visit the tile.

This is a heuristic: legitimate compressed liquid can also be removed. Stable
compressed tiles are left alone, and runaway liquid can cause lag before the
next check. Save a backup before using this mod.
