using System;
using System.Collections.Generic;
using Il2CppScheduleOne.Core.Items.Framework;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.NPCs.Behaviour;
using Il2CppScheduleOne.ObjectScripts;

namespace SmartBotanist
{
    /// <summary>
    /// The whole feature: when a botanist has nothing to do and one of its spawn stations is
    /// short of grain bags or spore syringes, send it to its own supply rack to fetch some.
    ///
    /// The delivery itself is the game's own MoveItemBehaviour, handed over the way Smart
    /// Chemists does it: check the route first, hand it over once, never interrupt work.
    /// </summary>
    internal static class Supply
    {
        private sealed class Job
        {
            public ITransitEntity From = null!;
            public ITransitEntity To = null!;

            public ItemInstance Item = null!;
            public int Capacity;
            public bool SlotEmpty;

            /// <summary>Filled in by the reachability check, which is the only place that
            /// builds a route -- so a job that passed already carries the one to use.</summary>
            public TransitRoute? Route;
        }

        private static readonly Dictionary<IntPtr, float> _nextCheck = new();
        private static readonly Dictionary<IntPtr, float> _handedOver = new();
        private static readonly Dictionary<IntPtr, TransitRoute> _assigned = new();
        private static readonly Dictionary<string, Reach> _reachable = new();

        private struct Reach { public bool Ok; public float Until; }

        /// <summary>Called from a postfix on Botanist.UpdateBehaviour, once per frame per botanist.</summary>
        public static void Consider(Botanist botanist)
        {
            if (!Settings.Enabled || botanist == null) return;

            var now = UnityEngine.Time.realtimeSinceStartup;
            var key = botanist.Pointer;

            if (_nextCheck.TryGetValue(key, out var next) && now < next) return;
            _nextCheck[key] = now + Settings.Interval;

            if (!CanWorkNow(botanist)) return;

            MoveItemBehaviour behaviour;
            try
            {
                behaviour = botanist.MoveItemBehaviour;
                if (behaviour == null) return;

                // Only Active means a delivery is actually running. Enabled is not the
                // same thing: an aborted job leaves the behaviour on enabled=True with
                // active=False and state=Idle, and treating that as "busy" makes the mod
                // skip that botanist for the rest of the session.
                if (behaviour.Active)
                {
                    Why(botanist, $"carrying ({behaviour.grabbedAmount}/{behaviour.maxMoveAmount})");
                    return;
                }

                // A job assigned a moment ago has not become active yet, so a short hold
                // takes the place of the Enabled check. This covers the game's own jobs too:
                // it can hand one out in the very call this runs behind, and without the hold
                // the supply run would replace it (seen 2026-12-29, spawn left in the station).
                if (_handedOver.TryGetValue(behaviour.Pointer, out var when) && now - when < 5f)
                {
                    Why(botanist, "just got a job");
                    return;
                }

                if (botanist.IsAnyWorkInProgress()) { Why(botanist, "working"); return; }
            }
            catch { return; }

            var job = FindJob(botanist, behaviour);
            if (job == null) return;

            Assign(botanist, behaviour, job);
        }

        /// <summary>
        /// The same gate the game puts in front of every other kind of employee work:
        /// wages paid, shift not over, still employed, on the property at all.
        /// </summary>
        private static bool CanWorkNow(Botanist botanist)
        {
            try
            {
                if (botanist.Fired) { Why(botanist, "fired"); return false; }

                // IsWaitingOutside is deliberately not a blocker. It reads as "has no
                // work right now", not "may not work" -- the same botanist flips between
                // waiting and working within seconds. Since standing idle outside is
                // exactly the moment this mod exists for, treating it as a blocker
                // stopped the feature dead for every botanist but the busiest one.
                if (!botanist.CanWork())
                {
                    Why(botanist, $"may not work right now (paid today: {botanist.PaidForToday})");
                    return false;
                }

                return true;
            }
            catch { return false; }
        }

        private static readonly Dictionary<string, float> _throttled = new();

        private static bool Throttle(string key, float seconds)
        {
            var now = UnityEngine.Time.realtimeSinceStartup;
            if (_throttled.TryGetValue(key, out var last) && now - last < seconds) return false;
            _throttled[key] = now;
            return true;
        }

        // ---- deciding what to fetch --------------------------------------------

        private static Job? FindJob(Botanist botanist, MoveItemBehaviour behaviour)
        {
            var config = botanist.configuration;
            if (config == null) return null;

            var stations = config.AssignedSpawnStations;
            if (stations == null || stations.Count == 0) return null;

            // The game's own Supplies field. Nothing picked means nothing fetched.
            var supplies = config.Supplies == null ? null : config.Supplies.SelectedObject;
            if (supplies == null) { Why(botanist, "no supplies picked on the clipboard"); return null; }

            var rack = supplies.TryCast<PlaceableStorageEntity>();
            if (rack == null) { Why(botanist, "the supplies object is not a storage rack"); return null; }

            var topUps = new List<Job>();
            var slotsSeen = 0;

            for (var i = 0; i < stations.Count; i++)
            {
                var station = stations[i];
                if (station == null) continue;

                foreach (var syringe in new[] { false, true })
                {
                    var slot = syringe ? station.SyringeSlot : station.GrainBagSlot;
                    if (!Usable(slot)) continue;
                    slotsSeen++;

                    foreach (var job in MatchIn(rack, station, slot, syringe))
                    {
                        // An empty slot is a station standing still, so it goes first.
                        if (!job.SlotEmpty) { topUps.Add(job); continue; }
                        if (Reachable(behaviour, job)) return job;
                    }
                }
            }

            if (topUps.Count == 0)
            {
                Why(botanist, $"nothing needed: {slotsSeen} input slot(s) checked against "
                           + $"{World.Describe(new ITransitEntity(rack.Pointer))}, none with room "
                           + $"for {Settings.MinPerTrip}+ of anything in it");
                return null;
            }

            // One refused delivery must not hold up the rest. Trying only the first one left a
            // botanist asking for the same impossible trip every two seconds.
            foreach (var job in topUps)
                if (Reachable(behaviour, job)) return job;

            Why(botanist, $"all {topUps.Count} possible top-up(s) refused");
            return null;
        }

        /// <summary>
        /// Says why a botanist is not fetching. Every path out of Consider used to be
        /// silent, so "it stopped working" and "there is nothing to do" looked identical
        /// in the log -- which is the difference between a bug and correct behaviour.
        /// </summary>
        private static void Why(Botanist botanist, string reason)
        {
            if (!Settings.Debug) return;
            if (!Throttle($"why|{botanist.Pointer}|{reason}", 30f)) return;

            Mod.Log.Msg($"[idle] {World.Name(botanist)}: {reason}.");
        }

        private static bool Usable(ItemSlot? slot)
        {
            if (slot == null) return false;
            try { return !slot.IsAddLocked && !slot.IsLocked; }
            catch { return false; }
        }

        /// <summary>
        /// Whether the station itself lists this item for this slot. The supply rack is shared
        /// with soil, seeds and fertilizer, so a slot that turned out to accept more than it
        /// can use would be filled with the wrong thing.
        /// </summary>
        private static bool Belongs(Il2CppScheduleOne.StationFramework.MushroomSpawnStation station,
            ItemInstance item, bool syringe)
        {
            var id = World.ItemId(item);
            if (!syringe) return station._grainBagDefinition != null && station._grainBagDefinition.ID == id;

            var valid = station._validSporeSyringeDefinitions;
            if (valid == null) return false;
            for (var i = 0; i < valid.Length; i++)
                if (valid[i] != null && valid[i].ID == id) return true;
            return false;
        }

        /// <summary>MinPerTrip, but never more than half a stack: an item that stacks to
        /// five would otherwise only ever be fetched for an empty slot.</summary>
        private static int WorthIt(ItemInstance item)
            => Math.Min(Settings.MinPerTrip, Math.Max(1, item.Cast<BaseItemInstance>().StackLimit / 2));

        /// <summary>
        /// GetCapacityForItem answers hard filters, the player's own slot filter and the
        /// free space in one number. Asking it beats reasoning about what belongs
        /// where: the slot already knows, and its answer is the one that decides.
        /// </summary>
        private static List<Job> MatchIn(PlaceableStorageEntity rack,
            Il2CppScheduleOne.StationFramework.MushroomSpawnStation station, ItemSlot slot, bool syringe)
        {
            var jobs = new List<Job>();
            var stock = rack.OutputSlots;
            if (stock == null) return jobs;

            for (var i = 0; i < stock.Count; i++)
            {
                var item = stock[i] == null ? null : stock[i].ItemInstance;
                if (item == null || !Belongs(station, item, syringe)) continue;

                int capacity;
                bool empty;
                try
                {
                    capacity = slot.GetCapacityForItem(item, true);
                    empty = slot.ItemInstance == null;
                }
                catch { continue; }

                if (capacity <= 0) continue;

                // A slot with one space left is not worth the walk. An empty one always is:
                // that station is doing nothing at all until something arrives.
                if (!empty && capacity < WorthIt(item)) continue;

                jobs.Add(new Job
                {
                    From = new ITransitEntity(rack.Pointer),
                    To = new ITransitEntity(station.Pointer),
                    Item = item,
                    Capacity = capacity,
                    SlotEmpty = empty,
                });
            }

            return jobs;
        }

        // ---- can it actually be walked ------------------------------------------

        /// <summary>
        /// Whether an NPC can get to both ends. Cached per rack-and-station pair: it is
        /// a property of the building, not of today's stock, and a locker that cannot be
        /// reached will still be unreachable in a minute. Without the cache every
        /// unreachable pair would be re-tested for every botanist, forever.
        /// </summary>
        private static bool Reachable(MoveItemBehaviour behaviour, Job job)
        {
            var source = job.From;
            var destination = job.To;
            var key = World.Key(source) + "|" + World.Key(destination);
            var now = UnityEngine.Time.realtimeSinceStartup;

            if (_reachable.TryGetValue(key, out var cached) && now < cached.Until)
            {
                if (!cached.Ok) return false;
            }

            TransitRoute? route = null;
            try
            {
                route = new TransitRoute(source, destination);

                var ok = behaviour.CanGetToSource(route) && behaviour.CanGetToDestination(route);
                _reachable[key] = new Reach { Ok = ok, Until = now + 60f };

                if (!ok)
                {
                    if (Settings.Debug)
                        Mod.Log.Msg($"[skip] {World.Describe(source)} -> {World.Describe(destination)}: "
                                  + "an employee cannot reach one end.");
                    return false;
                }

                // Item-specific, so not cached: the same route is fine for one item and
                // refused for another. Ask with the item itself, never with its ID: by ID the
                // game judges the first stack of that name, so a rack holding two qualities
                // had the right one refused because of the wrong one in front of it.
                if (!behaviour.IsTransitRouteValid(route, job.Item, out var reason))
                {
                    if (Settings.Debug && Throttle($"refused|{key}|{World.ItemId(job.Item)}|{reason}", 30f))
                        Mod.Log.Msg($"[skip] {World.Describe(source)} -> {World.Describe(destination)} "
                                  + $"for {World.ItemId(job.Item)}: the game rejects the route ({reason}).");
                    return false;
                }

                job.Route = route;
                route = null; // handed over; do not destroy it below
                return true;
            }
            catch (Exception e)
            {
                if (Settings.Debug) Mod.Log.Warning($"[skip] route check failed: {e.Message}");
                return false;
            }
            finally
            {
                if (route != null) { try { route.Destroy(); } catch { } }
            }
        }

        // ---- handing it over -----------------------------------------------------

        private static void Assign(Botanist botanist, MoveItemBehaviour behaviour, Job job)
        {
            var amount = Math.Min(job.Capacity, Settings.MaxPerTrip);
            if (amount < 1) amount = 1;

            try
            {
                // Whatever route this botanist was given last time is finished with, and
                // nothing else refers to it.
                if (_assigned.TryGetValue(botanist.Pointer, out var old) && old != null)
                {
                    try { old.Destroy(); } catch { }
                }
                _assigned[botanist.Pointer] = job.Route!;

                behaviour.Initialize(job.Route, job.Item.GetCopy(1), amount, false);
                behaviour.Enable();

                if (Settings.Debug)
                    Mod.Log.Msg($"[fetch] {World.Name(botanist)}: {amount}x {World.ItemId(job.Item)} "
                              + $"from {World.Describe(job.From)} "
                              + $"to {World.Describe(job.To)}"
                              + $"{(job.SlotEmpty ? " (slot was empty)" : "")}");
            }
            catch (Exception e)
            {
                Mod.Log.Warning($"could not hand {World.Name(botanist)} a delivery: {e.Message}");
            }
        }

        /// <summary>Called for every delivery any employee is given, by the game or by a mod.</summary>
        public static void NoteJob(MoveItemBehaviour behaviour)
        {
            if (behaviour == null) return;
            _handedOver[behaviour.Pointer] = UnityEngine.Time.realtimeSinceStartup;
        }

        /// <summary>Called when a save is left, so nothing points at a destroyed world.</summary>
        public static void Reset()
        {
            foreach (var route in _assigned.Values)
            {
                if (route == null) continue;
                try { route.Destroy(); } catch { }
            }

            _assigned.Clear();
            _nextCheck.Clear();
            _handedOver.Clear();
            _reachable.Clear();
        }
    }
}
