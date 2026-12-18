# Suit Networks

Organize Atmo, Jet, Lead, and oxygen mask docks into groups and choose which
duplicants can use them. Duplicants return suits and masks to a dock in the same
group, helping keep them where they belong.

Assign a group on a suit dock, then use the suit icon beside the main tools to
manage groups and duplicant access.
New groups disallow access by default. Allow individual duplicants or change the
group default. Existing groups keep their saved permissions.
Access overrides are discarded when a duplicant dies.

## Checkpoint routes

Each row shows a separate trip. All docks use the same suit type, and the
duplicant has pickup permission unless stated otherwise.

| Suits ready to take | Return docks | Return checkpoint setting | What happens |
| --- | --- | --- | --- |
| 🔴 Red + ⚪ Unassigned | Red empty, unassigned empty | Vacancy | ✅ Take Red |
| 🔴 Red + ⚪ Unassigned | Red full, unassigned empty | Vacancy | ✅ Take Unassigned |
| 🔴 Red + ⚪ Unassigned | Both full | Vacancy | ⛔ Stay put |
| 🔴 Red + ⚪ Unassigned | Unassigned only, empty | Vacancy | ✅ Take Unassigned |
| 🔴 Red only | Unassigned only, empty | Either setting | ⛔ No matching dock |
| 🔵 Blue only | Red empty | Either setting | ⛔ No matching group |
| 🔴 Red only | Red full | Always | ✅ Take Red and drop on arrival* |
| ⚪ Unassigned only | Unassigned full | Always | ✅ Take Unassigned and drop on arrival |

\* Requires **Allow dropping grouped suits**. This option does not affect
unassigned suits.

### Permissions and options

| Suits ready to take | Return docks | Special rule | What happens |
| --- | --- | --- | --- |
| 🔴 Red + ⚪ Unassigned | Red empty, unassigned empty | Red pickup denied | ✅ Take Unassigned |
| 🔴 Red + ⚪ Unassigned | Red full, unassigned empty | Always with grouped suit dropping off | ✅ Take Unassigned |
| 🔴 Red only | Red full | Always with grouped suit dropping off | ⛔ Stay put |

Grouped suits cannot return to unassigned docks, even if those docks are empty.
A duplicant already wearing a suit only passes a checkpoint if that suit could
be returned there. Checkpoints with no docks block suited duplicants.
Grouped suits are not carried into a rocket unless the rocket has a checkpoint
dock for that suit and group. Pilots only board if they can reach the rocket's
control station.
Permission is needed to take a grouped suit, not to return it.
Dock space is checked, not reserved. Another duplicant may fill it during the trip.


