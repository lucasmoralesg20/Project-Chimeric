using UnityEngine;

// Detector colocado en una mano del jugador. Una hitbox es el volumen de contacto
// del golpe: detecta lo que toca y deja que PlayerAttack decida si recibe daño.
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class AttackHitbox : MonoBehaviour
{
    [SerializeField] private PlayerAttack owner;

    private Collider hitboxCollider;

    // Unity lo llama una vez para guardar el collider de esta mano y buscar
    // el PlayerAttack de sus padres si no se asigno desde el Inspector.
    private void Awake()
    {
        hitboxCollider = GetComponent<Collider>();
        if (owner == null)
        {
            owner = GetComponentInParent<PlayerAttack>();
        }
    }

    // Unity la llama cuando un collider entra en el volumen de la mano.
    // Envia el objeto tocado a TryHit para que se compruebe el golpe.
    private void OnTriggerEnter(Collider other)
    {
        TryHit(other);
    }

    // Unity la llama en los pasos de fisica mientras sigue el contacto.
    // Asi tambien se detecta un objeto que ya estaba dentro al activar la mano.
    // PlayerAttack evita que estos avisos repetidos dupliquen el daño.
    private void OnTriggerStay(Collider other)
    {
        // La lista de objetivos golpeados pertenece a PlayerAttack y es compartida
        // por las manos que esten abiertas durante el mismo tramo del golpe.
        TryHit(other);
    }

    // Comprueba que esta mano tenga dueño y su collider este habilitado.
    // Despues entrega ambos colliders a PlayerAttack.TryDamageTarget.
    private void TryHit(Collider other)
    {
        if (owner != null && hitboxCollider != null && hitboxCollider.enabled)
        {
            owner.TryDamageTarget(hitboxCollider, other);
        }
    }
}
