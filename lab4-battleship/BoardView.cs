using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Battleship.Model;

namespace Battleship.Desktop;

/// <summary>
/// Рисует одно поле 10×10 с подписями (буквы A–J сверху, цифры 1–10 слева).
/// Только показывает то, что лежит в Board, и сообщает окну о щелчках и наведении мыши.
/// Правил здесь нет.
/// </summary>
public class BoardView : Control
{
    public const double CellSize = 34;
    public const double LabelMargin = 26;

    private static readonly IBrush WaterBrush = new SolidColorBrush(Color.Parse("#EAF1FB"));
    private static readonly IBrush ShipBrush = new SolidColorBrush(Color.Parse("#3B4A6B"));
    private static readonly IBrush HitBrush = new SolidColorBrush(Color.Parse("#E53935"));
    private static readonly IBrush HitBackBrush = new SolidColorBrush(Color.Parse("#FADBD8"));
    private static readonly IBrush MissBrush = new SolidColorBrush(Color.Parse("#8A93AB"));
    private static readonly IBrush LabelBrush = new SolidColorBrush(Color.Parse("#6B7490"));
    private static readonly IBrush HoverBrush = new SolidColorBrush(Color.Parse("#334F6EF7"));
    private static readonly IBrush GoodPreviewBrush = new SolidColorBrush(Color.Parse("#8843A047"));
    private static readonly IBrush BadPreviewBrush = new SolidColorBrush(Color.Parse("#88E53935"));
    private static readonly Pen GridPen = new(new SolidColorBrush(Color.Parse("#B9C6DE")), 1);
    private static readonly Pen HitPen = new(HitBrush, 3);
    private static readonly Typeface LabelFont = new(FontFamily.Default);

    private Board? _board;
    private bool _showShips;
    private bool _hoverEnabled;
    private IReadOnlyList<Coord>? _previewCells;
    private bool _previewValid;
    private int _hoverX = -1, _hoverY = -1;

    /// <summary>Какое поле показываем.</summary>
    public Board? Board
    {
        get => _board;
        set { _board = value; InvalidateVisual(); }
    }

    /// <summary>Показывать ли корабли (на своём поле да, на поле соперника нет).</summary>
    public bool ShowShips
    {
        get => _showShips;
        set { _showShips = value; InvalidateVisual(); }
    }

    /// <summary>Подсвечивать клетку под мышью.</summary>
    public bool HoverEnabled
    {
        get => _hoverEnabled;
        set { _hoverEnabled = value; InvalidateVisual(); }
    }

    /// <summary>Клетки корабля, который собираемся поставить (при ручной расстановке).</summary>
    public IReadOnlyList<Coord>? PreviewCells
    {
        get => _previewCells;
        set { _previewCells = value; InvalidateVisual(); }
    }

    /// <summary>Можно ли поставить корабль сюда: зелёная подсветка или красная.</summary>
    public bool PreviewValid
    {
        get => _previewValid;
        set { _previewValid = value; InvalidateVisual(); }
    }

    /// <summary>Щелчок левой кнопкой по клетке (x, y).</summary>
    public event Action<int, int>? CellClicked;

    /// <summary>Мышь над клеткой (x, y); (-1, -1), если мышь ушла с поля.</summary>
    public event Action<int, int>? CellHovered;

    /// <summary>Щелчок правой кнопкой (в окне это «повернуть корабль»).</summary>
    public event Action? RightClicked;

    protected override Size MeasureOverride(Size availableSize)
    {
        double side = LabelMargin + Board.Size * CellSize;
        return new Size(side, side);
    }

    public override void Render(DrawingContext context)
    {
        double side = LabelMargin + Board.Size * CellSize;

        // Прозрачная заливка на весь размер: так мышь ловится в любой точке.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, side, side));

        // Вода
        var grid = new Rect(LabelMargin, LabelMargin, Board.Size * CellSize, Board.Size * CellSize);
        context.DrawRectangle(WaterBrush, null, grid);

        // Подписи
        for (int i = 0; i < Board.Size; i++)
        {
            DrawCentered(context, "ABCDEFGHIJ"[i].ToString(),
                new Rect(LabelMargin + i * CellSize, 0, CellSize, LabelMargin));
            DrawCentered(context, (i + 1).ToString(),
                new Rect(0, LabelMargin + i * CellSize, LabelMargin, CellSize));
        }

        // Клетки
        if (_board != null)
        {
            for (int x = 0; x < Board.Size; x++)
            {
                for (int y = 0; y < Board.Size; y++)
                    DrawCell(context, _board[x, y], CellRect(x, y));
            }
        }

        // Подсветка клетки под мышью
        if (_hoverEnabled && _hoverX >= 0)
            context.DrawRectangle(HoverBrush, null, CellRect(_hoverX, _hoverY));

        // Предпросмотр корабля при расстановке
        if (_previewCells != null)
        {
            IBrush brush = _previewValid ? GoodPreviewBrush : BadPreviewBrush;
            foreach (Coord c in _previewCells)
            {
                if (Board.InBounds(c.X, c.Y))
                    context.DrawRectangle(brush, null, Inset(CellRect(c.X, c.Y), 1), 4, 4);
            }
        }

        // Линии сетки
        for (int i = 0; i <= Board.Size; i++)
        {
            double p = LabelMargin + i * CellSize;
            context.DrawLine(GridPen, new Point(p, LabelMargin), new Point(p, LabelMargin + Board.Size * CellSize));
            context.DrawLine(GridPen, new Point(LabelMargin, p), new Point(LabelMargin + Board.Size * CellSize, p));
        }
    }

    private void DrawCell(DrawingContext context, Cell cell, Rect rect)
    {
        switch (cell)
        {
            case Cell.Ship:
                if (_showShips)
                    context.DrawRectangle(ShipBrush, null, Inset(rect, 2), 5, 5);
                break;

            case Cell.Miss:
                context.DrawEllipse(MissBrush, null, rect.Center, 4, 4);
                break;

            case Cell.Hit:
                context.DrawRectangle(_showShips ? ShipBrush : HitBackBrush, null, Inset(rect, 2), 5, 5);
                Rect cross = Inset(rect, 9);
                context.DrawLine(HitPen, cross.TopLeft, cross.BottomRight);
                context.DrawLine(HitPen, cross.TopRight, cross.BottomLeft);
                break;
        }
    }

    private static Rect CellRect(int x, int y) =>
        new(LabelMargin + x * CellSize, LabelMargin + y * CellSize, CellSize, CellSize);

    private static Rect Inset(Rect rect, double d) =>
        new(rect.X + d, rect.Y + d, rect.Width - 2 * d, rect.Height - 2 * d);

    private static void DrawCentered(DrawingContext context, string text, Rect area)
    {
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            LabelFont, 13, LabelBrush);
        var origin = new Point(area.X + (area.Width - formatted.Width) / 2,
                               area.Y + (area.Height - formatted.Height) / 2);
        context.DrawText(formatted, origin);
    }

    // ---------- мышь ----------

    private static bool TryCell(Point p, out int x, out int y)
    {
        x = (int)Math.Floor((p.X - LabelMargin) / CellSize);
        y = (int)Math.Floor((p.Y - LabelMargin) / CellSize);
        return Board.InBounds(x, y);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        PointerPoint point = e.GetCurrentPoint(this);

        if (point.Properties.IsRightButtonPressed)
        {
            RightClicked?.Invoke();
            return;
        }

        if (point.Properties.IsLeftButtonPressed && TryCell(point.Position, out int x, out int y))
            CellClicked?.Invoke(x, y);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (TryCell(e.GetPosition(this), out int x, out int y))
        {
            if (x == _hoverX && y == _hoverY) return;
            _hoverX = x;
            _hoverY = y;
        }
        else
        {
            if (_hoverX == -1) return;
            _hoverX = _hoverY = -1;
        }

        CellHovered?.Invoke(_hoverX, _hoverY);
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hoverX = _hoverY = -1;
        CellHovered?.Invoke(-1, -1);
        InvalidateVisual();
    }
}
