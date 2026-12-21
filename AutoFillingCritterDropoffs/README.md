# Auto Filling Critter Dropoffs

Fill your stables without building pickup points or manually marking loose
critters for wrangling.

Set a Critter Drop-Off's accepted critters and desired count as usual. When it
needs more, duplicants automatically wrangle matching critters elsewhere on the
same asteroid and deliver them using normal errands. Higher-priority drop-offs
request critters first; queued wrangling and incoming deliveries count toward
requests.

A critter is left alone if its room already contains a drop-off accepting its
type, even if that drop-off is full or disabled. Critters in rooms configured
for other types can be collected.

Requires reachable critters and drop-offs, and duplicants with the normal
wrangling skill. If no usable critter of a type is found, the search for that
type on that asteroid waits until the next cycle, a new critter of that type
appears, or a drop-off is built, removed, changes rooms, or changes its accepted
critters.
Critters transported from another asteroid or that become reachable later, for
example after a door opens, can take until the next cycle to be requested. The
same applies to a critter that walks out of a stable for its own type. Only
critters that can normally be wrangled are automatically marked; flying and
swimming critters still need their usual capture methods. Drop-off automation
signals are respected.
Unneeded automatic wrangling orders are cancelled; manual wrangling and move
orders are left alone.
