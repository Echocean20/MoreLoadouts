using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace MoreLoadouts
{
    /// <summary>The weapons added to one hardpoint set.</summary>
    internal class Entry
    {
        internal string craftKey, slotName;
        internal int index;
        /// <summary>The aircraft prefab's own list. Other mods may hold on to it, so it is changed and never replaced.</summary>
        internal List<WeaponMount> list;
        internal List<WeaponMount> original;
        internal List<WeaponMount> added;
        internal HashSet<WeaponMount> addedSet;
    }

    /// <summary>Works out what fits where, and adds it to the aircraft.</summary>
    internal static class Library
    {
        internal static readonly List<Entry> Entries = new List<Entry>();
        internal static bool Ready { get; private set; }
        internal static bool Offered { get; private set; }
        /// <summary>Every decision with its reason, for testing.</summary>
        internal static Action<Slot, Store, string> OnDecision;
        internal static List<Slot> Slots;
        internal static List<Store> Stores;

        /// <summary>Runs a little every frame, with the heavy part on other threads.</summary>
        internal static IEnumerator Work()
        {
            Stopwatch total = Stopwatch.StartNew(), frame = Stopwatch.StartNew();
            bool Late() => frame.ElapsedMilliseconds > 6;

            Stores = Fitting.Stores(Encyclopedia.i.weaponMounts);
            yield return null;
            Slots = Fitting.Slots(Encyclopedia.i.aircraft, Stores);
            yield return null;
            Saved.Load();

            Dictionary<Slot, List<Store>> fitting = new Dictionary<Slot, List<Store>>();
            Dictionary<Slot, List<Store>> toCheck = new Dictionary<Slot, List<Store>>();
            frame.Restart();
            foreach (IGrouping<string, Slot> craft in Slots.GroupBy(s => s.craftKey))
            {
                List<Slot> own = craft.ToList();
                foreach (Slot slot in own.Where(Fitting.CanJudge))
                {
                    fitting[slot] = new List<Store>();
                    List<Store> guide = slot.usual;
                    HashSet<Store> approved = new HashSet<Store>(slot.approved);
                    HashSet<string> have = new HashSet<string>(slot.approved.Select(s => s.Group));
                    foreach (Store store in Stores)
                    {
                        if (approved.Contains(store))
                            continue;
                        string why = Fitting.Reject(store, slot, guide, own) ?? (have.Contains(store.Group) ? "already has it" : null);
                        if (why != null)
                        {
                            OnDecision?.Invoke(slot, store, why);
                            continue;
                        }
                        bool? known = Saved.Get(slot, store);
                        if (known == true)
                            fitting[slot].Add(store);
                        else if (known == null)
                        {
                            if (!toCheck.TryGetValue(slot, out List<Store> list))
                                toCheck[slot] = list = new List<Store>();
                            list.Add(store);
                        }
                    }
                    if (Late())
                    {
                        yield return null;
                        frame.Restart();
                    }
                }
            }

            int pairs = toCheck.Values.Sum(l => l.Count);
            if (pairs > 0 && !MeshReader.Possible)
                Plugin.Log.LogWarning($"{pairs} combinations haven't been checked, and that needs a graphics card. They are left out. "
                    + "On a dedicated server, copy BepInEx/cache/MoreLoadouts.txt from a computer that has the same mods.");
            else if (pairs > 0)
            {
                Plugin.Log.LogInfo($"Checking {pairs} new combinations in the background");
                Dictionary<Store, Shape> shapes = new Dictionary<Store, Shape>();
                foreach (Store store in toCheck.SelectMany(p => p.Value.Concat(p.Key.usual)).Distinct().ToList())
                {
                    shapes[store] = ClipCheck.ReadShape(store);
                    if (Late())
                    {
                        yield return null;
                        frame.Restart();
                    }
                }

                foreach (IGrouping<string, Slot> craft in toCheck.Keys.GroupBy(s => s.craftKey).ToList())
                {
                    ClipCheck.Craft shape = ClipCheck.ReadCraft(craft.First().craft);
                    yield return null;
                    List<(Slot slot, ClipCheck check)> jobs = craft.Select(s => (s, new ClipCheck(s, shape, shapes))).ToList();
                    yield return null;
                    (Store store, string why)[][] results = new (Store, string)[jobs.Count][];
                    // Half the processor at most: the player may already be doing something else.
                    ParallelOptions options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
                    Task task = Task.Run(() => Parallel.For(0, jobs.Count, options, i =>
                    {
                        (Slot slot, ClipCheck check) = jobs[i];
                        List<Store> guide = slot.usual;
                        check.Prepare(toCheck[slot].Concat(guide));
                        results[i] = toCheck[slot].Select(s => (s, check.Reject(s, guide))).ToArray();
                    }));
                    while (!task.IsCompleted)
                        yield return null;
                    if (task.IsFaulted)
                    {
                        Plugin.Log.LogError($"Checking {craft.First().craft.unitName} failed, so it gets no extra weapons: {task.Exception.InnerException}");
                        continue;
                    }
                    for (int i = 0; i < jobs.Count; i++)
                        foreach ((Store store, string why) in results[i])
                        {
                            Slot slot = jobs[i].slot;
                            Saved.Set(slot, store, why == null);
                            if (why == null)
                                fitting[slot].Add(store);
                            else
                                OnDecision?.Invoke(slot, store, why);
                        }
                    frame.Restart();
                }
                MeshReader.Forget();
                Saved.Save();
            }

            KeepPairsEqual(fitting);
            ILookup<string, Slot> crafts = Slots.ToLookup(s => s.craftKey);
            IEnumerable<Store> Takes(Slot slot) => fitting.TryGetValue(slot, out List<Store> more) ? slot.approved.Concat(more) : slot.approved;
            foreach (KeyValuePair<Slot, List<Store>> pair in fitting)
            {
                List<Store> chosen = Fitting.Tidy(pair.Key, pair.Value, !pair.Key.inside ? null : Fitting.Reaching(pair.Key, crafts[pair.Key.craftKey], Takes));
                if (OnDecision != null)
                    foreach (Store store in pair.Value)
                        OnDecision(pair.Key, store, chosen.Contains(store) ? null : "near duplicate");
                if (chosen.Count == 0)
                    continue;
                List<WeaponMount> added = chosen.Select(s => s.mount).ToList();
                Entries.Add(new Entry
                {
                    craftKey = pair.Key.craftKey, slotName = pair.Key.set.name, index = pair.Key.index, list = pair.Key.set.weaponOptions,
                    original = pair.Key.set.weaponOptions.ToList(), added = added, addedSet = new HashSet<WeaponMount>(added)
                });
            }
            Ready = true;
            Offer(Multiplayer.Allowed);
            Plugin.Log.LogInfo($"{Entries.Sum(e => e.added.Count)} weapons added to {Entries.Count} of {Slots.Count} hardpoint sets ({total.Elapsed.TotalSeconds:F0} s)");
        }

        private static void KeepPairsEqual(Dictionary<Slot, List<Store>> fitting)
        {
            List<Slot> slots = fitting.Keys.ToList();
            for (int i = 0; i < slots.Count; i++)
                for (int j = i + 1; j < slots.Count; j++)
                {
                    if (!Fitting.ArePair(slots[i], slots[j]))
                        continue;
                    List<Store> a = fitting[slots[i]], b = fitting[slots[j]];
                    HashSet<string> both = new HashSet<string>(a.Select(s => s.Group));
                    both.IntersectWith(b.Select(s => s.Group));
                    a.RemoveAll(s => !both.Contains(s.Group));
                    b.RemoveAll(s => !both.Contains(s.Group));
                }
        }

        /// <summary>Puts the added weapons in the aircraft's lists, or takes them out: a server without this mod doesn't accept them.</summary>
        internal static void Offer(bool offer)
        {
            if (!Ready || offer == Offered)
                return;
            Offered = offer;
            foreach (Entry entry in Entries)
                if (offer)
                    entry.list.AddRange(entry.added.Where(m => !entry.list.Contains(m)));
                else
                    entry.list.RemoveAll(entry.addedSet.Contains);
        }

        /// <summary>
        /// What was added to a hardpoint set, or null. Aircraft in the world have copies of their prefab's list, and other mods may
        /// have joined two together, so this goes by which aircraft it is and what the list starts with.
        /// </summary>
        internal static Entry Find(HardpointSet set)
        {
            List<WeaponMount> list = set?.weaponOptions;
            if (!Offered || list == null)
                return null;
            foreach (Entry entry in Entries)
                if (ReferenceEquals(entry.list, list))
                    return entry;
            // Another aircraft can have the same list from the start that this mod made for one.
            Transform place = set.hardpoints.Select(h => h.transform).FirstOrDefault(t => t != null);
            Aircraft aircraft = place == null ? null : place.GetComponentInParent<Aircraft>(true);
            string craft = aircraft == null || aircraft.definition == null ? null : aircraft.definition.jsonKey;
            Entry best = null;
            int length = 0;
            foreach (Entry entry in Entries.Where(e => craft == null || e.craftKey == craft))
                // Left and right, or front and rear, often have the same.
                if ((entry.list.Count > length || entry.list.Count == length && entry.slotName == set.name) && StartsWith(list, entry.list))
                {
                    best = entry;
                    length = entry.list.Count;
                }
            // It may also be one of this aircraft's that nothing was added to.
            return Slots.Any(s => s.craftKey == craft && s.set.weaponOptions.Count >= length && StartsWith(list, s.set.weaponOptions)
                && !Entries.Any(e => ReferenceEquals(e.list, s.set.weaponOptions))) ? null : best;
        }

        private static bool StartsWith(List<WeaponMount> list, List<WeaponMount> start)
        {
            if (list.Count < start.Count)
                return false;
            for (int i = 0; i < start.Count; i++)
                if (!ReferenceEquals(list[i], start[i]))
                    return false;
            return true;
        }
    }
}
