using UnityEngine;

// Lleva el desplazamiento de la animacion al movimiento fisico del jugador.
// Root motion significa que el propio clip propone un avance, como el de un golpe.
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class PlayerRootMotion : MonoBehaviour
{
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private Transform motionRoot;

    private Animator animator;
    private Quaternion motionRootBasis;

    // Unity lo llama una vez para buscar Animator y PlayerMovement, comprobar
    // la raiz del rig y exigir animacion en pasos de fisica (Update Mode Fixed).
    // Guarda la diferencia de orientacion entre el modelo y el Animator.
    private void Awake()
    {
        animator = GetComponent<Animator>();

        if (movement == null)
        {
            movement = GetComponentInParent<PlayerMovement>();
        }

        if (movement == null || animator.updateMode != AnimatorUpdateMode.Fixed)
        {
            Debug.LogError(
                "PlayerRootMotion necesita PlayerMovement y el Animator con Update Mode Fixed.", this);
            enabled = false;
            return;
        }

        // El rig de Blender tiene un eje girado respecto al Animator; se guarda
        // esa diferencia para convertir correctamente el avance del clip.
        motionRootBasis = Quaternion.Inverse(animator.transform.rotation) * motionRoot.rotation;
    }

    // Los clips de caminar y correr llaman a este evento cuando una pata se apoya.
    public void PlayFootstep(AnimationEvent step)
    {
        if (!isActiveAndEnabled || !step.isFiredByAnimator || !movement.IsGrounded ||
            movement.IsDashMovementActive || movement.MovementVelocity.sqrMagnitude < 0.01f ||
            Time.timeScale <= 0f)
        {
            return;
        }

        AnimatorStateInfo locomotion = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);
        if (step.animatorStateInfo.fullPathHash == locomotion.fullPathHash)
        {
            AudioManager.PlaySfx("QuimeraStep", movement.GroundPosition);
        }
    }

    // Unity la llama al evaluar el movimiento de la animacion. Convierte el avance
    // del clip a la orientacion correcta y lo entrega a PlayerMovement, que decide
    // si debe sumarlo al Rigidbody. No mueve directamente al hijo visual.
    private void OnAnimatorMove()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        // El Rigidbody controla el desplazamiento real. La altura sigue dependiendo
        // del salto/gravedad, y la orientacion la decide PlayerMovement.
        Vector3 localDelta = animator.transform.InverseTransformDirection(animator.deltaPosition);
        Vector3 worldDelta = animator.transform.TransformDirection(motionRootBasis * localDelta);
        movement.ApplyAnimationRootMotion(worldDelta);
    }
}
