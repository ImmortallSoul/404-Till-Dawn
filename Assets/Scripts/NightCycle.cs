using UnityEngine;

public class NightCycle : MonoBehaviour
{
    // Зона поза променем ліхтаря на 15% світліша; до світанку підсилення зникає.
    const float DarkFillBoost = 1.15f;

    Light _sun;

    void Awake()
    {
        var lights = FindObjectsByType<Light>();
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i].type == LightType.Directional)
            {
                _sun = lights[i];
                break;
            }
        }
    }

    void Update()
    {
        var session = GameSession.Instance;
        if (session == null)
            return;

        Apply(session.Progress, session.State == RunState.Won, _sun);
    }

    /// <summary>
    /// Освітлення й туман за прогресом забігу. Винесено у статичний метод,
    /// щоб клієнт-спостерігач на другому ПК малював ту саму ніч і світанок,
    /// не потребуючи локального GameSession.
    /// </summary>
    public static void Apply(float progress, bool won, Light sun)
    {
        progress = Mathf.Clamp01(progress);
        float dawn = won ? 1f : Mathf.Pow(progress, 2.4f);

        // Дистанції туману лишаються бойовими майже всю ніч; розширюються
        // лише на фінальному світанку, щоб не змінювати читаємість арени.
        float fogDawn = won ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 1f, progress));

        float fill = Mathf.Lerp(DarkFillBoost, 1f, dawn);
        RenderSettings.ambientSkyColor = Color.Lerp(NightSkyColor, DawnSkyColor, dawn) * fill;
        RenderSettings.ambientEquatorColor = Color.Lerp(NightEquatorColor, DawnEquatorColor, dawn) * fill;
        RenderSettings.ambientGroundColor = Color.Lerp(NightGroundColor, DawnGroundColor, dawn) * fill;
        RenderSettings.fogColor = Color.Lerp(NightFogColor, DawnFogColor, dawn) * fill;
        RenderSettings.fogStartDistance = Mathf.Lerp(28f, 34f, fogDawn);
        RenderSettings.fogEndDistance = Mathf.Lerp(EnemySpawner.FogEnd, 52f, fogDawn);
        NightSky.SetDawn(dawn);

        if (sun != null)
        {
            sun.intensity = Mathf.Lerp(0.02f * DarkFillBoost, 0.62f, dawn);
            sun.color = Color.Lerp(MoonColor, SunColor, dawn);
        }
    }

    static readonly Color NightSkyColor = new Color(0.007f, 0.009f, 0.016f);
    static readonly Color NightEquatorColor = new Color(0.004f, 0.005f, 0.008f);
    static readonly Color NightGroundColor = new Color(0.0015f, 0.002f, 0.003f);
    static readonly Color NightFogColor = new Color(0.006f, 0.008f, 0.014f);

    static readonly Color DawnSkyColor = new Color(0.3f, 0.22f, 0.21f);
    static readonly Color DawnEquatorColor = new Color(0.2f, 0.14f, 0.15f);
    static readonly Color DawnGroundColor = new Color(0.1f, 0.075f, 0.08f);
    static readonly Color DawnFogColor = new Color(0.22f, 0.17f, 0.18f);

    static readonly Color MoonColor = new Color(0.55f, 0.65f, 0.95f);
    static readonly Color SunColor = new Color(1f, 0.72f, 0.5f);
}
