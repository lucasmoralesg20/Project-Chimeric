using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Gestiona el ataque del jugador: inicio, animacion, manos que pueden golpear y daño.
// AttackHitbox comunica los contactos y los eventos del clip abren o cierran las manos.
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class PlayerAttack : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private Collider leftHandCollider;
    [SerializeField] private Collider rightHandCollider;

    [Header("Dano por golpe")]
    [SerializeField, Min(0f)] private float damage = 10f;
    [SerializeField, Min(0f)] private float dashDamage = 5f;
    [Tooltip("Multiplica la distancia de empuje al golpear con el dash.")]
    [SerializeField, Min(0f)] private float dashKnockbackMultiplier = 2.5f;
    [Tooltip("Parte del empuje del dash dirigida hacia el lado del enemigo para abrir camino.")]
    [SerializeField, Range(0f, 1f)] private float dashSidewaysBias = 0.75f;
    [SerializeField] private LayerMask damageLayers = 1;

    [Header("Stamina")]
    [SerializeField, Min(0f)] private float staminaCost = 10f;

    [Header("Control durante el ataque")]
    [Tooltip("Fraccion de la velocidad base de movimiento. No modifica el root motion.")]
    [SerializeField, Range(0f, 1f)] private float movementSpeedMultiplier = 0.15f;
    [Tooltip("Fraccion de la velocidad normal de giro mientras dura el ataque.")]
    [SerializeField, Range(0f, 1f)] private float rotationSpeedMultiplier = 0.2f;

    [Header("Ataque en movimiento")]
    [SerializeField, Range(0f, 1f)] private float movingAttackSpeedMultiplier = 0.8f;
    [SerializeField, Range(0f, 1f)] private float movingAttackRotationMultiplier = 0.6f;
    [SerializeField, Min(0.01f)] private float upperBodyBlendDuration = 0.08f;

    private static readonly int AttackTriggerId = Animator.StringToHash("Attack");
    private static readonly int AttackStateId = Animator.StringToHash("Base Layer.Attack");
    private static readonly int AttackTagId = Animator.StringToHash("Attack");
    private static readonly int JumpTagId = Animator.StringToHash("Jump");
    private static readonly int MovingAttackId = Animator.StringToHash("MovingAttack");
    private static readonly int LocomotionRateId = Animator.StringToHash("LocomotionRate");
    private static readonly int AttackPlaybackRateId = Animator.StringToHash("AttackPlaybackRate");
    private static readonly int UpperAttackStateId = Animator.StringToHash("Upper Body Attack.Attack");
    private const string UpperBodyLayerName = "Upper Body Attack";
    private const float AttackStartTimeout = 1f;

    private Animator animator;
    private InputAction attackAction;
    private PlayerMovement movement;
    private PlayerStamina stamina;
    private bool isAttacking;
    private bool attackStateEntered;
    private bool movingAttack;
    private int upperBodyLayer = -1;
    private float attackStartDeadline;
    private Transform damageSource;
    private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
    private readonly HashSet<IDamageable> dashHitTargets = new HashSet<IDamageable>();

    public PlayerDestructionPoints playerPoints;
    public PlayerHealth playerHealth;
    public bool IsAttacking => isAttacking;
    public bool IsMovingAttack => isAttacking && movingAttack;
    // Identifica cada tramo en el que las manos pueden hacer daño.
    // PlayerFeedback lo usa para no repetir sonido y sacudida por cada objeto tocado.
    public int HitWindowSequence { get; private set; }
    public float MovementSpeedMultiplier => IsMovingAttack
        ? movingAttackSpeedMultiplier : movementSpeedMultiplier;
    public float RotationSpeedMultiplier => IsMovingAttack
        ? movingAttackRotationMultiplier : rotationSpeedMultiplier;
    public float LocomotionAnimationRate => IsMovingAttack ? movingAttackSpeedMultiplier : 1f;

    // Avisa solo si el objetivo acepto daño en vida o escudo. El bool indica mano derecha.
    public event Action<DamageInfo, DamageResult, bool> HitConfirmed;

    // Unity lo llama al cargar el componente. Busca Animator, movimiento, stamina
    // y control de ataque. Si faltan estados de animacion o colliders, muestra el
    // error y se deshabilita para evitar un ataque configurado a medias.
    private void Awake()
    {
        animator = GetComponent<Animator>();
        upperBodyLayer = animator.GetLayerIndex(UpperBodyLayerName);
        movement = GetComponentInParent<PlayerMovement>();
        stamina = GetComponentInParent<PlayerStamina>();
        damageSource = movement != null ? movement.transform : transform.root;

        if (playerInput == null)
        {
            playerInput = GetComponentInParent<PlayerInput>();
        }

        attackAction = playerInput != null && playerInput.actions != null
            ? playerInput.actions.FindAction("Player/Attack")
            : null;

        if (!HasValidSetup())
        {
            enabled = false;
            return;
        }

        DisableHandColliders();
    }

    // Al habilitarse, deja el ataque en reposo: manos sin daño, registro vacio
    // y capa de ataque del torso sin peso, es decir, sin influir en la pose.
    private void OnEnable()
    {
        DisableHandColliders();
        isAttacking = false;
        attackStateEntered = false;
        movingAttack = false;
        hitTargets.Clear();
        if (animator != null && upperBodyLayer >= 0)
        {
            animator.SetBool(MovingAttackId, false);
            animator.SetLayerWeight(upperBodyLayer, 0f);
        }
    }

    // Cada frame comprueba si termino el ataque, ajusta la mezcla del torso
    // y llama a TryAttack si el jugador acaba de pulsar el boton de ataque.
    private void Update()
    {
        UpdateAttackState();
        UpdateUpperBodyWeight();

        // PlayerInput gestiona las acciones, igual que en PlayerMovement.
        if (attackAction.WasPressedThisFrame())
        {
            TryAttack();
        }
    }

    // Intenta empezar un ataque. Rechaza pausa, salto y ataques ya en curso;
    // despues cobra stamina y pide al Animator que reproduzca el golpe.
    // Con stamina positiva puede gastar lo que quede aunque no cubra todo el coste.
    // Devuelve true si acepto el ataque y false si no pudo iniciarlo.
    public bool TryAttack()
    {
        if (!isActiveAndEnabled || isAttacking || Time.timeScale <= 0f ||
            (movement != null && movement.IsJumping) ||
            animator == null || !animator.isActiveAndEnabled ||
            animator.runtimeAnimatorController == null || IsAttackStateActive())
        {
            return false;
        }

        if (stamina != null && !stamina.TrySpendUpTo(staminaCost))
        {
            return false;
        }

        DisableHandColliders();
        hitTargets.Clear();
        isAttacking = true;
        // Decide al empezar si el golpe sera en movimiento. Soltar el control
        // a mitad del puñetazo no debe cambiar de clip bruscamente.
        movingAttack = movement != null && movement.HasMovementInput;
        attackStateEntered = false;
        attackStartDeadline = Time.time + AttackStartTimeout;
        animator.SetBool(MovingAttackId, movingAttack);
        animator.ResetTrigger(AttackTriggerId);
        animator.SetTrigger(AttackTriggerId);
        return true;
    }

    // Update la llama para seguir el ataque dentro del Animator. Lo termina cuando
    // sale de su estado, se desactiva la animacion o pasa el plazo sin llegar a entrar.
    // Tambien cancela el golpe en movimiento si comienza una animacion de salto/caida.
    private void UpdateAttackState()
    {
        if (!isAttacking)
        {
            return;
        }

        // La capa base confirma el salto o la caida. En ese caso, el torso deja
        // de atacar para que pueda verse la animacion de cuerpo completo.
        if (movingAttack && IsLayerStateTagged(0, JumpTagId))
        {
            FinishAttack();
            return;
        }

        if (animator.isActiveAndEnabled && IsAttackStateActive())
        {
            attackStateEntered = true;
        }
        else if (!animator.isActiveAndEnabled || attackStateEntered ||
                 Time.time >= attackStartDeadline)
        {
            FinishAttack();
        }
    }

    // Devuelve true si la capa base o la del torso esta en un estado etiquetado
    // como Attack, o esta entrando en el. Sirve para reconocer ambos tipos de golpe.
    private bool IsAttackStateActive()
    {
        return IsLayerStateTagged(0, AttackTagId) || IsLayerStateTagged(upperBodyLayer, AttackTagId);
    }

    // Comprueba la etiqueta del estado actual de una capa y del siguiente
    // si hay una transicion. Una capa inexistente devuelve false.
    private bool IsLayerStateTagged(int layer, int tag)
    {
        if (layer < 0)
        {
            return false;
        }

        if (animator.GetCurrentAnimatorStateInfo(layer).tagHash == tag)
        {
            return true;
        }

        return animator.IsInTransition(layer) && animator.GetNextAnimatorStateInfo(layer).tagHash == tag;
    }

    // Update la llama para hacer aparecer o desaparecer suavemente el ataque
    // del torso. Su peso va de 0 (no influye) a 1 (influye por completo),
    // permitiendo que las piernas sigan con su animacion de movimiento.
    private void UpdateUpperBodyWeight()
    {
        if (upperBodyLayer < 0 || !animator.isActiveAndEnabled)
        {
            return;
        }

        bool exiting = animator.IsInTransition(upperBodyLayer) &&
            animator.GetNextAnimatorStateInfo(upperBodyLayer).tagHash != AttackTagId;
        bool showAttack = IsMovingAttack && !exiting && IsLayerStateTagged(upperBodyLayer, AttackTagId);
        float weight = Mathf.MoveTowards(animator.GetLayerWeight(upperBodyLayer), showAttack ? 1f : 0f,
            Time.deltaTime / Mathf.Max(0.01f, upperBodyBlendDuration));
        animator.SetLayerWeight(upperBodyLayer, weight);
    }

    // Cierra los colliders de daño y borra el estado de ataque y su capa del torso.
    // Se usa tanto al terminar normalmente como al cancelar o deshabilitar el ataque.
    private void FinishAttack()
    {
        DisableHandColliders();
        isAttacking = false;
        attackStateEntered = false;
        movingAttack = false;

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.ResetTrigger(AttackTriggerId);
            if (upperBodyLayer >= 0)
            {
                animator.SetBool(MovingAttackId, false);
                animator.SetLayerWeight(upperBodyLayer, 0f);
            }
        }
    }

    // Un evento del clip llama a esta funcion en el momento en que golpea la mano
    // izquierda. Activa su collider y prepara un nuevo registro de objetivos si toca.
    public void EnableLeftHandCollider()
    {
        if (isActiveAndEnabled && isAttacking && leftHandCollider != null)
        {
            BeginHitWindowIfNeeded();
            leftHandCollider.enabled = true;
        }
    }

    // Un evento del clip cierra el tramo de daño de la mano izquierda.
    // A partir de aqui, tocar un objetivo con esa mano ya no debe dañarlo.
    public void DisableLeftHandCollider()
    {
        if (leftHandCollider != null)
        {
            leftHandCollider.enabled = false;
        }
    }

    // Un evento del clip activa el daño de la mano derecha durante su golpe.
    // Si ambas manos se abren juntas, comparten el mismo registro de objetivos.
    public void EnableRightHandCollider()
    {
        if (isActiveAndEnabled && isAttacking && rightHandCollider != null)
        {
            BeginHitWindowIfNeeded();
            rightHandCollider.enabled = true;
        }
    }

    // Un evento del clip desactiva el daño de la mano derecha al terminar su golpe.
    public void DisableRightHandCollider()
    {
        if (rightHandCollider != null)
        {
            rightHandCollider.enabled = false;
        }
    }

    // Abre a la vez el daño de ambas manos. Puede elegirse desde un evento
    // de animacion para un golpe que utilice las dos manos juntas.
    public void EnableHandColliders()
    {
        EnableLeftHandCollider();
        EnableRightHandCollider();
    }

    // Cierra el daño de las dos manos. Lo usan la preparacion, el final del ataque
    // y los eventos de animacion que necesiten cerrar ambas a la vez.
    public void DisableHandColliders()
    {
        DisableLeftHandCollider();
        DisableRightHandCollider();
    }

    // Empieza un nuevo tramo de golpe solo si las dos manos estaban cerradas.
    // Vaciar hitTargets permite golpear otra vez al mismo objeto con el siguiente
    // puñetazo; mientras una mano siga abierta, no se reinicia el registro.
    private void BeginHitWindowIfNeeded()
    {
        // Golpes separados pueden dañar una vez cada uno. Dos manos abiertas
        // a la vez comparten un golpe y no duplican el daño al mismo objeto.
        if ((leftHandCollider == null || !leftHandCollider.enabled) &&
            (rightHandCollider == null || !rightHandCollider.enabled))
        {
            hitTargets.Clear();
            HitWindowSequence++;
        }
    }

    // AttackHitbox la llama cuando una mano toca algo. Comprueba que sea un objetivo
    // permitido y que aun no haya recibido este golpe, y llama a su TakeDamage.
    // Si el objetivo acepta daño, emite HitConfirmed y devuelve true; si lo rechaza,
    // devuelve false y permite volver a intentarlo durante el mismo tramo de golpe.
    public bool TryDamageTarget(Collider handCollider, Collider other)
    {
        if (!isActiveAndEnabled || !isAttacking || Time.timeScale <= 0f ||
            handCollider == null || !handCollider.enabled ||
            (handCollider != leftHandCollider && handCollider != rightHandCollider) ||
            !CanHit(other))
        {
            return false;
        }

        // Busca la capacidad de recibir daño en el objeto tocado o en sus padres:
        // asi la mano no necesita saber si golpea un enemigo, un banco o un coche.
        IDamageable receiver = other.GetComponentInParent<IDamageable>();
        if (receiver == null || !hitTargets.Add(receiver))
        {
            return false;
        }

        Vector3 direction = other.bounds.center - damageSource.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = damageSource.forward;
        }

        Vector3 point = FindImpactPoint(handCollider.bounds.center, other.bounds, direction.normalized);
        var hit = new DamageInfo(damage, point, direction, damageSource.gameObject);
        DamageResult result = ApplyHit(receiver, hit);
        if (!result.WasApplied)
        {
            hitTargets.Remove(receiver);
            return false;
        }

        HitConfirmed?.Invoke(hit, result, handCollider == rightHandCollider);
        return true;
    }

    public void BeginDashDamage()
    {
        dashHitTargets.Clear();
    }

    // Los contactos fisicos pueden repetirse mientras se mantiene el choque.
    // Cada objetivo puede aceptar un solo golpe durante este dash.
    public void TryDamageDashContact(Collision collision, Vector3 dashDirection)
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f || dashDamage <= 0f ||
            collision.contactCount == 0)
        {
            return;
        }

        Collider other = collision.collider;
        if (!CanHit(other))
        {
            return;
        }

        IDamageable receiver = other.GetComponentInParent<IDamageable>();
        if (receiver == null || !dashHitTargets.Add(receiver))
        {
            return;
        }

        Vector3 point = collision.GetContact(0).point;
        Vector3 pushDirection = GetDashPushDirection(other, dashDirection);
        var hit = new DamageInfo(dashDamage, point, pushDirection, damageSource.gameObject,
            dashKnockbackMultiplier, isDash: true);
        if (!ApplyHit(receiver, hit).WasApplied)
        {
            dashHitTargets.Remove(receiver);
        }
    }

    // Empuja hacia el lado que ocupa el objetivo respecto de la trayectoria.
    // Conserva algo de avance, pero evita arrastrarlo siempre delante del jugador.
    private Vector3 GetDashPushDirection(Collider other, Vector3 forward)
    {
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = damageSource.forward;
            forward.y = 0f;
        }
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float side = Vector3.Dot(other.bounds.center - damageSource.position, right);
        Vector3 outward = right * (side < 0f ? -1f : 1f);
        Vector3 preferred = Vector3.Lerp(forward, outward, dashSidewaysBias).normalized;

        // Junto a una pared o un borde, aparta al enemigo hacia el lado libre.
        // El NavMesh seguira limitando el desplazamiento si ambos lados se cierran.
        var agent = other.GetComponentInParent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            Collider body = damageSource.GetComponent<Collider>();
            float bodyRadius = body != null
                ? Mathf.Max(body.bounds.extents.x, body.bounds.extents.z) : 1f;
            float clearance = bodyRadius + agent.radius + 0.25f;
            Vector3 alternate = Vector3.Lerp(forward, -outward, dashSidewaysBias).normalized;
            float preferredSpace = agent.Raycast(agent.nextPosition + preferred * clearance,
                out UnityEngine.AI.NavMeshHit preferredEdge)
                ? Vector3.Distance(agent.nextPosition, preferredEdge.position) : clearance;
            float alternateSpace = agent.Raycast(agent.nextPosition + alternate * clearance,
                out UnityEngine.AI.NavMeshHit alternateEdge)
                ? Vector3.Distance(agent.nextPosition, alternateEdge.position) : clearance;
            if (preferredSpace < clearance && alternateSpace > preferredSpace)
            {
                return alternate;
            }
        }
        return preferred;
    }

    private bool CanHit(Collider other)
    {
        return other != null && other.enabled &&
            (damageLayers.value & (1 << other.gameObject.layer)) != 0 &&
            !other.transform.IsChildOf(damageSource);
    }

    private DamageResult ApplyHit(IDamageable receiver, DamageInfo hit)
    {
        DamageResult result = receiver.TakeDamage(hit);
        if (result.WasApplied && result.Destroyed)
        {
            if (receiver is EnemyHealth enemy)
            {
                playerPoints.AddPoints(3, "eliminar " + enemy.name);
            }
            else if (receiver is DestructibleObject destructible)
            {
                playerPoints.AddPoints(1, "destruir " + destructible.name);
                playerHealth.HealOnDestruction();
            }
        }

        return result;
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

    // Unity lo llama al deshabilitar el componente y cancela cualquier golpe activo.
    private void OnDisable()
    {
        FinishAttack();
    }

    // Awake la usa para comprobar los enlaces que necesita este sistema:
    // accion de entrada, parametros y estados del Animator y dos manos tipo trigger.
    // Devuelve false y explica el problema en Console si falta alguno.
    private bool HasValidSetup()
    {
        bool hasTrigger = false;
        bool hasMovingAttack = false;
        bool hasLocomotionRate = false;
        bool hasAttackPlaybackRate = false;
        if (animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == AttackTriggerId &&
                    parameter.type == AnimatorControllerParameterType.Trigger)
                {
                    hasTrigger = true;
                }
                hasMovingAttack |= parameter.nameHash == MovingAttackId && parameter.type == AnimatorControllerParameterType.Bool;
                hasLocomotionRate |= parameter.nameHash == LocomotionRateId && parameter.type == AnimatorControllerParameterType.Float;
                hasAttackPlaybackRate |= parameter.nameHash == AttackPlaybackRateId && parameter.type == AnimatorControllerParameterType.Float;
            }
        }

        if (attackAction == null || !hasTrigger || !hasMovingAttack || !hasLocomotionRate || !hasAttackPlaybackRate ||
            !animator.HasState(0, AttackStateId) || upperBodyLayer < 0 || !animator.HasState(upperBodyLayer, UpperAttackStateId) ||
            leftHandCollider == null || rightHandCollider == null ||
            leftHandCollider == rightHandCollider ||
            !leftHandCollider.isTrigger || !rightHandCollider.isTrigger)
        {
            Debug.LogError(
                "PlayerAttack necesita Player/Attack, el Trigger Attack, el estado " +
                "Base Layer.Attack, Upper Body Attack.Attack, MovingAttack, LocomotionRate, " +
                "AttackPlaybackRate y dos colliders distintos de manos con Is Trigger.", this);
            return false;
        }

        return true;
    }
}
