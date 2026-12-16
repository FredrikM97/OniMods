# Suit Dock Resupply

When a duplicant drops a suit on the ground, its original dock automatically
requests a replacement if it is still empty. This keeps checkpoints set to
**Always Access** from leaving docks empty after dropped suits.

- Works with Atmo Suit, Jet Suit, Lead Suit, and Oxygen Mask docks.
- Normal returns do not request extra suits.
- Emptying a dock or cancelling its delivery stops tracking that pickup.
- Tracking survives saving and loading. Suits already being worn when you first
  enable the mod are tracked after their next pickup from a dock.
- Uses the normal delivery errand. A reachable, suitable suit and an available
  duplicant are still needed; suits are not teleported.

No controls or options are needed.
