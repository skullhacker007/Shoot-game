using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fast, zero-allocation XZ spatial hash grid for O(1) zombie neighborhood separation queries.
/// Rebuilt once per frame from active zombie transforms by ZombieSpawner.
/// </summary>
public sealed class ZombieSpatialGrid
{
    private readonly float cellSize;
    private readonly float invCellSize;
    private readonly Dictionary<long, List<ZombieAI>> cells = new Dictionary<long, List<ZombieAI>>(128);
    private readonly List<List<ZombieAI>> bucketPool = new List<List<ZombieAI>>(128);
    private int usedBuckets;

    public ZombieSpatialGrid(float cellSize = 3.5f)
    {
        this.cellSize = Mathf.Max(1f, cellSize);
        this.invCellSize = 1f / this.cellSize;
    }

    public void Clear()
    {
        for (int i = 0; i < usedBuckets; i++)
        {
            bucketPool[i].Clear();
        }
        cells.Clear();
        usedBuckets = 0;
    }

    public void Add(ZombieAI zombie, Vector3 position)
    {
        if (zombie == null)
        {
            return;
        }

        long key = HashCell(ToCell(position.x), ToCell(position.z));
        if (!cells.TryGetValue(key, out List<ZombieAI> bucket))
        {
            if (usedBuckets < bucketPool.Count)
            {
                bucket = bucketPool[usedBuckets];
            }
            else
            {
                bucket = new List<ZombieAI>(8);
                bucketPool.Add(bucket);
            }
            usedBuckets++;
            cells[key] = bucket;
        }

        bucket.Add(zombie);
    }

    public Vector3 ComputeSeparation(ZombieAI self, Vector3 myPos, float radius)
    {
        Vector3 push = Vector3.zero;
        float radiusSq = radius * radius;
        int cellRadius = Mathf.Max(1, Mathf.CeilToInt(radius * invCellSize));
        int cx = ToCell(myPos.x);
        int cz = ToCell(myPos.z);

        for (int dz = -cellRadius; dz <= cellRadius; dz++)
        {
            for (int dx = -cellRadius; dx <= cellRadius; dx++)
            {
                long key = HashCell(cx + dx, cz + dz);
                if (!cells.TryGetValue(key, out List<ZombieAI> bucket))
                {
                    continue;
                }

                for (int i = 0; i < bucket.Count; i++)
                {
                    ZombieAI other = bucket[i];
                    if (other == null || other == self || !other.IsAlive)
                    {
                        continue;
                    }

                    Vector3 diff = myPos - other.CachedPosition;
                    diff.y = 0f;
                    float sq = diff.sqrMagnitude;
                    if (sq > 0.0001f && sq < radiusSq)
                    {
                        float dist = Mathf.Sqrt(sq);
                        push += (diff / dist) * (1f - dist / radius);
                    }
                }
            }
        }

        return push;
    }

    private int ToCell(float coord) => Mathf.FloorToInt(coord * invCellSize);

    private static long HashCell(int cx, int cz)
    {
        return ((long)cx << 32) ^ (uint)cz;
    }
}
