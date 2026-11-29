# Suit Networks

Suit Networks adds persistent groups shared across Atmo, Jet, and Lead suit docks. A group can be assigned
to docks of different suit types, with the same access defaults and duplicant overrides everywhere.

Suits keep an in-memory network identity while worn and are rejected at mismatched lockers. Unassigned lockers
keep vanilla behavior. Dock refill, supply, repair, and maintenance chores remain unrestricted.

Select a group on any suit dock to share it with other docks. Use the suit icon beside the main tools to open
the manager; it always shows every group and dock, regardless of the selected building. The manager lets you
create, rename, and delete groups, edit Allow/Disallow defaults and per-duplicant permissions, filter
duplicants as you type, and use the Duplicants and Docks tabs to switch between access settings and the
group's assigned docks. Deleting a group unassigns all docks in it. Click a dock row to center the camera
on it. Duplicant permissions can inherit the
group default. A duplicant without access to an available suit cannot path through its marker; the path
remains blocked until an allowed suit becomes available. Existing saved groups are migrated into the shared list; duplicate names from different
suit types are given a suit-type suffix so their settings remain distinct.
