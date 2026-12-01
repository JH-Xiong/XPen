using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;

namespace PurplePen
{
    /// <summary>
    /// Spatial sorting kernel behind the "Reorganize controls" (整理检查点) feature.
    ///
    /// Goal: renumber the ordinary controls of an event so that controls with nearby
    /// numbers also lie close together on the map, which makes physical course setting
    /// easier. Only the machine code changes; descriptions, symbols, punch patterns and
    /// locations are left untouched.
    ///
    /// The walk is a greedy nearest-neighbour tour:
    ///   1. the first (lowest numbered) control is the one closest to the start,
    ///   2. every following control is the unassigned one closest to the previous.
    ///
    /// Uniqueness: ties are resolved by a fixed geometric order (X, then Y, then the
    /// current code), so the same input always yields exactly the same output.
    /// </summary>
    public static class ControlReorganizer
    {
        /// <summary>One ordinary control taking part in the renumbering.</summary>
        public struct Item
        {
            public Id<ControlPoint> ControlId;
            public PointF Location;
            public string Code;
        }

        /// <summary>
        /// Determine the reference "start" location the walk begins from.
        /// When the event has one or more start points their centroid is used; otherwise
        /// the centroid of the controls themselves is used as a fallback.
        /// </summary>
        /// <param name="startLocations">Locations of the start control points (may be empty).</param>
        /// <param name="items">The controls being renumbered, used only for the fallback.</param>
        /// <param name="usedStartPoint">True when real start points were found.</param>
        public static PointF ComputeStartLocation(IList<PointF> startLocations, IList<Item> items, out bool usedStartPoint)
        {
            if (startLocations != null && startLocations.Count > 0) {
                usedStartPoint = true;
                return Centroid(startLocations);
            }

            usedStartPoint = false;
            if (items == null || items.Count == 0)
                return new PointF(0, 0);

            List<PointF> controlLocations = new List<PointF>(items.Count);
            for (int i = 0; i < items.Count; ++i)
                controlLocations.Add(items[i].Location);
            return Centroid(controlLocations);
        }

        /// <summary>
        /// Compute the new visiting order. The control returned first receives the lowest
        /// code, the second the next lowest, and so on.
        /// </summary>
        public static List<Id<ControlPoint>> ComputeOrder(PointF startLocation, IList<Item> items)
        {
            List<Id<ControlPoint>> order = new List<Id<ControlPoint>>();
            if (items == null || items.Count == 0)
                return order;

            int count = items.Count;
            bool[] used = new bool[count];

            // Step 1: the control closest to the start opens the sequence.
            int current = -1;
            for (int i = 0; i < count; ++i) {
                if (current < 0 || Better(items[i], items[current], startLocation))
                    current = i;
            }

            // Step 2: repeatedly jump to the closest control not yet numbered.
            while (current >= 0) {
                used[current] = true;
                order.Add(items[current].ControlId);

                PointF from = items[current].Location;
                int next = -1;
                for (int i = 0; i < count; ++i) {
                    if (used[i])
                        continue;
                    if (next < 0 || Better(items[i], items[next], from))
                        next = i;
                }
                current = next;
            }

            return order;
        }

        /// <summary>
        /// Pair each control with the code it should receive. The supplied codes are handed
        /// out in order, which makes the renumbering a pure permutation of the codes already
        /// in use -- no code can be lost, duplicated or invented.
        /// </summary>
        public static List<KeyValuePair<Id<ControlPoint>, string>> BuildAssignments(
            List<Id<ControlPoint>> order, List<string> sortedCodes)
        {
            List<KeyValuePair<Id<ControlPoint>, string>> assignments =
                new List<KeyValuePair<Id<ControlPoint>, string>>();

            if (order == null || sortedCodes == null)
                return assignments;

            Debug.Assert(order.Count == sortedCodes.Count);
            int shared = Math.Min(order.Count, sortedCodes.Count);
            for (int i = 0; i < shared; ++i)
                assignments.Add(new KeyValuePair<Id<ControlPoint>, string>(order[i], sortedCodes[i]));

            return assignments;
        }

        // Is the candidate a better next pick than the incumbent, seen from "from"?
        // Distance first, then a fixed geometric tie-break for a unique answer.
        static bool Better(Item candidate, Item incumbent, PointF from)
        {
            double candidateDistance = SquaredDistance(candidate.Location, from);
            double incumbentDistance = SquaredDistance(incumbent.Location, from);
            if (candidateDistance < incumbentDistance)
                return true;
            if (candidateDistance > incumbentDistance)
                return false;

            if (candidate.Location.X < incumbent.Location.X)
                return true;
            if (candidate.Location.X > incumbent.Location.X)
                return false;
            if (candidate.Location.Y < incumbent.Location.Y)
                return true;
            if (candidate.Location.Y > incumbent.Location.Y)
                return false;

            // Two controls stacked on exactly the same spot: order by current code.
            return Util.CompareCodes(candidate.Code, incumbent.Code) < 0;
        }

        static double SquaredDistance(PointF a, PointF b)
        {
            double dx = (double) a.X - (double) b.X;
            double dy = (double) a.Y - (double) b.Y;
            return dx * dx + dy * dy;
        }

        static PointF Centroid(IList<PointF> points)
        {
            double sumX = 0, sumY = 0;
            for (int i = 0; i < points.Count; ++i) {
                sumX += points[i].X;
                sumY += points[i].Y;
            }
            return new PointF((float) (sumX / points.Count), (float) (sumY / points.Count));
        }
    }
}
