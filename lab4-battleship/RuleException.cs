using System;

namespace Battleship.Model;

/// <summary>
/// Нарушение правил игры: выстрел не в свою очередь, повторный выстрел, корабль на чужом корабле и т.д.
/// Модель бросает это исключение, а окно ловит его и показывает текст пользователю.
/// </summary>
public class RuleException : Exception
{
    public RuleException(string message) : base(message) { }
}
