using UnityEngine;

public readonly struct DamageInfo
{
    public float Amount { get; }
    public Vector3 Point { get; }
    public Vector3 Direction { get; }
    public GameObject Attacker { get; }
    public float KnockbackMultiplier { get; }
    public bool IsDash { get; }
    public bool IsBurn { get; }
    public Collider HitCollider { get; }
    public bool BreaksDestructible { get; }

    public bool HasValidAmount => Amount > 0f && float.IsFinite(Amount);
    public bool HasDestructibleDamage => BreaksDestructible || HasValidAmount;

    public float DamageToDestructible(float currentHealth)
    {
        return BreaksDestructible ? currentHealth : Mathf.Min(currentHealth, Amount);
    }

    public DamageInfo(
        float amount,
        Vector3 point,
        Vector3 direction,
        GameObject attacker,
        float knockbackMultiplier = 1f,
        bool isDash = false,
        bool isBurn = false,
        Collider hitCollider = null,
        bool breaksDestructible = false)
    {
        Amount = amount;
        Point = point;
        Direction = direction.sqrMagnitude > 0.0001f
            ? direction.normalized
            : Vector3.forward;
        Attacker = attacker;
        KnockbackMultiplier = Mathf.Max(0f, knockbackMultiplier);
        IsDash = isDash;
        IsBurn = isBurn;
        HitCollider = hitCollider;
        BreaksDestructible = breaksDestructible;
    }
}
