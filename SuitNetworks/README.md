# Suit Networks

Suit Networks adds persistent groups shared across Atmo, Jet, and Lead suit docks. A group can be assigned
to docks of different suit types, with the same access defaults and duplicant overrides everywhere.
Group names must be unique, ignoring case and surrounding whitespace. Duplicate renames are rejected;
new groups get unique numbered defaults, and duplicate names in existing saves are disambiguated on load.

Duplicants save their pickup dock's group while wearing a suit; suits carry no group state.
A pickup from group A can only be returned to group A, and an Unassigned pickup only to an Unassigned dock,
always of the matching suit type. Deleting a group makes its duplicants' pickup group Unassigned.
Returning with a grouped pickup requires a checkpoint with a dock of the matching group and suit type.
By default, **Allow dropping grouped suits** is enabled under **Mods > Suit Networks > Options**:
at **Always permitted** checkpoints, duplicants may drop the suit if their group's docks are full.
**Vacancy required** checkpoints still require a matching vacant dock, even if another group has a vacancy.
Disabling the option requires a matching vacancy at every checkpoint.
Ineligible returns are excluded from pathfinding. If conditions change during a return, the duplicant
keeps the suit and cancels that crossing rather than dropping it at an ineligible checkpoint.
Routing uses the currently carried suit's group, not a separately simulated group for each future pickup.
Worn-out suits can still be returned to a matching vacant dock and dropped there.
Unassigned pickups retain the checkpoint's normal crossing rules and may be dropped if no matching
Unassigned dock is available. The game's vacancy reservations are shared across groups, not per group.
Strict returns can strand duplicants without a reachable matching vacancy. Already-worn suits from
older saves have no recorded pickup and retain vanilla return behavior until the next tracked pickup.
Dock refill, supply, repair, and maintenance chores remain unrestricted.

Select a group on any suit dock to share it with other docks. Use the suit icon beside the main tools to open
the manager; it always shows every group and dock, regardless of the selected building. The manager lets you
create, rename, and delete groups, edit Allow/Disallow defaults and per-duplicant permissions, filter
duplicants as you type, and use the Duplicants and Docks tabs to switch between access settings and the
group's assigned docks. Deleting a group unassigns all docks in it. Click a dock row to center the camera
on it, switching planetoids if needed while preserving your zoom. Duplicant permissions can inherit the
group default. A duplicant without access to an available suit cannot path through its marker; the path
remains blocked until an allowed suit becomes available. Existing saved groups are migrated into the shared list; duplicate names from different
suit types are given a suit-type suffix so their settings remain distinct.
