using System;
using System.Collections.Generic;
using System.Linq;

namespace Battleship.Model;

/// <summary>Один корабль: из каких клеток состоит, куда в него попали, потоплен ли.</summary>
public class Ship
{
    private readonly HashSet<Coord> _hits = new();

    public Ship(IEnumerable<Coord> cells)
    {
        Cells = cells.ToList();
        if (Cells.Count == 0) throw new ArgumentException("У корабля должна быть хотя бы одна клетка");
    }

    public IReadOnlyList<Coord> Cells { get; }

    public int Length => Cells.Count;

    public int HitCount => _hits.Count;

    /// <summary>Корабль потоплен, когда попали во все его клетки.</summary>
    public bool IsSunk => _hits.Count == Cells.Count;

    public bool Contains(Coord c) => Cells.Contains(c);

    /// <summary>Записать попадание. Вызывает поле (Board).</summary>
    internal void RegisterHit(Coord c)
    {
        if (!Contains(c)) throw new ArgumentException("Эта клетка не принадлежит кораблю");
        _hits.Add(c);
    }
}
