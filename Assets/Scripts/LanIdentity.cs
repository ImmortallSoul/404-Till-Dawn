using UnityEngine;

/// <summary>
/// Стабільний числовий ідентифікатор об'єкта для мережевих знімків.
/// Unity 6.5 прибрав int-версію InstanceID, тому господар видає власні
/// послідовні номери: вони живуть рівно стільки, скільки й сам об'єкт.
/// </summary>
public sealed class LanIdentity : MonoBehaviour
{
    public int Value;

    static int _next = 1;

    public static int Of(GameObject target)
    {
        var identity = target.GetComponent<LanIdentity>();
        if (identity == null)
        {
            identity = target.AddComponent<LanIdentity>();
            identity.Value = _next++;
        }
        return identity.Value;
    }
}
