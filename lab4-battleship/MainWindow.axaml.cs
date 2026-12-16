using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Battleship.Model;

namespace Battleship.Desktop;

/// <summary>
/// Окно: стартовый экран (создать игру, подключиться, играть с компьютером) и игровой экран.
/// Правил игры здесь нет: щелчки передаются модели (LocalPlayer / Game), нарушения правил
/// приходят как RuleException, и окно просто показывает их текст.
/// </summary>
public partial class MainWindow : Window
{
    private const string Dark = "#1F2A44";
    private const string Gray = "#6B7490";
    private const string Red = "#C0392B";
    private const string Green = "#2E7D32";

    private readonly Random _rng = new();

    private Game? _game;
    private LocalPlayer? _me;
    private Player? _opponent;
    private Match? _match;

    private Connection? _connection;
    private CancellationTokenSource? _hostCts;
    private bool _isHost;
    private bool _vsBot;
    private bool _disconnected;

    private string _myName = "Игрок";
    private string _opponentName = "Соперник";
    private ShipDirection _direction = ShipDirection.Horizontal;
    private int _hoverX = -1, _hoverY = -1;
    private string _info = "";
    private string _error = "";

    public MainWindow()
    {
        InitializeComponent();

        MyBoardView.CellClicked += OnMyCellClicked;
        MyBoardView.CellHovered += OnMyCellHovered;
        MyBoardView.RightClicked += RotateShip;
        EnemyBoardView.CellClicked += OnEnemyCellClicked;

        // Клавиша R поворачивает корабль при расстановке.
        AddHandler(KeyDownEvent, Window_KeyDown, RoutingStrategies.Tunnel);
        Closed += (_, _) => Shutdown();
    }

    /// <summary>Отправить действие в поток окна (сеть вызывает это из фоновых потоков).</summary>
    private static void Post(Action action) => Dispatcher.UIThread.Post(action);

    // ===================== стартовый экран =====================

    private void ReadName()
    {
        string name = (NameBox.Text ?? "").Trim();
        _myName = name.Length == 0 ? "Игрок" : name;
    }

    private void SetStartBusy(bool busy)
    {
        HostButton.IsEnabled = !busy;
        JoinButton.IsEnabled = !busy;
        BotButton.IsEnabled = !busy;
        NameBox.IsEnabled = !busy;
        HostPortBox.IsEnabled = !busy;
        AddressBox.IsEnabled = !busy;
        JoinPortBox.IsEnabled = !busy;
    }

    private static bool TryPort(string? text, out int port) =>
        int.TryParse((text ?? "").Trim(), out port) && port >= 1 && port <= 65535;

    private async void HostButton_Click(object? sender, RoutedEventArgs e)
    {
        ReadName();
        if (!TryPort(HostPortBox.Text, out int port))
        {
            StartMessage.Text = "Порт — число от 1 до 65535.";
            return;
        }

        var addresses = NetworkInfo.LocalAddresses();
        StartMessage.Text = $"Ждём соперника на порту {port}…\n" +
                            "Соперник на этом же компьютере вводит адрес 127.0.0.1.\n" +
                            "Соперник в вашей сети вводит: " +
                            (addresses.Count > 0 ? string.Join(", ", addresses) : "адрес не удалось определить");
        SetStartBusy(true);
        CancelHostButton.IsVisible = true;
        _hostCts = new CancellationTokenSource();

        try
        {
            Connection connection = await Connection.HostAsync(port, Post, _hostCts.Token);
            StartNetworkGame(connection, isHost: true);
        }
        catch (OperationCanceledException)
        {
            StartMessage.Text = "Ожидание отменено.";
        }
        catch (SocketException)
        {
            StartMessage.Text = $"Не удалось открыть порт {port}: возможно, он занят. Попробуйте другой порт.";
        }
        finally
        {
            CancelHostButton.IsVisible = false;
            SetStartBusy(false);
            _hostCts?.Dispose();
            _hostCts = null;
        }
    }

    private void CancelHostButton_Click(object? sender, RoutedEventArgs e) => _hostCts?.Cancel();

    private async void JoinButton_Click(object? sender, RoutedEventArgs e)
    {
        ReadName();
        string host = (AddressBox.Text ?? "").Trim();
        if (host.Length == 0)
        {
            StartMessage.Text = "Введите адрес соперника.";
            return;
        }
        if (!TryPort(JoinPortBox.Text, out int port))
        {
            StartMessage.Text = "Порт — число от 1 до 65535.";
            return;
        }

        SetStartBusy(true);
        StartMessage.Text = $"Подключаемся к {host}:{port}…";

        try
        {
            Connection connection = await Connection.ConnectAsync(host, port, Post);
            StartNetworkGame(connection, isHost: false);
        }
        catch (TimeoutException)
        {
            StartMessage.Text = $"{host}:{port} не отвечает. Проверьте адрес и порт.";
        }
        catch (SocketException)
        {
            StartMessage.Text = $"Не удалось подключиться к {host}:{port}. Создал ли соперник игру? Верны ли адрес и порт?";
        }
        catch (Exception ex)
        {
            StartMessage.Text = "Ошибка подключения: " + ex.Message;
        }
        finally
        {
            SetStartBusy(false);
        }
    }

    private void BotButton_Click(object? sender, RoutedEventArgs e)
    {
        ReadName();
        _vsBot = true;
        _disconnected = false;
        BeginBotMatch();
    }

    // ===================== запуск партии =====================

    private void StartNetworkGame(Connection connection, bool isHost)
    {
        _connection = connection;
        _isHost = isHost;
        _vsBot = false;
        _disconnected = false;
        _opponentName = "Соперник";
        _connection.Disconnected += OnConnectionLost;

        BeginNetworkMatch();
        _connection.Start(); // чтение начинаем, когда подписчики уже готовы
    }

    private void BeginNetworkMatch()
    {
        var net = new NetworkPlayer(_connection!, _myName, _opponentName);
        net.Updated += () => { _opponentName = net.Name; Refresh(); };
        net.RestartRequested += OnRestartRequested;
        net.Problem += text => { _error = text; Refresh(); };

        StartMatch(net, goesFirst: _isHost); // создатель игры стреляет первым
    }

    private void BeginBotMatch()
    {
        // Бот ходит с задержкой, чтобы его выстрелы были заметны.
        var bot = new BotPlayer("Компьютер", goesFirst: false,
            schedule: action => DispatcherTimer.RunOnce(action, TimeSpan.FromMilliseconds(700)),
            rng: _rng);

        StartMatch(bot, goesFirst: true); // против компьютера первым стреляет человек
    }

    /// <summary>Общая часть для любого соперника: окно не проверяет, кто он.</summary>
    private void StartMatch(Player opponent, bool goesFirst)
    {
        TearDownMatch();

        _opponent = opponent;
        _game = new Game(goesFirst);
        _me = new LocalPlayer(_myName, _game);
        _game.Changed += Refresh;
        _game.ShotResolved += OnShotResolved;

        _info = "";
        _error = "";
        _direction = ShipDirection.Horizontal;
        _hoverX = _hoverY = -1;

        _game.PlaceFleetRandomly(_rng); // флот сразу расставлен автоматически; можно переставить

        _match = new Match(_me, opponent);
        StartPanel.IsVisible = false;
        GamePanel.IsVisible = true;

        _match.Start();
        Refresh();
    }

    private void TearDownMatch()
    {
        _match?.Stop();
        _match = null;
        if (_game != null)
        {
            _game.Changed -= Refresh;
            _game.ShotResolved -= OnShotResolved;
        }
        _game = null;
        _me = null;
        _opponent = null;
    }

    private void RestartButton_Click(object? sender, RoutedEventArgs e)
    {
        if (!_vsBot && _connection != null && !_disconnected)
            _connection.Send(NetMessage.Restart());
        RestartMatch();
    }

    private void OnRestartRequested()
    {
        RestartMatch();
        _info = $"{_opponentName} начал новую партию";
        Refresh();
    }

    private void RestartMatch()
    {
        if (_vsBot) BeginBotMatch();
        else BeginNetworkMatch();
    }

    private void LeaveButton_Click(object? sender, RoutedEventArgs e) => LeaveToMenu();

    private void LeaveToMenu()
    {
        TearDownMatch();
        if (_connection != null)
        {
            _connection.Disconnected -= OnConnectionLost;
            _connection.Close();
            _connection = null;
        }
        _disconnected = false;
        GamePanel.IsVisible = false;
        StartPanel.IsVisible = true;
        StartMessage.Text = "";
    }

    private void Shutdown()
    {
        _hostCts?.Cancel();
        TearDownMatch();
        _connection?.Close();
    }

    private void OnConnectionLost(string reason)
    {
        _disconnected = true;
        _error = reason;
        Refresh();
    }

    // ===================== действия игрока =====================

    private bool Placing => _game != null && _game.State == GameState.Placing && !_game.MeReady;

    private void OnMyCellHovered(int x, int y)
    {
        _hoverX = x;
        _hoverY = y;
        Refresh();
    }

    private void OnMyCellClicked(int x, int y)
    {
        if (_game == null || !Placing) return;
        _error = "";

        IReadOnlyList<int> remaining = _game.MyBoard.RemainingFleet;
        try
        {
            if (remaining.Count == 0)
                throw new RuleException("Все корабли уже стоят. Нажмите «Готов!» или уберите последний корабль");
            _game.PlaceShip(x, y, remaining[0], _direction);
        }
        catch (RuleException ex)
        {
            _error = ex.Message;
        }
        Refresh();
    }

    private void OnEnemyCellClicked(int x, int y)
    {
        if (_me == null) return;
        _error = "";

        if (_disconnected)
        {
            _error = "Соединение потеряно: играть дальше нельзя";
            Refresh();
            return;
        }

        try
        {
            _me.Fire(x, y);
        }
        catch (RuleException ex)
        {
            _error = ex.Message; // например «Сейчас ход соперника» или «Вы уже стреляли в эту клетку»
        }
        Refresh();
    }

    private void RotateShip()
    {
        _direction = _direction == ShipDirection.Horizontal ? ShipDirection.Vertical : ShipDirection.Horizontal;
        Refresh();
    }

    private void RotateButton_Click(object? sender, RoutedEventArgs e) => RotateShip();

    private void Window_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.R && GamePanel.IsVisible && Placing)
        {
            RotateShip();
            e.Handled = true;
        }
    }

    private void AutoButton_Click(object? sender, RoutedEventArgs e) => Try(() => _game?.PlaceFleetRandomly(_rng));

    private void UndoButton_Click(object? sender, RoutedEventArgs e) => Try(() => _game?.RemoveLastShip());

    private void ReadyButton_Click(object? sender, RoutedEventArgs e) => Try(() => _me?.Ready());

    /// <summary>Выполнить действие модели; нарушение правил показываем текстом, а не падаем.</summary>
    private void Try(Action action)
    {
        _error = "";
        try
        {
            action();
        }
        catch (RuleException ex)
        {
            _error = ex.Message;
        }
        Refresh();
    }

    // ===================== показ состояния =====================

    private static string Word(ShotResult result) => result switch
    {
        ShotResult.Miss => "мимо",
        ShotResult.Hit => "ранил",
        _ => "убил"
    };

    private void OnShotResolved(bool mine, Coord shot, ShotResult result)
    {
        string who = mine ? "Вы" : _opponentName;
        _info = $"{who} стреляет в {shot}: {Word(result)}";
        _error = "";
    }

    private void Refresh()
    {
        if (_game == null || _opponent == null) return;
        Game game = _game;
        bool placing = Placing;

        MyBoardView.Board = game.MyBoard;
        MyBoardView.ShowShips = true;
        EnemyBoardView.Board = game.EnemyBoard;
        EnemyBoardView.ShowShips = false;
        EnemyBoardView.HoverEnabled = game.State == GameState.MyTurn && !game.AwaitingResult && !_disconnected;

        MyCaption.Text = $"Ваше поле ({_myName})";
        EnemyCaption.Text = $"Поле соперника ({_opponent.Name})";

        AutoButton.IsVisible = placing;
        RotateButton.IsVisible = placing;
        UndoButton.IsVisible = placing;
        ReadyButton.IsVisible = placing;
        ReadyButton.IsEnabled = game.MyBoard.FleetComplete;
        UndoButton.IsEnabled = game.MyBoard.Ships.Count > 0;
        RestartButton.IsVisible = game.State == GameState.Over && (_vsBot || !_disconnected);

        UpdatePreview(game, placing);

        // Главная строка: чей ход / победа / поражение
        string status;
        string color = Dark;
        if (_disconnected && game.State != GameState.Over)
        {
            status = "Соединение потеряно";
            color = Red;
        }
        else
        {
            switch (game.State)
            {
                case GameState.Placing:
                    status = game.MeReady
                        ? $"Ждём, пока {_opponent.Name} расставит корабли…"
                        : "Расставьте корабли";
                    break;
                case GameState.MyTurn:
                    status = game.AwaitingResult
                        ? "Выстрел сделан, ждём ответ…"
                        : "Ваш ход: стреляйте по полю справа";
                    break;
                case GameState.EnemyTurn:
                    status = $"Ход соперника ({_opponent.Name})…";
                    break;
                default:
                    status = game.IsWinner ? "Победа!" : "Поражение";
                    color = game.IsWinner ? Green : Red;
                    break;
            }
        }
        StatusText.Text = status;
        StatusText.Foreground = Brush.Parse(color);

        // Вторая строка: ошибка правил или последний выстрел
        if (_error.Length > 0)
        {
            InfoText.Text = _error;
            InfoText.Foreground = Brush.Parse(Red);
        }
        else
        {
            InfoText.Text = placing ? PlacingHint(game) : _info;
            InfoText.Foreground = Brush.Parse(Gray);
        }
    }

    private string PlacingHint(Game game)
    {
        IReadOnlyList<int> remaining = game.MyBoard.RemainingFleet;
        if (remaining.Count == 0)
            return "Все корабли стоят. Нажмите «Готов!» (или уберите последний и переставьте)";

        string direction = _direction == ShipDirection.Horizontal ? "по горизонтали" : "по вертикали";
        return $"Ставим корабль из {remaining[0]} клеток {direction}. Повернуть: R или правая кнопка мыши";
    }

    /// <summary>Подсветка корабля под мышью при ручной расстановке: зелёная, если можно, красная, если нельзя.</summary>
    private void UpdatePreview(Game game, bool placing)
    {
        IReadOnlyList<int> remaining = game.MyBoard.RemainingFleet;
        if (!placing || _hoverX < 0 || remaining.Count == 0)
        {
            MyBoardView.PreviewCells = null;
            return;
        }

        int length = remaining[0];
        MyBoardView.PreviewValid = game.MyBoard.CanPlace(_hoverX, _hoverY, length, _direction);
        MyBoardView.PreviewCells = Board.CellsFor(_hoverX, _hoverY, length, _direction).ToList();
    }
}
