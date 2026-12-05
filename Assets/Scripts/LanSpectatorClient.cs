using System;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

/// <summary>
/// Клієнтська частина режиму спостерігача. Працює у фоновому потоці:
/// під'єднується до ПК-господаря, читає повідомлення й складає їх у чергу.
/// Головний потік Unity лише забирає готові знімки — мережа не гальмує кадр.
/// </summary>
public sealed class LanSpectatorClient : MonoBehaviour
{
    public string Host = "127.0.0.1";
    public int Port = LanProtocol.DefaultPort;

    readonly ConcurrentQueue<object> _messages = new ConcurrentQueue<object>();
    Thread _thread;
    volatile bool _stop;
    volatile bool _connected;
    int _epoch;

    public bool Connected { get { return _connected; } }
    public int Epoch { get { return _epoch; } }

    void Start()
    {
        _thread = new Thread(Loop)
        {
            IsBackground = true,
            Name = "LanSpectatorReader"
        };
        _thread.Start();
    }

    public bool TryDequeue(out object message)
    {
        return _messages.TryDequeue(out message);
    }

    void Loop()
    {
        while (!_stop)
        {
            TcpClient client = null;
            try
            {
                client = new TcpClient();
                client.NoDelay = true;
                client.ReceiveBufferSize = 256 * 1024;

                var connect = client.BeginConnect(Host, Port, null, null);
                if (!connect.AsyncWaitHandle.WaitOne(2000) || !client.Connected)
                    throw new TimeoutException("немає відповіді");

                client.EndConnect(connect);
                _connected = true;
                Interlocked.Increment(ref _epoch);

                using (var stream = client.GetStream())
                {
                    while (!_stop)
                    {
                        var message = LanProtocol.ReadMessage(stream);
                        if (message == null)
                            break;
                        _messages.Enqueue(message);
                    }
                }
            }
            catch (Exception)
            {
                // Тиша: лог із фонового потоку тут недоречний. Стан показує HUD,
                // а підключення автоматично повторюється.
            }
            finally
            {
                _connected = false;
                if (client != null)
                {
                    try { client.Close(); } catch { }
                }

                if (!_stop)
                    Thread.Sleep(1200);
            }
        }
    }

    void OnDestroy()
    {
        _stop = true;
        if (_thread != null)
        {
            try { _thread.Join(300); } catch { }
            _thread = null;
        }
    }
}
