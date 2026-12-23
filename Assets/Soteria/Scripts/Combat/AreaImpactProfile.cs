using UnityEngine;

// Configuración reutilizable de un impacto. PlayerAttack aplica el daño.
[CreateAssetMenu(menuName = "Chimeric/Area Impact", fileName = "AreaImpact")]
public sealed class AreaImpactProfile : ScriptableObject
{
    [Tooltip("Radio con la Quimera a su tamaño inicial.")]
    [SerializeField, Min(0.01f)] private float radius = 3f;
    [SerializeField, Min(0f)] private float damage = 6f;
    [Tooltip("Multiplica el empuje propio de cada enemigo. 0 desactiva el empuje.")]
    [SerializeField, Min(0f)] private float knockbackMultiplier = 0.75f;

    [Tooltip("Centro del evento respecto a los pies. Z apunta hacia delante.")]
    [SerializeField] private Vector3 animationOffset = new Vector3(0f, 0.45f, 1.5f);

    [Header("Efecto visual opcional")]
    [SerializeField] private GameObject effectPrefab;
    [SerializeField, Min(0.1f)] private float effectLifetime = 3f;

    [Tooltip("ID opcional del sonido registrado en AudioManager.")]
    [SerializeField] private string impactSoundId;

    public float Radius => radius;
    public float Damage => damage;
    public float KnockbackMultiplier => knockbackMultiplier;
    public Vector3 AnimationOffset => animationOffset;
    public GameObject EffectPrefab => effectPrefab;
    public float EffectLifetime => effectLifetime;
    public string ImpactSoundId => impactSoundId;
}
