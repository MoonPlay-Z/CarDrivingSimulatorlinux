using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Planificador de rutas sobre el grafo vial (A* simple sobre los
    /// nodos de carretera expuestos por TrafficManager).
    /// </summary>
    public static class BotRoute
    {
        public static List<Vector3> FindRoute(List<Vector3> points, List<int>[] links,
                                             Vector3 start, Vector3 goal, int maxNodes)
        {
            if (points == null || points.Count == 0 || maxNodes <= 0) return new List<Vector3>();
            int n = points.Count;
            int s = NearestIndex(points, start);
            int g = NearestIndex(points, goal);
            if (g < 0) return new List<Vector3>();

            float[] gScore = new float[n];
            int[] prev = new int[n];
            bool[] done = new bool[n];
            for (int i = 0; i < n; i++)
            {
                gScore[i] = float.MaxValue;
                prev[i] = -1;
            }
            gScore[s] = 0f;
            var open = new List<int>();
            open.Add(s);
            int expanded = 0;
            while (expanded < maxNodes && open.Count > 0)
            {
                int best = -1;
                float bestF = float.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    if (done[open[i]]) continue;
                    float f = gScore[open[i]] + Heuristic(points[open[i]], points[g]);
                    if (f < bestF) { bestF = f; best = open[i]; }
                }
                if (best < 0) break;
                open.Remove(best);
                done[best] = true;
                expanded++;
                if (best == g) break;
                if (links != null && links[best] != null)
                {
                    foreach (int nb in links[best])
                    {
                        if (done[nb]) continue;
                        float cost = Cost(points[best], points[nb]);
                        if (gScore[best] + cost < gScore[nb])
                        {
                            gScore[nb] = gScore[best] + cost;
                            prev[nb] = best;
                            if (!open.Contains(nb)) open.Add(nb);
                        }
                    }
                }
            }
            if (!done[g]) return new List<Vector3>();
            var route = new List<Vector3>();
            int cur = g;
            while (cur != -1)
            {
                route.Add(points[cur]);
                cur = prev[cur];
            }
            route.Reverse();
            return route;
        }

        static float Cost(Vector3 a, Vector3 b) { return Vector3.Distance(a, b); }
        static float Heuristic(Vector3 a, Vector3 b) { return Vector3.Distance(a, b); }

        static int NearestIndex(List<Vector3> points, Vector3 position)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                float d = (points[i] - position).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }
    }
}
