using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Керує клієнтом-спостерігачем: приймає знімки, створює/оновлює види
/// гравця та ворогів, синхронізує нічний цикл і музику зі станом господаря.
/// </summary>
public sealed class SpectatorDirector : MonoBehaviour
{
    LanSpectatorClient _client;
    SpectatorCamera _camera;
    SpectatorHud _hud;

    LanHello _hello;
    LanSnapshot _latest;
    int _epoch = -1;
    Light _sun;

    readonly Dictionary<int, Enemy> _enemyViews = new Dictionary<int, Enemy>(512);
    readonly HashSet<int> _seen = new HashSet<int>();
    readonly List<int> _stale = new List<int>(64);

    SpectatorPlayerView _playerView;
    int _playerViewId;

    public LanSnapshot Snapshot { get { return _latest; } }
    public LanHello Hello { get { return _hello; } }
    public bool Connected { get { return _client != null && _client.Connected; } }
    public int EnemyCount { get { return _enemyViews.Count; } }
    public bool HasPlayerView { get { return _playerView != null; } }
    public string Host { get { return SpectatorMode.Host; } }
    public int Port { get { return SpectatorMode.Port; } }

    public void Initialize(SpectatorCamera camera, SpectatorHud hud)
    {
        _camera = camera;
        _hud = hud;

        _sun = FindSun();

        AudioManager.Ensure();
        AudioManager.Instance?.SetState(MusicState.Menu);

        _client = gameObject.AddComponent<LanSpectatorClient>();
        _client.Host = SpectatorMode.Host;
        _client.Port = SpectatorMode.Port;

        _hud.Bind(this, _client, camera);
        Debug.Log("[Spectator] підключення до " + SpectatorMode.Host + ":" + SpectatorMode.Port);
    }

    void Update()
    {
        if (_client == null)
            return;

        if (_client.Epoch != _epoch)
        {
            _epoch = _client.Epoch;
            OnNewConnection();
        }

        Drain();

        if (_latest == null)
            return;

        ApplyLatest();
    }

    void OnNewConnection()
    {
        _hello = null;
        _latest = null;
        ClearEnemies();
        DestroyPlayer();
        Debug.Log("[Spectator] з'єднання #" + _epoch + " встановлено");
    }

    void Drain()
    {
        object message;
        while (_client.TryDequeue(out message))
        {
            var hello = message as LanHello;
            if (hello != null)
            {
                _hello = hello;
                continue;
            }

            var snapshot = message as LanSnapshot;
            if (snapshot != null)
                _latest = snapshot;
        }
    }

    void ApplyLatest()
    {
        var snapshot = _latest;

        float duration = _hello != null && _hello.RunDuration > 0f
            ? _hello.RunDuration
            : GameSession.RunDuration;
        float progress = duration > 0f ? snapshot.Elapsed / duration : 0f;
        bool won = snapshot.State == RunState.Won;

        NightCycle.Apply(progress, won, _sun);
        ApplyMusic(snapshot, duration);
        ApplyPlayer(snapshot);
        ApplyEnemies(snapshot);
    }

    void ApplyMusic(LanSnapshot snapshot, float duration)
    {
        MusicState state;
        switch (snapshot.State)
        {
            case RunState.Menu:
                state = MusicState.Menu;
                break;
            case RunState.Won:
                state = MusicState.Dawn;
                break;
            case RunState.Dead:
                state = MusicState.None;
                break;
            case RunState.Playing:
                state = snapshot.Elapsed >= duration - 60f ? MusicState.FinalMinute : MusicState.Run;
                break;
            default:
                // Пауза та вибір покращення не змінюють музику на господарі.
                state = MusicState.Run;
                break;
        }

        AudioManager.Instance?.SetState(state);
    }

    void ApplyPlayer(LanSnapshot snapshot)
    {
        if (!snapshot.HasPlayer)
        {
            DestroyPlayer();
            return;
        }

        if (_playerView == null || _playerViewId != snapshot.Player.Id)
        {
            DestroyPlayer();

            var character = _hello != null ? _hello.Character : GameSession.SelectedCharacter;
            var definition = CharacterCatalog.Get(character);
            Color tint = definition != null ? definition.Color : Color.white;
            _playerView = SpectatorPlayerView.Create(transform, tint);
            _playerViewId = snapshot.Player.Id;
            _camera.SetPlayer(_playerView.transform);
            Debug.Log("[Spectator] видимий гравець створений");
        }

        _playerView.Apply(snapshot.Player, Time.unscaledDeltaTime);
    }

    void DestroyPlayer()
    {
        if (_playerView != null)
            Destroy(_playerView.gameObject);
        _playerView = null;
        _playerViewId = 0;
        if (_camera != null)
            _camera.SetPlayer(null);
    }

    void ApplyEnemies(LanSnapshot snapshot)
    {
        _seen.Clear();
        int spawnBudget = 20;
        var enemies = snapshot.Enemies;

        for (int i = 0; i < enemies.Count; i++)
        {
            var state = enemies[i];
            _seen.Add(state.Id);

            Enemy view;
            if (_enemyViews.TryGetValue(state.Id, out view) && view != null)
            {
                view.ApplySpectatorState(state.Position, state.Yaw, state.Health01);
                continue;
            }

            _enemyViews.Remove(state.Id);
            if (spawnBudget <= 0)
                continue;

            spawnBudget--;
            view = Enemy.Spawn(state.Position, state.Kind, state.Tier, state.Skeleton);
            if (view == null)
                continue;

            view.BeginSpectatorControl(state.Position, state.Yaw, state.Health01, state.Scale);
            _enemyViews[state.Id] = view;
        }

        _stale.Clear();
        foreach (var pair in _enemyViews)
        {
            if (!_seen.Contains(pair.Key))
                _stale.Add(pair.Key);
        }

        for (int i = 0; i < _stale.Count; i++)
        {
            Enemy view;
            if (_enemyViews.TryGetValue(_stale[i], out view) && view != null)
                Destroy(view.gameObject);
            _enemyViews.Remove(_stale[i]);
        }
    }

    void ClearEnemies()
    {
        foreach (var view in _enemyViews.Values)
        {
            if (view != null)
                Destroy(view.gameObject);
        }
        _enemyViews.Clear();
        _seen.Clear();
        _stale.Clear();
    }

    static Light FindSun()
    {
        var lights = FindObjectsByType<Light>();
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i].type == LightType.Directional)
                return lights[i];
        }
        return null;
    }
}
