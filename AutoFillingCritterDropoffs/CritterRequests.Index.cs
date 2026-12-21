using System.Collections.Generic;

namespace AutoFillingCritterDropoffs
{
    public sealed partial class CritterRequests
    {
        private sealed class CritterEntry
        {
            internal Capturable Capture;
            internal KPrefabID Prefab;
            internal Pickupable Pickup;
            internal Movable Movable;
            internal Prioritizable Prioritizable;
            internal SpeciesBucket Bucket;
            internal int Index;
            internal int HousedGeneration = -1;
        }

        private sealed class SpeciesBucket
        {
            internal readonly List<CritterEntry> Entries = new List<CritterEntry>();
            internal readonly List<Destination> Waiting = new List<Destination>();
            internal Tag Tag;
            internal int ExhaustedGeneration = -1;
        }

        private readonly Dictionary<Tag, SpeciesBucket> capturablesBySpecies =
            new Dictionary<Tag, SpeciesBucket>();
        private readonly Dictionary<Capturable, CritterEntry> entriesByCapture =
            new Dictionary<Capturable, CritterEntry>();
        private readonly HashSet<Tag> indexedSpecies = new HashSet<Tag>();
        private readonly HashSet<Tag> desiredSpecies = new HashSet<Tag>();
        private readonly List<Tag> removedSpecies = new List<Tag>();
        private bool speciesFiltersDirty = true;
        private bool capturablesIndexed;

        private void RefreshCritterIndex()
        {
            if (!speciesFiltersDirty)
                return;
            speciesFiltersDirty = false;
            desiredSpecies.Clear();
            foreach (Destination destination in dropOffs)
                desiredSpecies.UnionWith(destination.Filter.GetTags());

            if (indexedSpecies.SetEquals(desiredSpecies))
                return;

            bool addedSpecies = false;
            foreach (Tag tag in desiredSpecies)
            {
                if (!indexedSpecies.Contains(tag))
                {
                    addedSpecies = true;
                    break;
                }
            }

            requestedBuckets.Clear();
            removedSpecies.Clear();
            foreach (KeyValuePair<Tag, SpeciesBucket> pair in capturablesBySpecies)
            {
                if (desiredSpecies.Contains(pair.Key))
                    continue;
                foreach (CritterEntry entry in pair.Value.Entries)
                    entriesByCapture.Remove(entry.Capture);
                removedSpecies.Add(pair.Key);
            }
            foreach (Tag tag in removedSpecies)
                capturablesBySpecies.Remove(tag);
            removedSpecies.Clear();

            indexedSpecies.Clear();
            indexedSpecies.UnionWith(desiredSpecies);
            if (indexedSpecies.Count == 0)
            {
                StopTrackingCritters();
                speciesFiltersDirty = false;
                return;
            }

            if (!capturablesIndexed)
            {
                // Cmps.Register replays additions to every subscriber, including other mods.
                Components.Capturables.OnAdd += OnCapturableAdded;
                Components.Capturables.OnRemove += OnCapturableRemoved;
                capturablesIndexed = true;
                addedSpecies = true;
            }
            if (addedSpecies)
            {
                foreach (Capturable capturable in Components.Capturables.Items)
                    OnCapturableAdded(capturable);
            }
        }

        private void StopTrackingCritters()
        {
            if (capturablesIndexed)
            {
                capturablesIndexed = false;
                Components.Capturables.OnAdd -= OnCapturableAdded;
                Components.Capturables.OnRemove -= OnCapturableRemoved;
            }
            capturablesBySpecies.Clear();
            entriesByCapture.Clear();
            indexedSpecies.Clear();
            desiredSpecies.Clear();
            removedSpecies.Clear();
            requestedBuckets.Clear();
            speciesFiltersDirty = true;
        }

        private void OnCapturableAdded(Capturable capturable)
        {
            if (capturable == null || entriesByCapture.ContainsKey(capturable))
                return;
            KPrefabID prefab = capturable.GetComponent<KPrefabID>();
            if (prefab == null || !indexedSpecies.Contains(prefab.PrefabTag))
                return;
            if (!capturablesBySpecies.TryGetValue(prefab.PrefabTag, out SpeciesBucket bucket))
            {
                bucket = new SpeciesBucket { Tag = prefab.PrefabTag };
                capturablesBySpecies.Add(prefab.PrefabTag, bucket);
            }
            var entry = new CritterEntry
            {
                Capture = capturable,
                Prefab = prefab,
                Pickup = capturable.GetComponent<Pickupable>(),
                Movable = capturable.GetComponent<Movable>(),
                Prioritizable = capturable.GetComponent<Prioritizable>(),
                Bucket = bucket,
                Index = bucket.Entries.Count
            };
            entriesByCapture.Add(capturable, entry);
            bucket.Entries.Add(entry);
            bucket.ExhaustedGeneration = -1;
        }

        private void OnCapturableRemoved(Capturable capturable)
        {
            if (capturable == null || !entriesByCapture.TryGetValue(capturable, out CritterEntry entry))
                return;
            entriesByCapture.Remove(capturable);
            RemoveFromBucket(entry);
        }

        private static int CurrentCell(CritterEntry entry)
        {
            if (entry.Pickup == null)
                entry.Pickup = entry.Capture.GetComponent<Pickupable>();
            return entry.Pickup != null ? entry.Pickup.cachedCell : Grid.PosToCell(entry.Prefab);
        }

        private void RemoveFromBucket(CritterEntry entry)
        {
            SpeciesBucket bucket = entry.Bucket;
            if (bucket == null)
                return;
            int last = bucket.Entries.Count - 1;
            CritterEntry moved = bucket.Entries[last];
            bucket.Entries[entry.Index] = moved;
            moved.Index = entry.Index;
            bucket.Entries.RemoveAt(last);
            entry.Bucket = null;
            if (bucket.Entries.Count == 0)
                capturablesBySpecies.Remove(bucket.Tag);
        }
    }
}
