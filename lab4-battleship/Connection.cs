using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Battleship.Desktop;

/// <summary>
/// Соединение между двумя компьютерами (TCP). Один создаёт игру (HostAsync), другой подключается (ConnectAsync).
/// Сообщение — одна строка JSON. Чтение и отправка идут в фоновых потоках, а события
/// приходят уже в потоке окна (для этого окно передаёт функцию post), поэтому окно не зависает
/// и подписчикам не нужно думать про потоки.
/// Ничего не знает про правила игры.
/// </summary>
public class Connection
{
    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly StreamReader _reader;
    private readonly Action<Action> _post;
    private readonly BlockingCollection<string> _outgoing = new();
    private int _lostRaised;
    private volatile bool _closedByUser;

    /// <summary>Пришло сообщение (в потоке окна).</summary>
    public event Action<NetMessage>? MessageReceived;

    /// <summary>Связь оборвалась (в потоке окна). Не вызывается, если соединение закрыл сам пользователь.</summary>
    public event Action<string>? Disconnected;

    private Connection(TcpClient tcp, Action<Action> post)
    {
        _tcp = tcp;
        _post = post;
        _tcp.NoDelay = true;
        _tcp.SendTimeout = 5000;
        _stream = tcp.GetStream();
        _reader = new StreamReader(_stream, new UTF8Encoding(false));
    }

    /// <summary>Создать игру: открыть порт и ждать, пока подключится соперник.</summary>
    public static async Task<Connection> HostAsync(int port, Action<Action> post, CancellationToken cancel)
    {
        var listener = new TcpListener(IPAddress.Any, port);
        listener.Start(); // SocketException, если порт занят
        try
        {
            TcpClient tcp = await listener.AcceptTcpClientAsync(cancel);
            return new Connection(tcp, post);
        }
        finally
        {
            listener.Stop(); // нужен только один соперник
        }
    }

    /// <summary>Подключиться к созданной игре. TimeoutException, если сервер не ответил за 5 секунд.</summary>
    public static async Task<Connection> ConnectAsync(string host, int port, Action<Action> post)
    {
        var tcp = new TcpClient();
        try
        {
            await tcp.ConnectAsync(host, port).WaitAsync(TimeSpan.FromSeconds(5));
            return new Connection(tcp, post);
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    /// <summary>Запустить чтение и отправку. Вызывать, когда подписчики уже готовы.</summary>
    public void Start()
    {
        new Thread(ReadLoop) { IsBackground = true }.Start();
        new Thread(WriteLoop) { IsBackground = true }.Start();
    }

    /// <summary>Отправить сообщение (кладёт в очередь, окно не ждёт сеть).</summary>
    public void Send(NetMessage message)
    {
        try
        {
            _outgoing.Add(message.ToJson() + "\n");
        }
        catch (InvalidOperationException)
        {
            // Уже закрыто.
        }
    }

    private void ReadLoop()
    {
        try
        {
            string? line;
            while ((line = _reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                NetMessage message;
                try
                {
                    message = NetMessage.FromJson(line);
                }
                catch (JsonException)
                {
                    continue; // непонятную строку пропускаем
                }

                // В поток окна по одному, в том же порядке, в каком пришли.
                _post(() => MessageReceived?.Invoke(message));
            }
        }
        catch (IOException) { }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }

        OnConnectionLost();
    }

    private void WriteLoop()
    {
        try
        {
            foreach (string line in _outgoing.GetConsumingEnumerable())
            {
                byte[] bytes = Encoding.UTF8.GetBytes(line);
                _stream.Write(bytes, 0, bytes.Length);
            }
        }
        catch (IOException) { OnConnectionLost(); }
        catch (SocketException) { OnConnectionLost(); }
        catch (ObjectDisposedException) { OnConnectionLost(); }
    }

    private void OnConnectionLost()
    {
        if (_closedByUser) return;
        if (Interlocked.Exchange(ref _lostRaised, 1) == 1) return;

        CloseSocket();
        _post(() => Disconnected?.Invoke("Соединение с соперником потеряно."));
    }

    /// <summary>Закрыть соединение (сам пользователь вышел).</summary>
    public void Close()
    {
        _closedByUser = true;
        _outgoing.CompleteAdding();
        CloseSocket();
    }

    private void CloseSocket()
    {
        try { _tcp.Client.Shutdown(SocketShutdown.Both); } catch (SocketException) { } catch (ObjectDisposedException) { }
        try { _tcp.Close(); } catch (SocketException) { }
    }
}
