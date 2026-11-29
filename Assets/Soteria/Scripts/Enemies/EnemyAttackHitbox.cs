using UnityEngine;

// Es el detector de contacto del golpe enemigo. El collider de tipo trigger
// detecta al jugador, pero EnemyAttack conserva la decision de aplicar el daño.
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class EnemyAttackHitbox : MonoBehaviour
{
    [SerializeField] private EnemyAttack owner;
    private Collider hitbox;

    // Unity lo llama una vez para guardar el collider y buscar el EnemyAttack
    // de sus padres si no se asigno manualmente desde el Inspector.
    private void Awake()
    {
        hitbox = GetComponent<Collider>();
        if (owner == null)
        {
            owner = GetComponentInParent<EnemyAttack>();
        }
    }

    // Unity la llama cuando otro collider entra en el volumen del golpe.
    // Envia ese contacto a TryHit; por si sola no quita vida.
    private void OnTriggerEnter(Collider other)
    {
        TryHit(other);
    }

    // Unity la llama en los pasos de fisica mientras el contacto sigue dentro.
    // Cubre al jugador que ya estaba ahi al abrir el golpe; EnemyAttack evita
    // que estos avisos repetidos causen varios daños en el mismo ataque.
    private void OnTriggerStay(Collider other)
    {
        TryHit(other);
    }

    // Comparte la comprobacion de ambos eventos: si el detector esta habilitado
    // y tiene dueño, pide a EnemyAttack que intente dañar el objeto tocado.
    private void TryHit(Collider other)
    {
        if (owner != null && hitbox != null && hitbox.enabled)
        {
            owner.TryDamageTarget(other);
        }
    }
}
