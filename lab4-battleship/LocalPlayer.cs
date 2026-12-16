using System;

namespace Battleship.Model;

/// <summary>
/// Человек, который сидит у этого окна. Окно вызывает Fire и Ready (по щелчкам),
/// а правила проверяет его Game.
/// </summary>
public class LocalPlayer : Player
{
    public LocalPlayer(string name, Game game) : base(name)
    {
        Game = game;
    }

    public Game Game { get; }

    /// <summary>Выстрел по щелчку. Нарушение правил → RuleException (окно его покажет).</summary>
    public void Fire(int x, int y)
    {
        Game.Fire(x, y);                  // сначала правила
        RaiseShotFired(new Coord(x, y));  // потом отправляем выстрел сопернику
    }

    /// <summary>Кнопка «Готов».</summary>
    public void Ready()
    {
        Game.Ready();
        RaiseBecameReady();
    }

    public override void ReceiveShot(Coord shot)
    {
        ShotResult result = Game.ReceiveShot(shot.X, shot.Y);
        RaiseShotAnswered(result);
    }

    public override void ReceiveAnswer(ShotResult result) => Game.ApplyResult(result);

    public override void OpponentReady() => Game.OpponentReady();
}
