using System;
using System.Collections.Generic;
using System.Linq;

namespace Battleship.Model;

/// <summary>
/// Поле 10×10. Знает, где стоят корабли, проверяет правила расстановки и принимает выстрелы.
/// Изменять поле можно только через Game (методы Board помечены internal).
/// Одним и тем же классом описаны и своё поле (с кораблями), и «поле соперника»,
/// на котором мы лишь отмечаем свои выстрелы (кораблей соперника мы не знаем).
/// </summary>
public class Board
{
    public const int Size = 10;

    /// <summary>Классический флот: 1×4, 2×3, 3×2, 4×1.</summary>
    public static readonly IReadOnlyList<int> Fleet = new[] { 4, 3, 3, 2, 2, 2, 1, 1, 1, 1 };

    private readonly Cell[,] _cells = new Cell[Size, Size];
    private readonly List<Ship> _ships = new();

    public IReadOnlyList<Ship> Ships => _ships;

    public Cell this[int x, int y] => _cells[x, y];

    public static bool InBounds(int x, int y) => x >= 0 && x < Size && y >= 0 && y < Size;

    /// <summary>Какие корабли (длины) ещё осталось поставить, от больших к меньшим.</summary>
    public IReadOnlyList<int> RemainingFleet
    {
        get
        {
            var left = new List<int>(Fleet);
            foreach (Ship ship in _ships) left.Remove(ship.Length);
            return left;
        }
    }

    public bool FleetComplete => _ships.Count == Fleet.Count;

    /// <summary>Все ли корабли на поле потоплены.</summary>
    public bool AllSunk => _ships.Count > 0 && _ships.All(s => s.IsSunk);

    // ---------- расстановка ----------

    /// <summary>Клетки корабля, если его поставить в (x, y) в заданном направлении.</summary>
    public static IEnumerable<Coord> CellsFor(int x, int y, int length, ShipDirection direction)
    {
        for (int i = 0; i < length; i++)
            yield return direction == ShipDirection.Horizontal ? new Coord(x + i, y) : new Coord(x, y + i);
    }

    /// <summary>
    /// Можно ли так поставить корабль: он целиком на поле и не касается других кораблей,
    /// даже углом (проверяем все 8 соседей каждой клетки).
    /// </summary>
    public bool CanPlace(int x, int y, int length, ShipDirection direction)
    {
        foreach (Coord c in CellsFor(x, y, length, direction))
        {
            if (!InBounds(c.X, c.Y)) return false;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = c.X + dx, ny = c.Y + dy;
                    if (InBounds(nx, ny) && _cells[nx, ny] == Cell.Ship) return false;
                }
            }
        }
        return true;
    }

    internal void Place(int x, int y, int length, ShipDirection direction)
    {
        if (!RemainingFleet.Contains(length))
            throw new RuleException($"Кораблей длиной {length} больше ставить нельзя: все уже на поле");
        if (!CanPlace(x, y, length, direction))
            throw new RuleException("Сюда нельзя: корабль выходит за поле или касается другого корабля");

        var cells = CellsFor(x, y, length, direction).ToList();
        foreach (Coord c in cells) _cells[c.X, c.Y] = Cell.Ship;
        _ships.Add(new Ship(cells));
    }

    internal void RemoveLast()
    {
        if (_ships.Count == 0) throw new RuleException("На поле нет кораблей");
        Ship last = _ships[_ships.Count - 1];
        foreach (Coord c in last.Cells) _cells[c.X, c.Y] = Cell.Empty;
        _ships.RemoveAt(_ships.Count - 1);
    }

    internal void Clear()
    {
        Array.Clear(_cells);
        _ships.Clear();
    }

    /// <summary>Автоматическая расстановка всего флота. Если зашли в тупик, начинаем заново.</summary>
    internal void PlaceRandomly(Random rng)
    {
        while (true)
        {
            Clear();
            bool ok = true;
            foreach (int length in Fleet)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 200 && !placed; attempt++)
                {
                    var direction = rng.Next(2) == 0 ? ShipDirection.Horizontal : ShipDirection.Vertical;
                    int x = rng.Next(Size), y = rng.Next(Size);
                    if (CanPlace(x, y, length, direction))
                    {
                        Place(x, y, length, direction);
                        placed = true;
                    }
                }
                if (!placed) { ok = false; break; }
            }
            if (ok) return;
        }
    }

    // ---------- выстрелы ----------

    /// <summary>
    /// Принять выстрел по СВОЕМУ полю и сказать результат: мимо, ранил или убил.
    /// Результат считает именно эта сторона: только она знает, где стоят её корабли.
    /// </summary>
    internal ShotResult Receive(int x, int y)
    {
        if (!InBounds(x, y)) throw new RuleException("Выстрел за пределы поля");

        switch (_cells[x, y])
        {
            case Cell.Miss:
            case Cell.Hit:
                throw new RuleException("В эту клетку уже стреляли");

            case Cell.Empty:
                _cells[x, y] = Cell.Miss;
                return ShotResult.Miss;

            default: // Cell.Ship
                var coord = new Coord(x, y);
                _cells[x, y] = Cell.Hit;
                Ship ship = _ships.First(s => s.Contains(coord));
                ship.RegisterHit(coord);
                if (!ship.IsSunk) return ShotResult.Hit;
                MarkAround(ship.Cells); // вокруг потопленного корабля клетки пустые: отмечаем их
                return ShotResult.Sunk;
        }
    }

    /// <summary>
    /// Записать результат СВОЕГО выстрела на поле соперника.
    /// Кораблей соперника мы не знаем, поэтому при «убил» находим потопленный корабль
    /// как цепочку соседних попаданий и отмечаем клетки вокруг него.
    /// </summary>
    internal void RecordShot(int x, int y, ShotResult result)
    {
        if (result == ShotResult.Miss)
        {
            _cells[x, y] = Cell.Miss;
            return;
        }

        _cells[x, y] = Cell.Hit;
        if (result == ShotResult.Sunk) MarkAround(CollectHits(new Coord(x, y)));
    }

    /// <summary>Пустые клетки вокруг корабля помечаем как «мимо» (там кораблей быть не может).</summary>
    private void MarkAround(IEnumerable<Coord> shipCells)
    {
        foreach (Coord c in shipCells)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = c.X + dx, ny = c.Y + dy;
                    if (InBounds(nx, ny) && _cells[nx, ny] == Cell.Empty) _cells[nx, ny] = Cell.Miss;
                }
            }
        }
    }

    /// <summary>Все попадания, связанные с клеткой (включая диагонали). Корабли не касаются, так что это один корабль.</summary>
    private List<Coord> CollectHits(Coord start)
    {
        var result = new List<Coord>();
        var seen = new HashSet<Coord> { start };
        var queue = new Queue<Coord>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            Coord c = queue.Dequeue();
            result.Add(c);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    var n = new Coord(c.X + dx, c.Y + dy);
                    if (InBounds(n.X, n.Y) && _cells[n.X, n.Y] == Cell.Hit && seen.Add(n))
                        queue.Enqueue(n);
                }
            }
        }
        return result;
    }
}
