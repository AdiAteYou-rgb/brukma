using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// Runtime Bridson's 2D Poisson Disk Sampling for organic, non-clumping placement
    /// of desert trees, boulders, and scrub/fern clusters along each streamed road chunk.
    /// </summary>
    public static class RuntimePoissonDiskSampler
    {
        public static List<Vector2> Sample(
            Rect bounds,
            float minRadius,
            int maxAttemptsPerPoint,
            System.Random rng,
            Func<Vector2, bool> isAllowed = null)
        {
            var result = new List<Vector2>();
            if (minRadius <= 0.001f || bounds.width <= 0f || bounds.height <= 0f)
            {
                return result;
            }

            float cellSize = minRadius / Mathf.Sqrt(2f);
            int gridW = Mathf.Max(1, Mathf.CeilToInt(bounds.width / cellSize));
            int gridH = Mathf.Max(1, Mathf.CeilToInt(bounds.height / cellSize));
            int[,] grid = new int[gridW, gridH];
            for (int x = 0; x < gridW; x++)
            {
                for (int y = 0; y < gridH; y++)
                {
                    grid[x, y] = -1;
                }
            }

            var active = new List<Vector2>(64);
            var allAccepted = new List<Vector2>(64);

            Vector2 first = new Vector2(
                bounds.xMin + (float)rng.NextDouble() * bounds.width,
                bounds.yMin + (float)rng.NextDouble() * bounds.height);

            allAccepted.Add(first);
            active.Add(first);
            InsertGrid(grid, first, bounds, cellSize, 0);

            if (isAllowed == null || isAllowed(first))
            {
                result.Add(first);
            }

            float minRadSq = minRadius * minRadius;

            while (active.Count > 0)
            {
                int idx = rng.Next(active.Count);
                Vector2 center = active[idx];
                bool found = false;

                for (int a = 0; a < maxAttemptsPerPoint; a++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float radius = minRadius * (1f + (float)rng.NextDouble());
                    Vector2 candidate = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

                    if (!bounds.Contains(candidate))
                    {
                        continue;
                    }

                    int gx = Mathf.Clamp((int)((candidate.x - bounds.xMin) / cellSize), 0, gridW - 1);
                    int gy = Mathf.Clamp((int)((candidate.y - bounds.yMin) / cellSize), 0, gridH - 1);

                    bool tooClose = false;
                    int x0 = Mathf.Max(0, gx - 2);
                    int x1 = Mathf.Min(gridW - 1, gx + 2);
                    int y0 = Mathf.Max(0, gy - 2);
                    int y1 = Mathf.Min(gridH - 1, gy + 2);

                    for (int nx = x0; nx <= x1 && !tooClose; nx++)
                    {
                        for (int ny = y0; ny <= y1; ny++)
                        {
                            int pi = grid[nx, ny];
                            if (pi >= 0)
                            {
                                Vector2 delta = allAccepted[pi] - candidate;
                                if (delta.sqrMagnitude < minRadSq)
                                {
                                    tooClose = true;
                                    break;
                                }
                            }
                        }
                    }

                    if (tooClose)
                    {
                        continue;
                    }

                    int newIndex = allAccepted.Count;
                    allAccepted.Add(candidate);
                    grid[gx, gy] = newIndex;
                    active.Add(candidate);

                    if (isAllowed == null || isAllowed(candidate))
                    {
                        result.Add(candidate);
                    }

                    found = true;
                    break;
                }

                if (!found)
                {
                    active.RemoveAt(idx);
                }
            }

            return result;
        }

        private static void InsertGrid(int[,] grid, Vector2 pt, Rect bounds, float cellSize, int index)
        {
            int gx = Mathf.Clamp((int)((pt.x - bounds.xMin) / cellSize), 0, grid.GetLength(0) - 1);
            int gy = Mathf.Clamp((int)((pt.y - bounds.yMin) / cellSize), 0, grid.GetLength(1) - 1);
            grid[gx, gy] = index;
        }
    }
}
