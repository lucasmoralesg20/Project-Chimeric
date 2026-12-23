using System.Collections.Generic;
using UnityEngine;

public partial class PlayerAttack
{
    [Header("Hitboxes de las manos")]
    [SerializeField] private Collider leftHandCollider;
    [SerializeField] private Collider rightHandCollider;

    private readonly HashSet<IDamageable> handHitTargets = new HashSet<IDamageable>();

    // Los clips llaman a estos métodos para abrir y cerrar el daño de las manos.
    public void EnableLeftHandCollider()
    {
        EnableHandCollider(leftHandCollider);
    }

    public void DisableLeftHandCollider()
    {
        DisableHandCollider(leftHandCollider);
    }

    public void EnableRightHandCollider()
    {
        EnableHandCollider(rightHandCollider);
    }

    public void DisableRightHandCollider()
    {
        DisableHandCollider(rightHandCollider);
    }

    public void EnableHandColliders()
    {
        EnableLeftHandCollider();
        EnableRightHandCollider();
    }

    public void DisableHandColliders()
    {
        DisableLeftHandCollider();
        DisableRightHandCollider();
    }

    private void EnableHandCollider(Collider hand)
    {
        if (!isActiveAndEnabled || !IsAttacking)
        {
            return;
        }

        // Mientras haya una mano abierta, las dos comparten la ventana de daño.
        if (!leftHandCollider.enabled && !rightHandCollider.enabled)
        {
            handHitTargets.Clear();
            HitWindowSequence++;
            AudioManager.PlaySfx("QuimeraWhoosh", hand.transform.position);
        }
        hand.enabled = true;
    }

    private static void DisableHandCollider(Collider hand)
    {
        // Al descargar la escena, Unity puede haber destruido ya el collider hijo.
        if (hand != null)
        {
            hand.enabled = false;
        }
    }

    private void LateUpdate()
    {
        if (currentAttack == AttackStep.Heavy2)
        {
            CheckHeavy2CloseContacts();
            return;
        }

        // Los ligeros aéreos también comprueban el contacto con el dron elegido.
        if (!IsAerialLightAttack || !aerialCombat.CanAttackInAir || Time.timeScale <= 0f)
        {
            return;
        }

        DroneAttackAssist assist = aerialCombat.DroneAssist;
        if (assist.InReach(rightHandCollider))
        {
            TryDamageTarget(rightHandCollider, assist.Target);
        }
        else if (assist.InReach(leftHandCollider))
        {
            TryDamageTarget(leftHandCollider, assist.Target);
        }
    }

    // Heavy 2 estira las manos más allá de un enemigo que está muy cerca.
    // Comprueba también el espacio corto delante del torso mientras ambas hacen daño.
    private void CheckHeavy2CloseContacts()
    {
        if (!IsAttacking || Time.timeScale <= 0f || !leftHandCollider.enabled || !rightHandCollider.enabled)
        {
            return;
        }

        float scale = Mathf.Abs(damageSource.lossyScale.y);
        Vector3 center = damageSource.position +
            (damageSource.forward * 1.15f + Vector3.up * 0.9f) * scale;
        Vector3 halfSize = new Vector3(0.6f, 0.8f, 0.85f) * scale;
        Collider[] contacts = Physics.OverlapBox(center, halfSize, damageSource.rotation,
            damageLayers, QueryTriggerInteraction.Collide);
        foreach (Collider contact in contacts)
        {
            // Comparte la ventana de las manos. Cada objetivo puede recibir el golpe una vez.
            TryDamageTarget(rightHandCollider, contact);
        }
    }

    // AttackHitbox la llama cuando una mano toca algo. Comprueba que sea un objetivo
    // permitido y que aun no haya recibido este golpe, y llama a su TakeDamage.
    // Si el objetivo acepta daño, emite HitConfirmed y devuelve true; si lo rechaza,
    // devuelve false y permite volver a intentarlo durante el mismo tramo de golpe.
    public bool TryDamageTarget(Collider handCollider, Collider other)
    {
        if (!isActiveAndEnabled || !IsAttacking || Time.timeScale <= 0f ||
            handCollider == null || !handCollider.enabled ||
            (handCollider != leftHandCollider && handCollider != rightHandCollider))
        {
            return false;
        }

        // Busca la capacidad de recibir daño en el objeto tocado o en sus padres:
        // asi la mano no necesita saber si golpea un enemigo, un banco o un coche.
        bool aerialHand = IsAerialLightAttack && !movement.IsGrounded;
        IDamageable receiver = FindDamageReceiver(other, aerialHand);
        if (receiver == null || !handHitTargets.Add(receiver))
        {
            return false;
        }

        Vector3 direction = HitDirection(damageSource.position, other.bounds.center);
        Vector3 point = FindImpactPoint(handCollider.bounds.center, other.bounds, direction.normalized);
        float hitDamage = IsLight(currentAttack) ? lightDamage : heavyDamage;
        if (aerialHand)
        {
            hitDamage += aerialDamageBonus;
        }
        hitDamage = DamageAgainstObjects(receiver, hitDamage, currentAttack, out bool breaksDestructible);
        var hit = new DamageInfo(hitDamage, point, direction, damageSource.gameObject, punchKnockbackMultiplier,
            hitCollider: other, breaksDestructible: breaksDestructible);
        DamageResult result = ApplyHit(receiver, hit);
        if (!result.WasApplied)
        {
            handHitTargets.Remove(receiver);
            return false;
        }

        if (lightAttacksIgnite && IsLight(currentAttack))
        {
            IgniteOnDamage(receiver, result);
        }

        if (IsAerialLightAttack)
        {
            aerialCombat.DroneAssist.ConfirmHit(other, currentAttack == AttackStep.Light1);
        }
        HitConfirmed?.Invoke(hit, result, handCollider == rightHandCollider);
        return true;
    }

    // Calcula un punto en la superficie de la caja que envuelve al objetivo.
    // TryDamageTarget lo usa para colocar las particulas del impacto cerca
    // del contacto, en lugar de dentro del objeto cuando la mano ya lo atraviesa.
    private static Vector3 FindImpactPoint(Vector3 handCenter, Bounds targetBounds, Vector3 direction)
    {
        // La mano puede estar dentro del objeto. Busca la cara de entrada sobre
        // sus limites; este calculo tambien sirve para colliders no convexos.
        Vector3 clamped = targetBounds.ClosestPoint(handCenter);
        float reach = targetBounds.size.magnitude + 0.1f;
        var ray = new Ray(clamped - direction * reach, direction);
        return targetBounds.IntersectRay(ray, out float distance)
            ? ray.GetPoint(distance) : clamped;
    }
}
