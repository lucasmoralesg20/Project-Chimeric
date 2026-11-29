// Respuesta del objetivo tras intentar recibir un golpe. DamageInfo dice lo que
// se solicito; DamageResult confirma cuanto daño se acepto en vida o escudo.
public readonly struct DamageResult
{
    // Vida que el golpe realmente quito; puede ser menor que el daño solicitado.
    public float DamageApplied { get; }
    // Resistencia que el golpe realmente quito al escudo.
    public float ShieldDamageApplied { get; }
    // Indica si el golpe mato al personaje o destruyo el objeto que lo recibio.
    public bool Destroyed { get; }
    // Indica si el golpe dejo sin resistencia al escudo.
    public bool ShieldBroken { get; }
    // Un bloqueo tambien cuenta como impacto valido aunque no quite vida.
    public bool WasApplied => DamageApplied > 0f || ShieldDamageApplied > 0f;

    // Crea un resultado para un golpe a la vida, sin daño al escudo.
    // Reutiliza el constructor completo pasando cero y false para el escudo.
    public DamageResult(float damageApplied, bool destroyed)
        : this(damageApplied, destroyed, 0f, false)
    {
    }

    // Guarda la respuesta completa: daño a vida, muerte/destruccion,
    // daño a escudo y rotura. El atacante la usa para confirmar el impacto.
    public DamageResult(float damageApplied, bool destroyed, float shieldDamageApplied, bool shieldBroken)
    {
        DamageApplied = damageApplied;
        Destroyed = destroyed;
        ShieldDamageApplied = shieldDamageApplied;
        ShieldBroken = shieldBroken;
    }
}
