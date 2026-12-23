using UnityEngine;

// La mano detecta el contacto. PlayerAttack decide si el objetivo recibe daño.
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class AttackHitbox : MonoBehaviour
{
    [SerializeField] private PlayerAttack owner;

    private Collider hitboxCollider;

    private void Awake()
    {
        hitboxCollider = GetComponent<Collider>();
        if (owner == null)
        {
            owner = GetComponentInParent<PlayerAttack>();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        owner.TryDamageTarget(hitboxCollider, other);
    }

    // También detecta un objeto que ya estaba dentro al abrirse la mano.
    private void OnTriggerStay(Collider other)
    {
        owner.TryDamageTarget(hitboxCollider, other);
    }
}
