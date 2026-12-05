using UnityEngine;

/// <summary>
/// Видимий гравець на боці спостерігача. Модель та анімації ті самі, що й у
/// грі, але стан приходить зі знімків мережі, а не з локальної фізики.
/// </summary>
public sealed class SpectatorPlayerView : MonoBehaviour
{
    CharacterAnimationController _animations;
    Transform _lamp;
    Light _rim;
    Vector3 _lastPosition;
    float _speed;
    bool _hasLast;
    bool _dead;

    public static SpectatorPlayerView Create(Transform parent, Color tint)
    {
        var go = new GameObject("SpectatorPlayer");
        if (parent != null)
            go.transform.SetParent(parent, false);

        var view = go.AddComponent<SpectatorPlayerView>();
        view.Build(tint);
        return view;
    }

    void Build(Color tint)
    {
        var model = PlayerAvatarController.CreateBodyModel(transform, tint, out _animations);
        if (model == null)
        {
            // Запасний варіант, якщо готових моделей немає в білді.
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.66f, 0.9f, 0.66f);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<MeshRenderer>().sharedMaterial =
                GameMaterials.Create(tint * 0.55f, tint * 0.45f);
        }

        // Ліхтар гравця: та сама геометрія променя, що й у PlayerLamp,
        // але напрямок береться з висоти погляду гравця у знімку.
        var lampObject = new GameObject("PlayerLamp");
        lampObject.transform.SetParent(transform, false);
        lampObject.transform.localPosition = new Vector3(0f, 1.7f, 0.05f);
        var lamp = lampObject.AddComponent<Light>();
        lamp.type = LightType.Spot;
        lamp.spotAngle = 52f;
        lamp.innerSpotAngle = 16f;
        lamp.color = new Color(1f, 0.94f, 0.84f);
        lamp.shadows = LightShadows.None;
        lamp.range = 48f;
        lamp.intensity = 9f;
        _lamp = lampObject.transform;

        // Ледь помітне тепле підсвічування, щоб силует читався ззаду.
        var rimObject = new GameObject("PlayerRim");
        rimObject.transform.SetParent(transform, false);
        rimObject.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        _rim = rimObject.AddComponent<Light>();
        _rim.type = LightType.Point;
        _rim.color = new Color(1f, 0.83f, 0.62f);
        _rim.range = 4.5f;
        _rim.intensity = 1.1f;
        _rim.shadows = LightShadows.None;
    }

    public void Apply(LanPlayerState state, float dt)
    {
        dt = Mathf.Max(0.0001f, dt);

        if (_hasLast)
        {
            float measured = Vector3.Distance(state.Position, _lastPosition) / dt;
            _speed = Mathf.Lerp(_speed, measured, 1f - Mathf.Exp(-14f * dt));
        }
        _lastPosition = state.Position;
        _hasLast = true;

        transform.position = Vector3.Lerp(transform.position, state.Position,
            1f - Mathf.Exp(-22f * dt));
        transform.rotation = Quaternion.Slerp(transform.rotation,
            Quaternion.Euler(0f, state.Yaw, 0f), 1f - Mathf.Exp(-16f * dt));

        if (_lamp != null)
            _lamp.localRotation = Quaternion.Euler(state.Pitch, 0f, 0f);

        if (_rim != null)
            _rim.intensity = Mathf.Lerp(_rim.intensity,
                state.Health01 <= 0.001f ? 0.15f : 1.1f, 1f - Mathf.Exp(-6f * dt));

        UpdateAnimation(state);
    }

    void UpdateAnimation(LanPlayerState state)
    {
        if (_animations == null)
            return;

        if (state.Health01 <= 0.001f)
        {
            if (!_dead)
            {
                _dead = true;
                _animations.SetState("Death", 0.05f);
            }
            return;
        }

        _dead = false;

        if ((state.Flags & LanPlayerFlags.Rolling) != 0)
            _animations.SetState("RollForward", 0.04f);
        else if ((state.Flags & LanPlayerFlags.Firing) != 0)
            _animations.SetState("Attack", 0.1f);
        else if (_speed > 4.4f)
            _animations.SetState("Run");
        else if (_speed > 0.55f || (state.Flags & LanPlayerFlags.Moving) != 0)
            _animations.SetState("Walk");
        else
            _animations.SetState("Idle");
    }
}
