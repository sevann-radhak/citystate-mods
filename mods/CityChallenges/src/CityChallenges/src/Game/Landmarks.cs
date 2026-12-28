using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CityChallenges.Core;
using CityChallenges.Logic;
using UnityEngine;

namespace CityChallenges.Game
{
    /// <summary>
    /// The real landmarks in the game. A landmark shows its model on its lot: the model's holder is made, the walls of the
    /// game's building are hidden, and a keeper hides them again when the game draws them back. Private fields of the game
    /// are read by reflection and found once; a missing field logs one line and the normal building stays.
    /// </summary>
    internal static class Landmarks
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        /// <summary>The mark that the walls get in the game's colour slot.</summary>
        private const float Mark = -1f;

        /// <summary>The walls are checked every tenth frame.</summary>
        private const int CheckEvery = 10;

        /// <summary>The smallest scale after a load, when nothing fits at 0.75 (R3, with a smaller model).</summary>
        private const float AfterLoadScale = 0.60f;

        private static FieldInfo lotSlotsField, buildingsField, activeField, blockCountField, colorField, boundsField;
        private static bool reflectionBroken;

        /// <summary>A real landmark that stands: its lot, its holder and whether its walls are hidden.</summary>
        internal sealed class Entry
        {
            public string Id;
            public LotUnit Lot;
            public GameObject Holder;
            public LandmarkSpot Spot;
            public double Lift;
            public bool Hidden;
            public bool Recheck;
        }

        private static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        /// <summary>Landmarks whose walls could not be hidden or whose model failed: the normal building stays until the next load.</summary>
        private static readonly HashSet<string> failed = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Log lines that are written once for each load.</summary>
        private static readonly HashSet<string> logged = new HashSet<string>(StringComparer.Ordinal);

        private static Keeper keeper;

        /// <summary>The lot of a record: the lot at its index first, else the lot whose centre is within 1 m. A found lot with another index is written into the record.</summary>
        internal static LotUnit Find(LandmarkLot record)
        {
            if (record == null || LotManager.lots == null) return null;
            LotUnit[] lots = LotManager.lots;
            if (record.Index >= 0 && record.Index < lots.Length && Near(lots[record.Index], record) && KindOf(lots[record.Index]) == record.Kind)
            {
                return lots[record.Index];
            }
            for (int i = 0; i < lots.Length; i++)
            {
                LotUnit lot = lots[i];
                if (lot == null || !Near(lot, record) || KindOf(lot) != record.Kind) continue;
                record.Index = i;
                return lot;
            }
            return null;
        }

        private static bool Near(LotUnit lot, LandmarkLot record)
        {
            if (lot == null || lot.data == null) return false;
            float dx = lot.data.center.x - record.X, dz = lot.data.center.z - record.Z;
            return dx * dx + dz * dz <= 1f;
        }

        /// <summary>The kind of a lot: industry, shops, offices or university. Null for any other lot.</summary>
        internal static string KindOf(LotUnit lot)
        {
            if (lot == null) return null;
            if (lot.serviceType == ServiceType.University) return "university";
            if (lot.serviceType != ServiceType.None) return null;
            switch (lot.estate)
            {
                case EstateType.BI:
                case EstateType.AI:
                    return "industry";
                case EstateType.BR:
                case EstateType.AR:
                    return "shops";
                case EstateType.BO:
                case EstateType.AO:
                    return "offices";
                default:
                    return null;
            }
        }

        /// <summary>
        /// Presence of a real landmark. Unknown when the lots cannot be read. Absent: no record, a record without a lot,
        /// or no lot found. A lot that is closed or in works is still present.
        /// </summary>
        internal static WonderPresence Presence(WonderRecord record)
        {
            if (record == null || record.Lot == null) return WonderPresence.Absent;
            if (LotManager.lots == null) return WonderPresence.Unknown;
            return Find(record.Lot) != null ? WonderPresence.Present : WonderPresence.Absent;
        }

        /// <summary>Open: finished, not abandoned, with workers above 0. Found and not so: Closed. Else Unknown.</summary>
        internal static LandmarkOpen Open(WonderRecord record)
        {
            if (record == null || record.Lot == null || LotManager.lots == null) return LandmarkOpen.Unknown;
            LotUnit lot = Find(record.Lot);
            if (lot == null) return LandmarkOpen.Unknown;
            return IsOpen(lot) ? LandmarkOpen.Open : LandmarkOpen.Closed;
        }

        /// <summary>Finished, not abandoned, with workers.</summary>
        internal static bool IsOpen(LotUnit lot)
        {
            return lot != null && lot.data != null && lot.finished && !lot.data.IsAbandoned() && lot.data.workers > 0;
        }

        /// <summary>True when a real landmark of the city state already stands on this lot.</summary>
        internal static bool Taken(RewardsState state, LotUnit lot)
        {
            if (state == null || lot == null) return false;
            foreach (WonderRecord record in state.Wonders)
            {
                if (record.Lot != null && Find(record.Lot) == lot) return true;
            }
            return false;
        }

        /// <summary>
        /// The best lot for a landmark of this kind: open, not taken, and a place for the model. Highest scale, then most workers.
        /// Null when none. The count is the number of lots where the model fits.
        /// </summary>
        internal static LotUnit BestLot(WonderDefinition def, MonumentModel row, RewardsState state, out int count)
        {
            count = 0;
            LotUnit best = null;
            float bestScale = 0f;
            int bestWorkers = -1;
            if (LotManager.lots == null) return null;
            foreach (LotUnit lot in LotManager.lots)
            {
                if (lot == null || KindOf(lot) != def.Building || !IsOpen(lot) || Taken(state, lot)) continue;
                double lift;
                LandmarkSpot spot = Spot(lot, row, out lift);
                if (spot.Scale <= 0f) continue;
                count++;
                int workers = lot.data.workers;
                if (spot.Scale > bestScale || (spot.Scale == bestScale && workers > bestWorkers))
                {
                    best = lot;
                    bestScale = spot.Scale;
                    bestWorkers = workers;
                }
            }
            return best;
        }

        /// <summary>The best place of a model on the lot, at the smallest scale given (0.75 for a new building). Scale 0 when nothing fits.</summary>
        internal static LandmarkSpot Spot(LotUnit lot, MonumentModel row)
        {
            double lift;
            return Spot(lot, row, out lift, LandmarkRules.SmallestScale);
        }

        /// <summary>As <see cref="Spot(LotUnit, MonumentModel)"/>, with the lift (the highest ground of the spot's tiles, building tiles excluded).</summary>
        internal static LandmarkSpot Spot(LotUnit lot, MonumentModel row, out double lift)
        {
            return Spot(lot, row, out lift, LandmarkRules.SmallestScale);
        }

        private static LandmarkSpot Spot(LotUnit lot, MonumentModel row, out double lift, float smallestScale)
        {
            lift = 0;
            var empty = new LandmarkSpot();
            if (lot == null || lot.data == null || row == null || lot.data.grid == null) return empty;
            var full = new bool[lot.data.xSize, lot.data.zSize];
            var above = new double[lot.data.xSize, lot.data.zSize];
            for (int x = 0; x < lot.data.xSize; x++)
            {
                for (int z = 0; z < lot.data.zSize; z++)
                {
                    LotTile tile = lot.data.grid[x, z];
                    above[x, z] = tile.exists ? Raycaster._.GetTerrainHeightAt(tile.position) - lot.data.height : 0;
                    full[x, z] = LandmarkRules.Usable(tile.exists, tile.type, above[x, z]);
                }
            }
            LandmarkSpot spot = LandmarkRules.Fit(full, row.MaxX - row.MinX, row.MaxZ - row.MinZ, smallestScale);
            if (spot.Scale <= 0f) return spot;
            double highest = double.NegativeInfinity;
            for (int x = spot.X; x < spot.X + spot.Width; x++)
            {
                for (int z = spot.Z; z < spot.Z + spot.Depth; z++)
                {
                    if (lot.data.grid[x, z].type != 0 && above[x, z] > highest) highest = above[x, z];
                }
            }
            lift = LandmarkRules.Lift(double.IsNegativeInfinity(highest) ? 0 : highest);
            return spot;
        }

        /// <summary>
        /// The spot of a landmark: the one kept while it is shown (it does not move), else the best spot now at 0.75. After a
        /// load (no entry yet), 0.60 when 0.75 finds nothing. False when nothing fits; the normal building stays.
        /// </summary>
        internal static bool SpotFor(string id, MonumentModel row, LotUnit lot, out LandmarkSpot spot, out double lift)
        {
            Entry entry;
            if (entries.TryGetValue(id, out entry) && entry.Holder != null)
            {
                spot = entry.Spot;
                lift = entry.Lift;
                return true;
            }
            spot = Spot(lot, row, out lift, LandmarkRules.SmallestScale);
            if (spot.Scale > 0f) return true;
            if (entry == null)
            {
                spot = Spot(lot, row, out lift, AfterLoadScale);
                if (spot.Scale > 0f)
                {
                    Once("smaller " + id, "City Challenges landmark " + id + ": a smaller model fits after the load (scale " + spot.Scale.ToString("0.00") + ").");
                    return true;
                }
            }
            Once("nofit " + id, "City Challenges landmark " + id + ": no place fits on its lot; the normal building stays.");
            return false;
        }

        /// <summary>
        /// Shows the model of a real landmark on its lot. The holder is made once and kept. The walls are hidden now, or by the keeper
        /// when the game draws the lot again. An error takes this landmark out: the normal building shows until the next load.
        /// </summary>
        internal static bool Show(string id, MonumentModel row, LotUnit lot, LandmarkSpot spot, double lift, int stage)
        {
            if (failed.Contains(id)) return false;
            try
            {
                Entry entry = EntryOf(id, lot);
                if (entry.Holder == null)
                {
                    LotTile first = lot.data.grid[spot.X, spot.Z];
                    LotTile last = lot.data.grid[spot.X + spot.Width - 1, spot.Z + spot.Depth - 1];
                    Vector3 middle = (first.position + last.position) * 0.5f;
                    middle.y = lot.data.height + lot.data.houseRise + (float)lift;
                    entry.Holder = new GameObject("CC " + id + " landmark");
                    entry.Holder.transform.position = middle;
                    entry.Holder.transform.rotation = Quaternion.LookRotation(lot.data.lotRotation * Vector3.right, Vector3.up);
                    entry.Holder.transform.localScale = Vector3.one * spot.Scale;
                }
                entry.Spot = spot;
                entry.Lift = lift;
                WonderModel.ShowOn(row, entry.Holder, stage, id, withClose: stage == row.Stages);
                EnsureKeeper();
                if (!entry.Hidden) TryHide(entry);
                return true;
            }
            catch (Exception e)
            {
                Fail(id, lot, "the model could not be shown (" + e.Message + ")");
                return false;
            }
        }

        private static Entry EntryOf(string id, LotUnit lot)
        {
            Entry entry;
            if (!entries.TryGetValue(id, out entry))
            {
                entry = new Entry { Id = id };
                entries[id] = entry;
            }
            entry.Lot = lot;
            return entry;
        }

        /// <summary>Hides the walls now. False when the game does not draw the lot now: the keeper tries again.</summary>
        private static bool TryHide(Entry entry)
        {
            if (!ResolveFields()) throw new InvalidOperationException("the game's building fields are not as expected");
            if (!HideNow(entry)) return false;
            entry.Hidden = true;
            return true;
        }

        /// <summary>Returns true when the walls were hidden now.</summary>
        private static bool HideNow(Entry entry)
        {
            LotUnit lot = entry.Lot;
            object slot;
            int index;
            IList list;
            if (!SlotOf(lot, out slot, out index, out list)) return false;
            if (!(bool)activeField.GetValue(slot)) return false;

            int count = (int)blockCountField.GetValue(slot);
            for (int i = 0; i < count; i++) VPIGBuildingManager.SetBlockMatrix(lot, i, Matrix4x4.zero);
            SGBuildingExtras.Unregister(lot);

            var value = (VPIGColorGPU)colorField.GetValue(slot);
            value.wall.w = Mark;
            colorField.SetValue(slot, value);
            list[index] = slot;
            SunShadows.MarkDirty((Bounds)boundsField.GetValue(slot));
            RemoveProps(lot);
            return true;
        }

        /// <summary>Takes away the objects of the lot: signs, roof units and small objects. The reflection boxes stay.</summary>
        private static void RemoveProps(LotUnit lot)
        {
            VPIGPropManager.Unregister(lot);
            if (lot.propParent != null) SetRenderersOff(lot.propParent);
            if (lot.signsParent != null) SetRenderersOff(lot.signsParent);
        }

        private static void SetRenderersOff(GameObject parent)
        {
            foreach (Renderer r in parent.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        private static bool SlotOf(LotUnit lot, out object slot, out int index, out IList list)
        {
            slot = null;
            index = -1;
            var slots = (Dictionary<LotUnit, int>)lotSlotsField.GetValue(VPIGBuildingManager._);
            list = (IList)buildingsField.GetValue(VPIGBuildingManager._);
            if (!slots.TryGetValue(lot, out index)) return false;
            slot = list[index];
            return slot != null;
        }

        /// <summary>Finds the private fields once. Throws when one is missing (then the landmarks keep their normal buildings).</summary>
        private static bool ResolveFields()
        {
            if (reflectionBroken) return false;
            if (lotSlotsField != null) return true;
            Type building = typeof(VPIGBuildingManager);
            FieldInfo lotSlots = building.GetField("lotSlots", Any);
            FieldInfo buildings = building.GetField("buildings", Any);
            Type slotType = buildings == null ? null : buildings.FieldType.IsGenericType ? buildings.FieldType.GetGenericArguments()[0] : null;
            FieldInfo active = slotType == null ? null : slotType.GetField("active", Any);
            FieldInfo blockCount = slotType == null ? null : slotType.GetField("blockCount", Any);
            FieldInfo color = slotType == null ? null : slotType.GetField("color", Any);
            FieldInfo bounds = slotType == null ? null : slotType.GetField("bounds", Any);
            if (lotSlots == null || buildings == null || active == null || blockCount == null || color == null || bounds == null)
            {
                reflectionBroken = true;
                Once("fields", "City Challenges: the game's building fields are not as expected; landmarks keep their normal buildings.");
                return false;
            }
            lotSlotsField = lotSlots;
            buildingsField = buildings;
            activeField = active;
            blockCountField = blockCount;
            colorField = color;
            boundsField = bounds;
            return true;
        }

        /// <summary>
        /// One landmark fails: one log line, the entry is taken out, its holder is removed and the game builds its own building
        /// again. The landmark is not tried again until the next load. The record stays.
        /// </summary>
        private static void Fail(string id, LotUnit lot, string why)
        {
            Once("fail " + id, "City Challenges landmark " + id + ": " + why + ". The normal building shows until the next load.");
            failed.Add(id);
            Remove(id);
            WonderModel.Drop(id);
            if (lot != null && World._ != null && Census._ != null) World._.StartCoroutine(Census._.RebuildBuildingMesh(lot));
        }

        /// <summary>Takes a landmark out of the keeper and the list: its holder goes, and nothing hides its walls any more.</summary>
        internal static void Remove(string id)
        {
            Entry entry;
            if (!entries.TryGetValue(id, out entry)) return;
            entries.Remove(id);
            entry.Hidden = false;
            if (entry.Holder != null) UnityEngine.Object.Destroy(entry.Holder);
            entry.Holder = null;
        }

        /// <summary>The holder of a shown landmark, or null. Used by the camera.</summary>
        internal static GameObject HolderOf(string id)
        {
            Entry entry;
            return entries.TryGetValue(id, out entry) ? entry.Holder : null;
        }

        /// <summary>Whether a landmark has failed in this load.</summary>
        internal static bool Failed(string id)
        {
            return failed.Contains(id);
        }

        /// <summary>Gives a real landmark back: the model goes, the lot gets its old limits and its own building is built again.</summary>
        internal static void Back(string id, LotUnit lot, LandmarkLot old)
        {
            WonderModel.Drop(id);
            Remove(id);
            if (lot != null && old != null) Unlock(lot, old);
            if (lot != null && World._ != null && Census._ != null) World._.StartCoroutine(Census._.RebuildBuildingMesh(lot));
        }

        /// <summary>Locks the lot as the trial did: the floors stay as they are, and the two class switches are the ones of the estate. Returns the old values.</summary>
        internal static LandmarkLot Lock(LotUnit lot)
        {
            var old = new LandmarkLot
            {
                MinFloors = lot.data.zoningMinFloors,
                MaxFloors = lot.data.zoningMaxFloors,
                Low = lot.data.booleans[4],
                High = lot.data.booleans[5],
                Kind = KindOf(lot)
            };
            lot.data.zoningMaxFloors = lot.data.floorsReal;
            lot.data.zoningMinFloors = Math.Min(lot.data.zoningMinFloors, lot.data.floorsReal);
            if (lot.rci != RCI.S)
            {
                bool high = lot.estate == EstateType.AI || lot.estate == EstateType.AR || lot.estate == EstateType.AO;
                lot.data.booleans[4] = !high;
                lot.data.booleans[5] = high;
            }
            return old;
        }

        /// <summary>Writes the old limits and class switches back.</summary>
        internal static void Unlock(LotUnit lot, LandmarkLot old)
        {
            lot.data.zoningMinFloors = (byte)old.MinFloors;
            lot.data.zoningMaxFloors = (byte)old.MaxFloors;
            lot.data.booleans[4] = old.Low;
            lot.data.booleans[5] = old.High;
        }

        private static void Once(string key, string text)
        {
            if (!logged.Add(key)) return;
            ModLog.Info(text);
        }

        /// <summary>One log line for each load, under this key.</summary>
        internal static void NoteOnce(string key, string text)
        {
            Once("note " + key, text);
        }

        private static void EnsureKeeper()
        {
            if (keeper != null) return;
            keeper = new GameObject("CC landmark walls").AddComponent<Keeper>();
        }

        /// <summary>The scene unloads: holders, the keeper and the per-load state go. The lots stay as they are.</summary>
        internal static void Forget()
        {
            foreach (Entry entry in entries.Values)
            {
                if (entry.Holder != null) UnityEngine.Object.Destroy(entry.Holder);
            }
            entries.Clear();
            failed.Clear();
            logged.Clear();
            if (keeper != null) UnityEngine.Object.Destroy(keeper.gameObject);
            keeper = null;
        }

        /// <summary>
        /// Watches the walls of the shown landmarks. Every tenth frame it hides the walls again where the mark is gone or the
        /// lot was not drawn. The game's LotBuilt event checks the lot in the next frame; LotRemoved takes the model out at once.
        /// An error takes that landmark out (see <see cref="Fail"/>), so the loop never repeats an error.
        /// </summary>
        private sealed class Keeper : MonoBehaviour
        {
            private readonly List<string> ids = new List<string>();
            private int frame;
            private bool recheckAll;

            private void Awake()
            {
                SGModAPI.LotBuilt += OnBuilt;
                SGModAPI.LotRemoved += OnRemoved;
            }

            private void OnDestroy()
            {
                SGModAPI.LotBuilt -= OnBuilt;
                SGModAPI.LotRemoved -= OnRemoved;
            }

            private void OnBuilt(LotUnit lot)
            {
                foreach (Entry entry in entries.Values)
                {
                    if (entry.Lot == lot) entry.Recheck = true;
                }
                recheckAll = true;
            }

            private void OnRemoved(LotUnit lot)
            {
                ids.Clear();
                foreach (Entry entry in entries.Values)
                {
                    if (entry.Lot == lot) ids.Add(entry.Id);
                }
                foreach (string id in ids)
                {
                    WonderModel.Drop(id);
                    Remove(id);
                }
            }

            private void LateUpdate()
            {
                frame++;
                bool check = frame % CheckEvery == 0;
                if (!check && !recheckAll) return;
                recheckAll = false;

                ids.Clear();
                foreach (string id in entries.Keys) ids.Add(id);
                for (int i = 0; i < ids.Count; i++)
                {
                    Entry entry;
                    if (!entries.TryGetValue(ids[i], out entry) || entry.Lot == null) continue;
                    try
                    {
                        if (entry.Recheck)
                        {
                            entry.Recheck = false;
                            entry.Hidden = false;
                        }
                        if (!entry.Hidden)
                        {
                            TryHide(entry);
                        }
                        else if (check && !MarkKept(entry))
                        {
                            HideNow(entry);
                        }
                    }
                    catch (Exception e)
                    {
                        Fail(entry.Id, entry.Lot, "the walls could not be checked (" + e.Message + ")");
                    }
                }
            }

            /// <summary>True when the walls still carry the mark. A lot that the game does not draw now counts as kept.</summary>
            private static bool MarkKept(Entry entry)
            {
                object slot;
                int index;
                IList list;
                if (!SlotOf(entry.Lot, out slot, out index, out list)) return true;
                return ((VPIGColorGPU)colorField.GetValue(slot)).wall.w == Mark;
            }
        }
    }
}
