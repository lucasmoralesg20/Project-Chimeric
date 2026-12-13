using UnityEngine;

// Paquete de datos que viaja del atacante al objetivo. Describe el golpe solicitado;
// no quita vida por si solo. Al ser readonly, sus datos no cambian tras crearlo.
public readonly struct DamageInfo
{
    // Cantidad de daño solicitada, antes de que el objetivo decida cuanto acepta.
    public float Amount { get; }
    // Posicion del impacto en el mundo, usada por particulas y fragmentos.
    public Vector3 Point { get; }
    // Direccion del golpe, usada para orientar reacciones y empujes.
    public Vector3 Direction { get; }
    // Objeto que origino el golpe.
    public GameObject Attacker { get; }
    // Multiplica la distancia de retroceso que ya tiene el objetivo.
    public float KnockbackMultiplier { get; }
    // La embestida abre paso incluso si el escudo absorbe su daño.
    public bool IsDash { get; }

    // Se ejecuta al escribir new DamageInfo(...). Reune cantidad, punto, direccion
    // y atacante. Ajusta la direccion a longitud 1 para que su tamaño no cambie
    // la fuerza del empuje; si no hay direccion util, toma el frente del mundo.
    public DamageInfo(float amount, Vector3 point, Vector3 direction, GameObject attacker,
        float knockbackMultiplier = 1f, bool isDash = false)
    {
        Amount = amount;
        Point = point;
        Direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        Attacker = attacker;
        KnockbackMultiplier = Mathf.Max(0f, knockbackMultiplier);
        IsDash = isDash;
    }
}
