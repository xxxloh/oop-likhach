using System;
using System.Text;
using Battleship.Model;

namespace Battleship.Demo;

/// <summary>
/// Доказательство, что модель работает без окна и без сети: два бота играют друг с другом в консоли.
/// Запуск: dotnet run --project Battleship.Demo
/// </summary>
internal static class Program
{
    private static void Main()
    {
        var bot1 = new BotPlayer("Бот 1", goesFirst: true);
        var bot2 = new BotPlayer("Бот 2", goesFirst: false);

        int shots = 0;
        bot1.Game.ShotResolved += (mine, shot, result) => { if (mine) shots++; };
        bot2.Game.ShotResolved += (mine, shot, result) => { if (mine) shots++; };

        var match = new Match(bot1, bot2);
        match.Start(); // боты расставляются и играют до конца

        Console.WriteLine($"Партия окончена. Всего выстрелов: {shots}");
        Console.WriteLine(bot1.Game.IsWinner ? $"Победил {bot1.Name}" : $"Победил {bot2.Name}");
        Console.WriteLine();
        Console.WriteLine($"Поле: {bot1.Name} (слева его корабли, справа что о противнике знает он)");
        Console.WriteLine(Render(bot1.Game.MyBoard, bot1.Game.EnemyBoard));
        Console.WriteLine();
        Console.WriteLine($"Поле: {bot2.Name}");
        Console.WriteLine(Render(bot2.Game.MyBoard, bot2.Game.EnemyBoard));
    }

    /// <summary>Два поля рядом: . пусто, # корабль, o мимо, X попадание.</summary>
    private static string Render(Board mine, Board enemy)
    {
        var sb = new StringBuilder();
        sb.AppendLine("   A B C D E F G H I J        A B C D E F G H I J");
        for (int y = 0; y < Board.Size; y++)
        {
            sb.Append($"{y + 1,2} ");
            for (int x = 0; x < Board.Size; x++) sb.Append(Symbol(mine[x, y])).Append(' ');
            sb.Append("    ").Append($"{y + 1,2} ");
            for (int x = 0; x < Board.Size; x++) sb.Append(Symbol(enemy[x, y])).Append(' ');
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static char Symbol(Cell cell) => cell switch
    {
        Cell.Ship => '#',
        Cell.Miss => 'o',
        Cell.Hit => 'X',
        _ => '.'
    };
}
