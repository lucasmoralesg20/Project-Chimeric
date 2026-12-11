using UnityEngine;
using UnityEngine.AI;

// La navegacion mueve al enemigo y EnemyAttack decide cuando hace daño.
// Este script muestra esas decisiones con las animaciones del soldado.
public class EnemyAnimation : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private AnimationClip deathClip;
    [SerializeField] private float walkReferenceSpeed = 2.7f;

    [Header("Fundido al final de la muerte")]
    [SerializeField] private float deathFadeDuration = RendererFade.DefaultDuration;
    [SerializeField] private Shader deathFadeShader;

    [Header("Momento del contacto dentro de cada animacion (0 a 1)")]
    [SerializeField] private float attackAWindupEnd = 0.25f;
    [SerializeField] private float attackAActiveEnd = 0.65f;
    [SerializeField] private float attackBWindupEnd = 0.25f;
    [SerializeField] private float attackBActiveEnd = 0.65f;

    private EnemyAttack attack;
    private EnemyChase chase;
    private EnemyHealth health;
    private NavMeshAgent agent;
    private bool useSecondAttack;
    private bool attackInProgress;

    public float DeathDuration => deathClip.length;

    private void Awake()
    {
        attack = GetComponent<EnemyAttack>();
        chase = GetComponent<EnemyChase>();
        health = GetComponent<EnemyHealth>();
        agent = GetComponent<NavMeshAgent>();
    }

    private void OnEnable()
    {
        useSecondAttack = true; // Al invertirlo, el primer ataque usa Attack_A.
        StopAttackAnimation();
        animator.ResetTrigger("Impact");
        animator.SetBool("Dead", false);
    }

    private void Update()
    {
        if (health.IsDead)
        {
            return;
        }

        if (attackInProgress)
        {
            if (attack.Phase == EnemyAttack.AttackPhase.Guarding)
            {
                StopAttackAnimation();
            }
            else
            {
                UpdateAttackTime(attack.Phase);
            }
        }

        UpdateMovementAnimation();
    }

    // Como en Abril y Joan, el Animator recibe parametros que describen el movimiento.
    private void UpdateMovementAnimation()
    {
        if (attack.BlocksMovement || !agent.isOnNavMesh || agent.isStopped)
        {
            animator.SetBool("IsMoving", false);
            animator.SetFloat("TurnAngle", 0f);
            return;
        }

        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        bool isMoving = speed > 0.15f;
        animator.SetBool("IsMoving", isMoving);

        if (isMoving)
        {
            animator.SetFloat("WalkRate", Mathf.Clamp(speed / walkReferenceSpeed, 0.5f, 2.5f));
        }

        float turnAngle = 0f;
        if (!isMoving && chase.Target != null)
        {
            Vector3 direction = chase.Target.position - transform.position;
            direction.y = 0f;
            turnAngle = Vector3.SignedAngle(transform.forward, direction, Vector3.up);
        }
        animator.SetFloat("TurnAngle", turnAngle);
    }

    // EnemyAttack la llama una vez, justo cuando empieza la preparacion.
    public void PlayAttack()
    {
        useSecondAttack = !useSecondAttack;
        attackInProgress = true;
        animator.SetBool("SecondAttack", useSecondAttack);
        animator.SetBool("AttackInProgress", true);
        animator.SetFloat("AttackTime", 0f);
        animator.SetTrigger("Attack");
    }

    // Cada tramo del clip sigue el progreso de su fase real. Asi el martillo
    // solo recorre el golpe mientras EnemyAttack tiene abierto el collider.
    private void UpdateAttackTime(EnemyAttack.AttackPhase phase)
    {
        float windupEnd = useSecondAttack ? attackBWindupEnd : attackAWindupEnd;
        float activeEnd = useSecondAttack ? attackBActiveEnd : attackAActiveEnd;
        float progress = attack.PhaseProgress;
        float time;
        if (phase == EnemyAttack.AttackPhase.Windup)
        {
            time = Mathf.Lerp(0f, windupEnd, progress);
        }
        else if (phase == EnemyAttack.AttackPhase.Attacking)
        {
            time = Mathf.Lerp(windupEnd, activeEnd, progress);
        }
        else
        {
            time = Mathf.Lerp(activeEnd, 1f, progress);
        }
        animator.SetFloat("AttackTime", time);
    }

    // EnemyHealth la llama tanto al bloquear como al recibir daño en vida.
    public void PlayImpact()
    {
        StopAttackAnimation();
        animator.SetTrigger("Impact");
    }

    // La vida y el spawner resuelven la muerte al instante. El objeto queda
    // unos segundos solo para que se vea la caida, sin navegar ni hacer daño.
    public void PlayDeath()
    {
        StopAttackAnimation();
        animator.SetBool("Dead", true);

        // El cuerpo, el martillo y el escudo son hijos del modelo animado.
        var fade = animator.gameObject.AddComponent<RendererFade>();
        fade.Play(DeathDuration, deathFadeDuration, deathFadeShader);
    }

    private void StopAttackAnimation()
    {
        attackInProgress = false;
        animator.SetBool("AttackInProgress", false);
        animator.ResetTrigger("Attack");
    }
}
