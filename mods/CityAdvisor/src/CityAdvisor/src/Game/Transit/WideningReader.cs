using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace CityAdvisor.src.Game.Transit
{
    /// <summary>
    /// 1.7.0 B2: the buildings that the game would demolish to give a street of the corridor its bus lane. It copies the box query of
    /// RoadTool.ValidateRoadPlacement on the street that exists. It never calls that method: it writes in bulldozer.selection.
    /// Read only: it makes no object, no road and no RoadData, and it writes in no field of the game.
    /// Main thread. <see cref="Start"/> once, then <see cref="Step"/> once per frame until <see cref="Running"/> is false.
    /// </summary>
    public sealed class WideningReader
    {
        /// <summary>The same size as RoadTool.overlapColliders: with a full buffer the game refuses the change.</summary>
        private const int BufferSize = 128;

        /// <summary>The longest work in one frame. It is checked after each box.</summary>
        private const double StepMs = 0.5;

        private const int MaxBoxesPerStep = 24;
        private const int LengthSamples = 32;   // The game's own number

        // 30 m is left out: the mod does not know if the player can choose it.
        private static readonly int[] Widths = { 6, 12, 18, 24 };

        private readonly Collider[] hits = new Collider[BufferSize];
        private readonly Stopwatch clock = new();
        private readonly List<int> queue = new();
        private readonly List<WideningRoad> done = new();
        private readonly List<WideningBuilding> touched = new();
        private readonly HashSet<int> seenColliders = new();
        private readonly HashSet<int> seenLots = new();
        private Func<int, int> categoryOf;
        private int next;

        // The street that is read now. Null: the next step takes one from the queue.
        private SplineComputer road;
        private RoadData roadData;
        private int links;
        private Vector3 p0, p1, p2, p3, from;
        private int boxes, box, mask;
        private float halfWidth, inset;

        public bool Running { get; private set; }

        /// <summary>The totals of the last finished read. Null: nothing was read yet.</summary>
        public WideningResult Result { get; private set; }

        /// <summary>The first error of this read, for the log. Null when there was none.</summary>
        public string FirstError { get; private set; }

        /// <summary>Lots with no building in the way. The game counts them; the card does not. For the log only.</summary>
        public int EmptyLots { get; private set; }

        /// <summary>Starts a read. The result before stays until this one ends.</summary>
        /// <param name="roads">Indices in RoadManager.allRoads.</param>
        /// <param name="serviceCategory">Lot index to (int)Category; -1 when the scan has no such building.</param>
        public void Start(IEnumerable<int> roads, Func<int, int> serviceCategory)
        {
            StopRead();
            queue.AddRange(roads ?? Array.Empty<int>());
            categoryOf = serviceCategory;
            FirstError = null;
            EmptyLots = 0;
            Running = true;
        }

        /// <summary>Stops and forgets everything: the card is not chosen, or the city closed.</summary>
        public void Cancel()
        {
            StopRead();
            Result = null;
        }

        /// <summary>One frame of work. Never throws. True when the read ended in this call.</summary>
        public bool Step()
        {
            if (!Running)
            {
                return false;
            }

            clock.Restart();
            for (int i = 0; i < MaxBoxesPerStep && clock.Elapsed.TotalMilliseconds < StepMs; i++)
            {
                if (road is null && next >= queue.Count)
                {
                    WideningResult result = WideningReport.Build(done);
                    StopRead();
                    Result = result;
                    return true;
                }

                try
                {
                    if (road is null)
                    {
                        Open(queue[next++]);
                    }
                    else
                    {
                        ReadBox();
                    }
                }
                catch (Exception e)
                {
                    FirstError ??= e.ToString();
                    Close(known: false, sameWidth: false);
                }
            }
            return false;
        }

        /// <summary>Takes the next street: its new width and its boxes. It reads no box yet.</summary>
        private void Open(int index)
        {
            touched.Clear();
            seenColliders.Clear();

            RoadTool tool = RoadTool._;
            Assets assets = Assets._;
            Raycaster ray = Raycaster._;
            SplineComputer[] all = RoadManager.allRoads;
            SplineComputer candidate = all != null && index >= 0 && index < all.Length ? all[index] : null;
            if (tool == null || assets == null || ray == null || candidate == null || candidate.roadData == null || candidate.pointCount < 2
                || candidate.roadData.tunnelSpan)   // A tunnel has another rule for the buildings above it: not known
            {
                Close(known: false, sameWidth: false);
                return;
            }

            RoadData data = candidate.roadData;
            int now = data.halfSize * 2;
            int wide = NewWidth(assets, now, data.RoadMesh().OneWay);
            if (wide == 0)
            {
                Close(known: false, sameWidth: false);
                return;
            }
            if (wide == now)
            {
                Close(known: true, sameWidth: true);
                return;
            }

            // From here: the numbers of ValidateRoadPlacement, in its order.
            float length = Utils.CalculateBezierLength2DGeminiSample(candidate, LengthSamples);
            boxes = Mathf.Max(1, Mathf.CeilToInt(length / Mathf.Max(1f, tool.blockCheckLength)));
            inset = tool.blockCheckInset;
            halfWidth = (wide / 2) - inset;
            mask = ray.roadsOnly.value | ray.buildingsOnly.value | ray.sidewalksOnly.value | ray.propsOnly.value;
            Utils.SplineToBezierPoints(candidate, out p0, out p1, out p2, out p3);
            from = Utils.GetPositionAlongBezierCurve(p0, p1, p2, p3, 0f);
            box = 0;
            links = TrafficNetwork.linksVersion;
            roadData = data;
            road = candidate;
        }

        private void ReadBox()
        {
            // The street changed between two frames: what was read is of another street.
            if (road == null || !ReferenceEquals(road.roadData, roadData) || TrafficNetwork.linksVersion != links)
            {
                Close(known: false, sameWidth: false);
                return;
            }

            Vector3 to = Utils.GetPositionAlongBezierCurve(p0, p1, p2, p3, (box + 1f) / boxes);
            Vector3 along = to - from;
            along.y = 0f;
            float size = along.magnitude;
            Quaternion turn = size > 0.001f ? Quaternion.LookRotation(along / size, Vector3.up) : Quaternion.identity;
            Vector3 half = new(halfWidth, 2048f, (size * 0.5f) - inset);
            int count = Physics.OverlapBoxNonAlloc((from + to) * 0.5f, half, hits, turn, mask, QueryTriggerInteraction.Ignore);
            if (count >= hits.Length)
            {
                Close(known: false, sameWidth: false);   // Full: there can be more. Never "free".
                return;
            }

            for (int i = 0; i < count; i++)
            {
                Collider hit = hits[i];
                if (hit != null && seenColliders.Add(hit.GetInstanceID()) && Raycaster.PickOwner(hit) is LotUnit lot && lot.data != null)
                {
                    Add(lot);
                }
            }

            from = to;
            box++;
            if (box >= boxes)
            {
                Close(known: true, sameWidth: false);
            }
        }

        private void Add(LotUnit lot)
        {
            int id = lot.data.lotIndex;
            if (lot.data.state is LotState.Provisional or LotState.Vacant)
            {
                if (seenLots.Add(id))
                {
                    EmptyLots++;
                }
                return;
            }
            bool service = lot.rci == RCI.S;
            touched.Add(new WideningBuilding(id, service, service && categoryOf != null ? categoryOf(id) : -1));   // Repeated ids: WideningReport counts each once
        }

        /// <summary>The narrowest street with a bus lane, of the same direction rule, that is not narrower than now. 0: there is none.</summary>
        private static int NewWidth(Assets assets, int now, bool oneWay)
        {
            foreach (int width in Widths)
            {
                RoadMesh[] meshes = width >= now ? assets.RoadMeshes(width) : null;
                if (meshes == null)
                {
                    continue;
                }
                foreach (RoadMesh mesh in meshes)
                {
                    if (mesh != null && mesh.sidewalkType == SidewalkType.BusLane && mesh.OneWay == oneWay)
                    {
                        return width;
                    }
                }
            }
            return 0;
        }

        /// <summary>Ends the street of now and keeps its result. An unknown street keeps no building.</summary>
        private void Close(bool known, bool sameWidth)
        {
            done.Add(new WideningRoad(known, sameWidth, known && !sameWidth ? touched.ToArray() : null));
            road = null;
            roadData = null;
            Array.Clear(hits, 0, hits.Length);   // No reference to a collider of the game is kept
        }

        private void StopRead()
        {
            Running = false;
            queue.Clear();
            done.Clear();
            touched.Clear();
            seenColliders.Clear();
            seenLots.Clear();
            next = 0;
            road = null;
            roadData = null;
            categoryOf = null;
            Array.Clear(hits, 0, hits.Length);
        }
    }
}
