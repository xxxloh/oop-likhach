using System;
using Battleship.Model;

namespace Battleship.Desktop;

/// <summary>
/// Соперник на другом компьютере (★★). Для игры он такой же Player, как человек или бот:
/// выстрелы и ответы, которые ему передаёт Match, он отправляет по сети, а то, что пришло по сети,
/// превращает в те же события. Правила считает Game на том компьютере.
/// </summary>
public class NetworkPlayer : Player
{
    private readonly Connection _connection;
    private readonly string _myName;

    public NetworkPlayer(Connection connection, string myName, string opponentName = "Соперник")
        : base(opponentName)
    {
        _connection = connection;
        _myName = myName;
        _connection.MessageReceived += OnMessage;
    }

    /// <summary>Соперник представился (поменялось имя).</summary>
    public event Action? Updated;

    /// <summary>Соперник хочет начать новую партию.</summary>
    public event Action? RestartRequested;

    /// <summary>Нарушение правил или сообщение об ошибке от соперника (текст для пользователя).</summary>
    public event Action<string>? Problem;

    public override void Begin() => _connection.Send(NetMessage.Hello(_myName));

    public override void Stop() => _connection.MessageReceived -= OnMessage;

    // Match передаёт нам то, что сделал локальный игрок: отправляем это по сети.
    public override void ReceiveShot(Coord shot) => _connection.Send(NetMessage.Shot(shot));

    public override void ReceiveAnswer(ShotResult result) => _connection.Send(NetMessage.Answer(result));

    public override void OpponentReady() => _connection.Send(NetMessage.Ready());

    // А это пришло по сети: превращаем в события, на которые подписан Match.
    private void OnMessage(NetMessage message)
    {
        try
        {
            switch (message.Type)
            {
                case NetTypes.Hello:
                    string name = (message.Name ?? "").Trim();
                    if (name.Length > 20) name = name.Substring(0, 20);
                    Name = name.Length == 0 ? "Соперник" : name;
                    Updated?.Invoke();
                    break;

                case NetTypes.Ready:
                    RaiseBecameReady();
                    break;

                case NetTypes.Shot:
                    RaiseShotFired(new Coord(message.X, message.Y));
                    break;

                case NetTypes.Result:
                    if (Enum.TryParse(message.Result, out ShotResult result) && Enum.IsDefined(result))
                        RaiseShotAnswered(result);
                    else
                        throw new RuleException("Непонятный ответ на выстрел");
                    break;

                case NetTypes.Restart:
                    RestartRequested?.Invoke();
                    break;

                case NetTypes.Error:
                    Problem?.Invoke("Соперник сообщает: " + message.Text);
                    break;
            }
        }
        catch (RuleException ex)
        {
            // Соперник нарушил правила (стрелял не в свою очередь, повторил выстрел):
            // отклоняем ход, сообщаем ему и показываем у себя. Программа не падает.
            _connection.Send(NetMessage.Error(ex.Message));
            Problem?.Invoke(ex.Message);
        }
    }
}
