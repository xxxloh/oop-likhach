namespace Battleship.Model;

/// <summary>Что лежит в клетке поля.</summary>
public enum Cell
{
    Empty, // пусто (или ещё не стреляли)
    Ship,  // часть корабля (видна только на своём поле)
    Miss,  // выстрел мимо
    Hit    // попадание в корабль
}

/// <summary>Чем закончился выстрел.</summary>
public enum ShotResult
{
    Miss, // мимо
    Hit,  // ранил
    Sunk  // убил (корабль потоплен)
}

/// <summary>Этап игры.</summary>
public enum GameState
{
    Placing,   // расстановка кораблей
    MyTurn,    // мой ход
    EnemyTurn, // ход соперника
    Over       // игра окончена
}

/// <summary>Как лежит корабль при расстановке.</summary>
public enum ShipDirection
{
    Horizontal,
    Vertical
}
