# No More Dispenser Loops

Stop duplicants from repeatedly picking up items dropped by an Automatic
Dispenser and putting them back into a dispenser.

Select a dispenser and choose **Prevent Pickup** to protect its drop tile.
Choose **Allow Higher** to let higher-priority dispensers collect those items.
Other storage can still collect them.

Dispensers only collect stored items from lower-priority storage.

**Dispensing** has its own duplicant priority, separate from **Storing** by
default. Disable **Separate dispenser priority** in mod settings to use Storing
instead; changing this setting requires a restart.

The optional **Prevent conveyor chute loops** mod setting also blocks conveyor
loaders from collecting debris on protected tiles when their rails can reach a
chute that drops onto the same tile. If the rails branch, the loader is blocked
even when another destination is available.
