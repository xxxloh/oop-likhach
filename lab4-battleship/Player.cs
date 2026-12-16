using System;

namespace Battleship.Model;

/// <summary>
/// Участник партии (★★). Для игры неважно, кто это: человек у окна, соперник по сети или бот.
/// Все три вида общаются одинаково — тремя событиями «наружу» и тремя вызовами «внутрь»:
///
///   наружу (события):  ShotFired — «я стреляю в клетку»;
///                      ShotAnswered — «вот мой ответ на ваш выстрел»;
///                      BecameReady — «я расставил корабли».
///   внутрь (методы):   ReceiveShot — «по вам стреляют»;
///                      ReceiveAnswer — «вот ответ на ваш выстрел»;
///                      OpponentReady — «соперник расставил корабли».
///
/// Match соединяет двух игроков этими событиями и не проверяет, какого они вида.
/// </summary>
public abstract class Player
{
    protected Player(string name)
    {
        Name = name;
    }

    public string Name { get; protected set; }

    public event Action<Coord>? ShotFired;
    public event Action<ShotResult>? ShotAnswered;
    public event Action? BecameReady;

    /// <summary>По этому игроку выстрелил соперник.</summary>
    public abstract void ReceiveShot(Coord shot);

    /// <summary>Соперник ответил на выстрел этого игрока.</summary>
    public abstract void ReceiveAnswer(ShotResult result);

    /// <summary>Соперник закончил расстановку.</summary>
    public abstract void OpponentReady();

    /// <summary>Партия началась (связи между игроками уже установлены).</summary>
    public virtual void Begin() { }

    /// <summary>Партия закончилась или отменена: освободить ресурсы.</summary>
    public virtual void Stop() { }

    protected void RaiseShotFired(Coord shot) => ShotFired?.Invoke(shot);

    protected void RaiseShotAnswered(ShotResult result) => ShotAnswered?.Invoke(result);

    protected void RaiseBecameReady() => BecameReady?.Invoke();
}
