using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A fixed-capacity excavation history. Repeated cells don't consume extra slots.</summary>
public sealed class RecentDugCells
{
    private readonly Vector2Int[] order;
    private readonly HashSet<Vector2Int> cells;
    private int oldest;

    public int Count => cells.Count;
    public int Capacity => order.Length;

    public RecentDugCells(int capacity)
    {
        if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
        order = new Vector2Int[capacity];
        cells = new HashSet<Vector2Int>(capacity);
    }

    public bool Contains(Vector2Int cell) => cells.Contains(cell);

    public void Remember(Vector2Int cell)
    {
        if (cells.Contains(cell)) return;
        if (cells.Count == order.Length)
        {
            cells.Remove(order[oldest]);
            order[oldest] = cell;
            oldest = (oldest + 1) % order.Length;
        }
        else order[(oldest + cells.Count) % order.Length] = cell;
        // Evict before adding, so the hash table never grows beyond its reserved capacity.
        cells.Add(cell);
    }
}
