namespace Battleship.Model;

/// <summary>Координаты клетки: X — столбец (0..9, буквы A–J), Y — строка (0..9, цифры 1–10).</summary>
public readonly record struct Coord(int X, int Y)
{
    /// <summary>Название клетки для людей, например «B5».</summary>
    public override string ToString() => $"{"ABCDEFGHIJ"[X]}{Y + 1}";
}
