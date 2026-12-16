using System;
using System.Text.Json;
using Battleship.Model;

namespace Battleship.Desktop;

/// <summary>Виды сообщений между двумя компьютерами (поле Type).</summary>
public static class NetTypes
{
    public const string Hello = "hello";     // знакомство: имя игрока
    public const string Ready = "ready";     // «я расставил корабли»
    public const string Shot = "shot";       // выстрел: координаты X, Y
    public const string Result = "result";   // ответ на выстрел: Miss / Hit / Sunk
    public const string Restart = "restart"; // «начинаем новую партию»
    public const string Error = "error";     // нарушение правил, причина в Text
}

/// <summary>
/// Одно сообщение по сети: одна строка JSON. Корабли по сети не передаются никогда:
/// только координаты выстрела и ответ «мимо / ранил / убил».
/// </summary>
public record NetMessage(string Type, string? Name, int X, int Y, string? Result, string? Text)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static NetMessage FromJson(string line) =>
        JsonSerializer.Deserialize<NetMessage>(line, Options)
        ?? throw new JsonException("Пустое сообщение");

    public static NetMessage Hello(string name) => new(NetTypes.Hello, name, 0, 0, null, null);

    public static NetMessage Ready() => new(NetTypes.Ready, null, 0, 0, null, null);

    public static NetMessage Shot(Coord c) => new(NetTypes.Shot, null, c.X, c.Y, null, null);

    public static NetMessage Answer(ShotResult r) => new(NetTypes.Result, null, 0, 0, r.ToString(), null);

    public static NetMessage Restart() => new(NetTypes.Restart, null, 0, 0, null, null);

    public static NetMessage Error(string text) => new(NetTypes.Error, null, 0, 0, null, text);
}
