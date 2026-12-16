namespace Battleship.Model;

/// <summary>
/// Партия между двумя игроками. Только соединяет их события друг с другом:
/// выстрел одного — это «по вам стреляют» для другого, ответ одного — ответ на выстрел другого и т.д.
/// Какого вида игроки (человек, сеть, бот), Match не проверяет.
/// </summary>
public class Match
{
    public Match(Player a, Player b)
    {
        A = a;
        B = b;
        Connect(a, b);
        Connect(b, a);
    }

    public Player A { get; }
    public Player B { get; }

    private static void Connect(Player from, Player to)
    {
        from.ShotFired += to.ReceiveShot;
        from.ShotAnswered += to.ReceiveAnswer;
        from.BecameReady += to.OpponentReady;
    }

    /// <summary>Начать партию (когда все связи уже установлены).</summary>
    public void Start()
    {
        A.Begin();
        B.Begin();
    }

    public void Stop()
    {
        A.Stop();
        B.Stop();
    }
}
