using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

/// <summary>
/// Серверна частина режиму спостерігача. Живе на ПК, де йде звичайна гра,
/// приймає одне TCP-з'єднання і 20 разів на секунду надсилає стан світу.
/// Ніяк не впливає на геймплей: лише читає позиції та стани.
/// </summary>
public sealed class LanHost : MonoBehaviour
{
    TcpListener _listener;
    TcpClient _client;
    NetworkStream _network;

    readonly MemoryStream _memory = new MemoryStream(64 * 1024);
    BinaryWriter _writer;
    readonly byte[] _lengthBytes = new byte[4];

    readonly List<Enemy> _enemyBuffer = new List<Enemy>(256);
    readonly LanSnapshot _snapshot = new LanSnapshot();
    readonly LanHello _hello = new LanHello();

    PlayerStats _cachedPlayer;
    FirstPersonController _cachedFps;
    PlayerCombat _cachedCombat;
    Vector3 _lastPlayerPosition;
    bool _hasLastPlayerPosition;
    int _frame;
    float _nextSend;

    public bool HasClient { get { return _client != null && _client.Connected; } }
    public int Port { get { return LanProtocol.DefaultPort; } }

    void Start()
    {
        _writer = new BinaryWriter(_memory, System.Text.Encoding.UTF8, true);
        try
        {
            _listener = new TcpListener(IPAddress.Any, LanProtocol.DefaultPort);
            _listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _listener.Start(2);
            Debug.Log("[LanHost] чекаю спостерігача на порту " + LanProtocol.DefaultPort);
        }
        catch (Exception error)
        {
            Debug.LogError("[LanHost] не вдалося відкрити порт: " + error.Message);
            _listener = null;
        }
    }

    void Update()
    {
        if (_listener == null)
            return;

        if (!HasClient)
        {
            if (!_listener.Pending())
                return;
            AcceptClient();
        }

        if (_network == null)
            return;
        if (Time.unscaledTime < _nextSend)
            return;

        _nextSend = Time.unscaledTime + LanProtocol.SnapshotInterval;
        try
        {
            SendHelloIfNeeded();
            SendSnapshot();
        }
        catch (Exception error)
        {
            Debug.LogWarning("[LanHost] з'єднання втрачено: " + error.Message);
            Disconnect();
        }
    }

    void AcceptClient()
    {
        try
        {
            Disconnect();
            _client = _listener.AcceptTcpClient();
            _client.NoDelay = true;
            _client.SendBufferSize = 256 * 1024;
            _network = _client.GetStream();
            _helloSent = false;
            Debug.Log("[LanHost] спостерігач під'єднався: " + _client.Client.RemoteEndPoint);
        }
        catch (Exception error)
        {
            Debug.LogWarning("[LanHost] не вдалося прийняти клієнта: " + error.Message);
            Disconnect();
        }
    }

    bool _helloSent;

    void SendHelloIfNeeded()
    {
        if (_helloSent)
            return;

        _hello.Version = LanProtocol.Version;
        _hello.Map = GameSession.SelectedMap;
        _hello.Character = GameSession.SelectedCharacter;
        _hello.RunDuration = GameSession.RunDuration;
        _hello.Darkness = GameSession.Darkness;

        _memory.Position = 0;
        _memory.SetLength(0);
        LanProtocol.WriteHello(_writer, _hello);
        WritePacket();
        _helloSent = true;
    }

    void SendSnapshot()
    {
        var session = GameSession.Instance;

        _snapshot.Frame = ++_frame;
        _snapshot.State = session != null ? session.State : RunState.Menu;
        _snapshot.Elapsed = session != null ? session.Elapsed : 0f;
        _snapshot.Kills = session != null ? session.Kills : 0;
        _snapshot.HasPlayer = false;
        _snapshot.Enemies.Clear();

        if (session != null)
        {
            ReadPlayer(session);
            ReadEnemies();
        }

        _memory.Position = 0;
        _memory.SetLength(0);
        LanProtocol.WriteSnapshot(_writer, _snapshot);
        WritePacket();
    }

    void ReadPlayer(GameSession session)
    {
        var player = session.Player;
        if (player == null)
        {
            _hasLastPlayerPosition = false;
            return;
        }

        if (_cachedPlayer != player)
        {
            _cachedPlayer = player;
            _cachedFps = player.GetComponent<FirstPersonController>();
            _cachedCombat = player.GetComponent<PlayerCombat>();
            _hasLastPlayerPosition = false;
        }

        Vector3 position = player.transform.position;
        var flags = LanPlayerFlags.None;
        if (_hasLastPlayerPosition)
        {
            float dx = position.x - _lastPlayerPosition.x;
            float dz = position.z - _lastPlayerPosition.z;
            if (dx * dx + dz * dz > 0.0009f)
                flags |= LanPlayerFlags.Moving;
        }
        _lastPlayerPosition = position;
        _hasLastPlayerPosition = true;

        if (_cachedCombat != null && _cachedCombat.IsFiring)
            flags |= LanPlayerFlags.Firing;
        if (_cachedFps != null && _cachedFps.IsRolling)
            flags |= LanPlayerFlags.Rolling;
        if (player.IsPhased)
            flags |= LanPlayerFlags.Phased;

        _snapshot.HasPlayer = true;
        _snapshot.Player = new LanPlayerState
        {
            Id = LanIdentity.Of(player.gameObject),
            Position = position,
            Yaw = player.transform.eulerAngles.y,
            Pitch = _cachedFps != null ? _cachedFps.Pitch : 0f,
            Health01 = player.Hp01,
            Level = player.Level,
            Flags = flags
        };
    }

    void ReadEnemies()
    {
        Enemy.CopyAll(_enemyBuffer);
        for (int i = 0; i < _enemyBuffer.Count; i++)
        {
            var enemy = _enemyBuffer[i];
            if (enemy == null || !enemy.isActiveAndEnabled)
                continue;

            _snapshot.Enemies.Add(new LanEnemyState
            {
                Id = LanIdentity.Of(enemy.gameObject),
                Kind = enemy.Kind,
                Tier = enemy.Tier,
                Skeleton = enemy.SkeletonVisual,
                Position = enemy.transform.position,
                Yaw = enemy.VisualYaw,
                Health01 = enemy.Health01,
                Scale = enemy.VisualScale
            });
        }
    }

    void WritePacket()
    {
        int length = (int)_memory.Length;
        _lengthBytes[0] = (byte)length;
        _lengthBytes[1] = (byte)(length >> 8);
        _lengthBytes[2] = (byte)(length >> 16);
        _lengthBytes[3] = (byte)(length >> 24);

        _network.Write(_lengthBytes, 0, 4);
        _network.Write(_memory.GetBuffer(), 0, length);
        _network.Flush();
    }

    void Disconnect()
    {
        if (_network != null)
        {
            try { _network.Close(); } catch { }
            _network = null;
        }
        if (_client != null)
        {
            try { _client.Close(); } catch { }
            _client = null;
        }
        _helloSent = false;
        _cachedPlayer = null;
        _cachedFps = null;
        _cachedCombat = null;
        _hasLastPlayerPosition = false;
    }

    void OnDestroy()
    {
        Disconnect();
        if (_listener != null)
        {
            try { _listener.Stop(); } catch { }
            _listener = null;
        }
    }
}
