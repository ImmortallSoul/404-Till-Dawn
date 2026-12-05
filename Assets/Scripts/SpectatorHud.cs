using UnityEngine;

/// <summary>
/// Мінімальний HUD спостерігача: стан з'єднання, таймер забігу, кількість
/// ворогів і режим камери. F10 ховає HUD перед записом відео.
/// </summary>
public sealed class SpectatorHud : MonoBehaviour
{
    SpectatorDirector _director;
    LanSpectatorClient _client;
    SpectatorCamera _camera;

    bool _visible = true;
    GUIStyle _title;
    GUIStyle _line;
    GUIStyle _hint;
    float _fps;

    public bool Visible { get { return _visible; } }

    public void Bind(SpectatorDirector director, LanSpectatorClient client, SpectatorCamera camera)
    {
        _director = director;
        _client = client;
        _camera = camera;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F10))
            _visible = !_visible;

        float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
        _fps = Mathf.Lerp(_fps, 1f / dt, 1f - Mathf.Exp(-6f * dt));
    }

    void BuildStyles()
    {
        if (_title != null)
            return;

        _title = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold
        };
        _title.normal.textColor = new Color(0.96f, 0.9f, 0.72f);

        _line = new GUIStyle(GUI.skin.label) { fontSize = 13 };
        _line.normal.textColor = new Color(0.86f, 0.88f, 0.92f);

        _hint = new GUIStyle(GUI.skin.label) { fontSize = 12 };
        _hint.normal.textColor = new Color(0.78f, 0.8f, 0.86f);
    }

    void OnGUI()
    {
        if (!_visible)
            return;

        BuildStyles();

        bool online = _client != null && _client.Connected;
        var snapshot = _director != null ? _director.Snapshot : null;
        var hello = _director != null ? _director.Hello : null;

        float panelWidth = 470f;
        var panel = new Rect(14f, 14f, panelWidth, 150f);
        Fill(panel, new Color(0f, 0f, 0f, 0.55f));
        Fill(new Rect(panel.x, panel.y, 3f, panel.height),
            online ? new Color(0.45f, 0.95f, 0.55f) : new Color(1f, 0.65f, 0.25f));

        GUI.Label(new Rect(28f, 20f, panelWidth - 20f, 24f), "404 TILL DAWN · СПОСТЕРІГАЧ", _title);

        string connection = online
            ? "ONLINE   " + _director.Host + ":" + _director.Port
            : "OFFLINE   " + _director.Host + ":" + _director.Port + "  (повторюю...)";
        _line.normal.textColor = online
            ? new Color(0.55f, 1f, 0.6f)
            : new Color(1f, 0.68f, 0.3f);
        GUI.Label(new Rect(28f, 46f, panelWidth - 20f, 20f), connection, _line);
        _line.normal.textColor = new Color(0.86f, 0.88f, 0.92f);

        float duration = hello != null && hello.RunDuration > 0f ? hello.RunDuration : 0f;
        float elapsed = snapshot != null ? snapshot.Elapsed : 0f;
        float remaining = Mathf.Max(0f, duration - elapsed);

        GUI.Label(new Rect(28f, 70f, panelWidth - 20f, 20f),
            "Стан: " + StateName(snapshot != null ? snapshot.State : RunState.Menu) +
            "     До світанку: " + Clock(remaining) +
            "     Убито: " + (snapshot != null ? snapshot.Kills : 0), _line);

        GUI.Label(new Rect(28f, 94f, panelWidth - 20f, 20f),
            "Ворогів: " + (_director != null ? _director.EnemyCount : 0) +
            "     FPS: " + _fps.ToString("0") +
            "     Кадр: " + (snapshot != null ? snapshot.Frame : 0), _line);

        GUI.Label(new Rect(28f, 118f, panelWidth - 20f, 20f),
            "Камера: " + CameraMode() + "     Світло: " + (_camera != null && _camera.LightEnabled ? "УВІМК" : "викл"),
            _line);
        var hints = new Rect(14f, Screen.height - 40f, Screen.width - 28f, 26f);
        Fill(hints, new Color(0f, 0f, 0f, 0.45f));
        GUI.Label(new Rect(hints.x + 10f, hints.y + 4f, hints.width - 20f, 20f),
            "F9 — за гравцем     F6 — світло камери     F8 — огляд     F10 — HUD     Esc — курсор     WASD + мишка",
            _hint);
    }

    string CameraMode()
    {
        return _camera != null && _camera.Following ? "за гравцем" : "вільна";
    }

    static string StateName(RunState state)
    {
        switch (state)
        {
            case RunState.Menu: return "меню";
            case RunState.Playing: return "забіг";
            case RunState.Paused: return "пауза";
            case RunState.LevelUp: return "покращення";
            case RunState.Dead: return "смерть";
            case RunState.Won: return "світанок";
            default: return state.ToString();
        }
    }

    static string Clock(float seconds)
    {
        int total = Mathf.CeilToInt(seconds);
        return string.Format("{0:00}:{1:00}", total / 60, total % 60);
    }

    static void Fill(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
