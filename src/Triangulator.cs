using System.Collections.Generic;

namespace ChartroomAtSea
{
    /// <summary>Ear-clipping triangulation of a simple polygon ring given as flat (x, y) pairs.</summary>
    internal static class Triangulator
    {
        /// <summary>Triangle indices into the ring's points, wound counter-clockwise.</summary>
        public static int[] Triangulate(float[] ring)
        {
            int n = ring.Length / 2;
            if (n < 3) return new int[0];
            var indices = new List<int>(n);
            bool counterClockwise = SignedArea(ring) > 0;
            for (int k = 0; k < n; k++)
            {
                int i = counterClockwise ? k : n - 1 - k;
                // Outlines repeat points (often the closing one); a repeat is not a corner.
                if (indices.Count > 0 && SamePoint(ring, i, indices[indices.Count - 1])) continue;
                indices.Add(i);
            }
            while (indices.Count > 1 && SamePoint(ring, indices[0], indices[indices.Count - 1])) indices.RemoveAt(indices.Count - 1);
            if (indices.Count < 3) return new int[0];

            var triangles = new List<int>((n - 2) * 3);
            int guard = n * n;
            while (indices.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int i = 0; i < indices.Count; i++)
                {
                    int a = indices[(i + indices.Count - 1) % indices.Count], b = indices[i], c = indices[(i + 1) % indices.Count];
                    if (!IsEar(ring, indices, a, b, c)) continue;
                    triangles.Add(a); triangles.Add(b); triangles.Add(c);
                    indices.RemoveAt(i);
                    clipped = true;
                    break;
                }
                // No ear left means a straight or self-touching run: drop its flattest corner and carry on.
                if (!clipped) indices.RemoveAt(FlattestCorner(ring, indices));
            }
            if (indices.Count == 3) { triangles.Add(indices[0]); triangles.Add(indices[1]); triangles.Add(indices[2]); }
            return triangles.ToArray();
        }

        public static double SignedArea(float[] ring)
        {
            double area = 0;
            int n = ring.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
                area += (double)ring[j * 2] * ring[i * 2 + 1] - (double)ring[i * 2] * ring[j * 2 + 1];
            return area / 2;
        }

        public static bool Contains(float[] ring, double x, double y)
        {
            bool inside = false;
            int n = ring.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = ring[i * 2], yi = ring[i * 2 + 1], xj = ring[j * 2], yj = ring[j * 2 + 1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        private static bool IsEar(float[] ring, List<int> indices, int a, int b, int c)
        {
            double ax = ring[a * 2], ay = ring[a * 2 + 1], bx = ring[b * 2], by = ring[b * 2 + 1], cx = ring[c * 2], cy = ring[c * 2 + 1];
            if ((bx - ax) * (cy - ay) - (by - ay) * (cx - ax) <= 0) return false; // reflex or flat corner
            foreach (int p in indices)
            {
                // An outline can pinch, meeting itself at a shared point; that point never blocks an ear.
                if (SamePoint(ring, p, a) || SamePoint(ring, p, b) || SamePoint(ring, p, c)) continue;
                double px = ring[p * 2], py = ring[p * 2 + 1];
                if (Side(ax, ay, bx, by, px, py) >= 0 && Side(bx, by, cx, cy, px, py) >= 0 && Side(cx, cy, ax, ay, px, py) >= 0)
                    return false;
            }
            return true;
        }

        private static bool SamePoint(float[] ring, int a, int b) => ring[a * 2] == ring[b * 2] && ring[a * 2 + 1] == ring[b * 2 + 1];

        private static int FlattestCorner(float[] ring, List<int> indices)
        {
            int best = 0;
            double bestTurn = double.MaxValue;
            for (int i = 0; i < indices.Count; i++)
            {
                int a = indices[(i + indices.Count - 1) % indices.Count], b = indices[i], c = indices[(i + 1) % indices.Count];
                double turn = System.Math.Abs(Side(ring[a * 2], ring[a * 2 + 1], ring[b * 2], ring[b * 2 + 1], ring[c * 2], ring[c * 2 + 1]));
                if (turn < bestTurn) { bestTurn = turn; best = i; }
            }
            return best;
        }

        private static double Side(double ax, double ay, double bx, double by, double px, double py) =>
            (bx - ax) * (py - ay) - (by - ay) * (px - ax);
    }
}
