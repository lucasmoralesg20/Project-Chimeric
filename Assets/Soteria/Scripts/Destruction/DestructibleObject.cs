using UnityEngine;

// Da vida a un objeto del escenario y lo reemplaza por su version en fragmentos
// cuando se agota. Implementa IDamageable para recibir los mismos golpes que un enemigo.
[DisallowMultipleComponent]
public class DestructibleObject : MonoBehaviour, IDamageable
{
    [Header("Vida")]
    [SerializeField, Min(1f)] private float maxHealth = 20f;

    [Header("Reemplazo al destruirse")]
    [SerializeField] private FracturedDebris fracturedPrefab;

    [Header("Respuesta visual del intacto")]
    [SerializeField] private ObjectHitFeedback hitFeedback;

    private float currentHealth;
    private bool isDestroyed;
    private Collider[] intactColliders;
    private Renderer[] intactRenderers;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsDestroyed => isDestroyed;

    // Unity lo llama una vez. Establece la vida inicial y guarda los colliders
    // y las partes visibles que debe apagar al destruir el objeto intacto.
    private void Awake()
    {
        currentHealth = maxHealth;
        intactColliders = GetComponentsInChildren<Collider>(true);
        intactRenderers = GetComponentsInChildren<Renderer>(true);
    }

    // PlayerAttack la llama a traves de IDamageable al golpear este objeto.
    // Resta vida y muestra una reaccion si resiste. Si llega a cero, apaga el intacto,
    // crea los fragmentos, los empuja y elimina el objeto original.
    // Devuelve el daño aceptado y si ese golpe produjo la destruccion.
    public DamageResult TakeDamage(DamageInfo damage)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || isDestroyed ||
            damage.Amount <= 0f || float.IsNaN(damage.Amount) || float.IsInfinity(damage.Amount))
        {
            return default;
        }

        if (fracturedPrefab == null)
        {
            Debug.LogError("DestructibleObject necesita su prefab fracturado.", this);
            return default;
        }

        float damageApplied = Mathf.Min(currentHealth, damage.Amount);
        currentHealth = Mathf.Max(0f, currentHealth - damageApplied);
        if (currentHealth > 0f)
        {
            if (hitFeedback != null)
            {
                hitFeedback.PlayHit(damage.Direction);
            }
            return new DamageResult(damageApplied, false);
        }

        // Marca la destruccion antes de eliminar: la fisica puede avisar de mas
        // contactos en este mismo frame y no deben crear otra copia de los restos.
        isDestroyed = true;
        if (hitFeedback != null)
        {
            hitFeedback.CancelFeedback();
        }
        foreach (Collider intactCollider in intactColliders)
        {
            intactCollider.enabled = false;
        }
        foreach (Renderer intactRenderer in intactRenderers)
        {
            intactRenderer.enabled = false;
        }

        // Conserva padre, posicion, giro y escala del original para que los restos
        // coincidan con el objeto, incluso en arboles colocados con otra escala.
        FracturedDebris debris = Instantiate(fracturedPrefab, transform.parent);
        debris.transform.SetLocalPositionAndRotation(transform.localPosition, transform.localRotation);
        debris.transform.localScale = transform.localScale;
        debris.Release(damage);
        Destroy(gameObject);
        return new DamageResult(damageApplied, true);
    }
}
