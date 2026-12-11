using UnityEngine;
using UnityEngine.AI;

// Controla el ciclo de ataque del enemigo: guardia, preparacion, golpe y recuperacion.
// EnemyAttackHitbox comunica el contacto; este script decide si puede dañar al jugador.
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent), typeof(EnemyChase))]
public class EnemyAttack : MonoBehaviour
{
    // Guarding: puede perseguir; Windup: avisa del golpe; Attacking: puede hacer daño;
    // Recovery: espera antes de volver a la guardia. Solo Attacking deja de bloquear.
    public enum AttackPhase { Guarding, Windup, Attacking, Recovery }

    [Header("Ventana de contraataque")]
    [SerializeField, Min(0.1f)] private float attackRange = 3.4f;
    [SerializeField, Min(0.01f)] private float windupDuration = 0.6f;
    [SerializeField, Min(0.01f)] private float activeDuration = 0.7f;
    [SerializeField, Min(0.01f)] private float recoveryDuration = 0.8f;
    [SerializeField, Min(0.1f)] private float attackInterval = 1.8f;

    [Header("Dano al jugador")]
    [SerializeField, Min(0f)] private float damage = 10f;
    [SerializeField] private Collider attackHitbox;

    [Header("Presentacion provisional de la capsula")]
    [SerializeField] private Renderer bodyRenderer;
    [SerializeField] private Transform attackVisual;
    [SerializeField, Min(0f)] private float visualExtension = 1.6f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private EnemyChase chase;
    private EnemyKnockback knockback;
    private EnemyHealth health;
    private EnemyAnimation enemyAnimation;
    private NavMeshAgent agent;
    private Renderer attackRenderer;
    private MaterialPropertyBlock colors;
    private MaterialPropertyBlock originalColors;
    private MaterialPropertyBlock attackColors;
    private Color guardColor;
    private Vector3 restingPosition;
    private Vector3 restingScale;
    private float elapsed;
    private float nextAttackTime;
    private bool hitPlayerThisAttack;
    private Transform healthTarget;
    private PlayerHealth targetHealth;

    public AttackPhase Phase { get; private set; }
    public bool IsAttacking => isActiveAndEnabled && Phase == AttackPhase.Attacking;
    public bool BlocksMovement => isActiveAndEnabled && Phase != AttackPhase.Guarding;

    // EnemyAnimation usa este avance para sincronizar el clip con el daño real.
    public float PhaseProgress
    {
        get
        {
            float duration = Phase == AttackPhase.Windup ? windupDuration :
                Phase == AttackPhase.Attacking ? activeDuration : recoveryDuration;
            return Mathf.Clamp01(elapsed / duration);
        }
    }

    // Unity lo llama una vez para localizar persecucion, vida, empuje y navegacion.
    // Guarda el color y la forma originales del aviso visual y empieza con su
    // collider de ataque cerrado para que el enemigo no dañe estando en reposo.
    private void Awake()
    {
        chase = GetComponent<EnemyChase>();
        knockback = GetComponent<EnemyKnockback>();
        health = GetComponent<EnemyHealth>();
        enemyAnimation = GetComponent<EnemyAnimation>();
        agent = GetComponent<NavMeshAgent>();
        if (bodyRenderer == null)
        {
            bodyRenderer = GetComponent<Renderer>();
        }
        colors = new MaterialPropertyBlock();
        originalColors = new MaterialPropertyBlock();
        if (bodyRenderer != null)
        {
            bodyRenderer.GetPropertyBlock(colors);
            bodyRenderer.GetPropertyBlock(originalColors);
            guardColor = bodyRenderer.sharedMaterial.GetColor(ColorId);
        }
        if (attackVisual != null)
        {
            restingPosition = attackVisual.localPosition;
            restingScale = attackVisual.localScale;
            attackRenderer = attackVisual.GetComponent<Renderer>();
            attackColors = new MaterialPropertyBlock();
            if (attackHitbox == null)
            {
                attackHitbox = attackVisual.GetComponent<Collider>();
            }
        }
        if (attackHitbox != null)
        {
            attackHitbox.enabled = false;
        }
    }

    // Al habilitarse durante Play, vuelve a guardia y sortea una espera inicial.
    // Esa espera ayuda a que los enemigos no empiecen todos su primer golpe a la vez.
    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        SetPhase(AttackPhase.Guarding);
        nextAttackTime = Time.time + Random.Range(0.25f, Mathf.Max(0.25f, attackInterval));
    }

    // Cada frame avanza el tiempo de la fase actual y pasa a la siguiente cuando toca.
    // Mientras recibe un empuje interrumpe el golpe; sin objetivo vivo vuelve a guardia.
    // Tambien orienta al enemigo y actualiza la forma del aviso visual de ataque.
    private void Update()
    {
        if (health != null && health.IsDead)
        {
            return;
        }
        if (knockback != null && knockback.IsActive)
        {
            if (Phase == AttackPhase.Windup || Phase == AttackPhase.Attacking)
            {
                Interrupt();
            }
            return;
        }
        if (chase.Target == null || !chase.Target.gameObject.activeInHierarchy || TargetIsDead())
        {
            SetPhase(AttackPhase.Guarding);
            return;
        }

        if (Phase == AttackPhase.Windup || Phase == AttackPhase.Recovery)
        {
            FaceTarget();
        }
        elapsed += Time.deltaTime;
        // El ciclo normal es guardia -> preparacion -> golpe -> recuperacion -> guardia.
        switch (Phase)
        {
            case AttackPhase.Guarding:
                TryBeginAttack();
                break;
            case AttackPhase.Windup:
                if (elapsed >= windupDuration)
                    SetPhase(AttackPhase.Attacking);
                break;
            case AttackPhase.Attacking:
                if (elapsed >= activeDuration)
                    SetPhase(AttackPhase.Recovery);
                break;
            case AttackPhase.Recovery:
                if (elapsed >= recoveryDuration)
                {
                    SetPhase(AttackPhase.Guarding);
                    nextAttackTime = Time.time + attackInterval;
                }
                break;
        }
        UpdateAttackVisual();
    }

    // Update la llama estando en guardia. Comprueba la espera entre ataques,
    // distancia, altura y que haya suelo navegable sin un borde que corte el avance.
    // Si acepta el ataque, detiene la ruta y entra en preparacion; devuelve true.
    public bool TryBeginAttack()
    {
        if (!Application.isPlaying || !isActiveAndEnabled ||
            Phase != AttackPhase.Guarding || Time.time < nextAttackTime ||
            (health != null && health.IsDead) ||
            (knockback != null && knockback.IsActive) ||
            chase.Target == null || !chase.Target.gameObject.activeInHierarchy ||
            TargetIsDead() ||
            !agent.enabled || !agent.isOnNavMesh)
        {
            return false;
        }
        Vector3 offset = chase.Target.position - transform.position;
        if (Mathf.Abs(offset.y) > 2f)
        {
            return false;
        }
        offset.y = 0f;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        if (offset.sqrMagnitude > attackRange * attackRange ||
            !NavMesh.SamplePosition(chase.Target.position, out NavMeshHit floor, 4f, filter) ||
            agent.Raycast(floor.position, out _))
        {
            return false;
        }
        agent.ResetPath();
        agent.isStopped = true;
        SetPhase(AttackPhase.Windup);
        if (enemyAnimation != null)
        {
            enemyAnimation.PlayAttack();
        }
        return true;
    }

    // Cancela la accion actual y entra en recuperacion. EnemyHealth la llama
    // al recibir daño en vida; Update tambien la usa si un empuje corta el golpe.
    public void Interrupt()
    {
        if (isActiveAndEnabled)
        {
            SetPhase(AttackPhase.Recovery);
        }
    }

    // EnemyAttackHitbox la llama al tocar un collider. Solo intenta dañar al jugador
    // perseguido durante la fase Attacking y permite un contacto por ataque.
    // El contacto se consume aunque la inmunidad temporal del jugador rechace el daño.
    // Devuelve true unicamente si PlayerHealth llego a aceptar daño.
    public bool TryDamageTarget(Collider other)
    {
        if (!IsAttacking || hitPlayerThisAttack || Time.timeScale <= 0f || damage <= 0f ||
            attackHitbox == null || !attackHitbox.enabled || other == null ||
            !other.enabled || other.isTrigger || chase.Target == null)
        {
            return false;
        }
        PlayerHealth receiver = other.GetComponentInParent<PlayerHealth>();
        if (receiver == null || receiver.transform != chase.Target)
        {
            return false;
        }

        // Un solo contacto resuelve el golpe, incluso durante la inmunidad breve.
        hitPlayerThisAttack = true;
        Vector3 direction = receiver.transform.position - transform.position;
        direction.y = 0f;
        Vector3 point = other.ClosestPoint(attackHitbox.bounds.center);
        return receiver.TakeDamage(new DamageInfo(damage, point, direction, gameObject)).WasApplied;
    }

    // Comprueba si el jugador perseguido esta muerto. Guarda su PlayerHealth
    // y solo lo vuelve a buscar cuando cambia el objetivo de la persecucion.
    private bool TargetIsDead()
    {
        if (healthTarget != chase.Target)
        {
            healthTarget = chase.Target;
            targetHealth = healthTarget != null ? healthTarget.GetComponent<PlayerHealth>() : null;
        }
        return targetHealth != null && targetHealth.IsDead;
    }

    // Cambia la fase, reinicia su contador y ajusta lo que el jugador ve.
    // Abre el collider de daño solo en Attacking y colorea preparacion/golpe;
    // EnemyShield consulta esa misma fase para saber cuando debe bajar el escudo.
    private void SetPhase(AttackPhase phase)
    {
        Phase = phase;
        elapsed = 0f;
        if (phase == AttackPhase.Attacking)
        {
            hitPlayerThisAttack = false;
        }
        if (attackHitbox != null)
        {
            attackHitbox.enabled = phase == AttackPhase.Attacking;
        }
        Color color = phase == AttackPhase.Windup ? new Color(1f, 0.55f, 0.12f) :
            phase == AttackPhase.Attacking ? new Color(1f, 0.15f, 0.1f) : guardColor;
        if (bodyRenderer != null)
        {
            colors.SetColor(ColorId, color);
            bodyRenderer.SetPropertyBlock(colors);
        }
        if (attackRenderer != null)
        {
            attackColors.SetColor(ColorId, color);
            attackRenderer.SetPropertyBlock(attackColors);
        }
        if (attackVisual != null)
        {
            attackVisual.gameObject.SetActive(phase == AttackPhase.Windup || phase == AttackPhase.Attacking);
            UpdateAttackVisual();
        }
    }

    // Estira y adelanta el aviso de ataque durante el golpe, y luego lo recoge.
    // Usa el tiempo de la fase para que la extension aumente y disminuya suavemente.
    private void UpdateAttackVisual()
    {
        if (attackVisual == null)
        {
            return;
        }
        float extension = Phase == AttackPhase.Attacking
            ? Mathf.Sin(Mathf.Clamp01(elapsed / activeDuration) * Mathf.PI) * visualExtension : 0f;
        attackVisual.localPosition = restingPosition + Vector3.forward * (extension * 0.5f);
        attackVisual.localScale = restingScale + Vector3.forward * extension;
    }

    // Gira hacia el jugador sobre el eje vertical, sin inclinar al enemigo.
    // Update la usa durante preparacion y recuperacion, a la velocidad del agente.
    private void FaceTarget()
    {
        Vector3 direction = chase.Target.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), agent.angularSpeed * Time.deltaTime);
        }
    }

    // Al deshabilitarse, cierra el daño, devuelve el color original al cuerpo
    // y restaura y oculta el aviso de ataque para no dejar efectos activos.
    private void OnDisable()
    {
        Phase = AttackPhase.Guarding;
        if (attackHitbox != null)
        {
            attackHitbox.enabled = false;
        }
        if (colors == null)
        {
            return;
        }
        if (bodyRenderer != null)
        {
            bodyRenderer.SetPropertyBlock(originalColors);
        }
        if (attackVisual != null)
        {
            attackVisual.localPosition = restingPosition;
            attackVisual.localScale = restingScale;
            attackVisual.gameObject.SetActive(false);
        }
    }
}
