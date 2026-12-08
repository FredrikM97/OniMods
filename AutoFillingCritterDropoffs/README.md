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
wrangling skill. Only critters that can normally be wrangled are automatically
marked; flying and swimming critters still need their usual capture methods.
Drop-off automation signals are respected. Unneeded automatic wrangling orders
are cancelled; manual wrangling and move orders are left alone.
