using UnityEngine;

public partial class PlayerAttack
{
    [Header("Animación del torso")]
    [SerializeField, Min(0.01f)] private float upperBodyBlendDuration = 0.08f;

    private static readonly int AttackTriggerId = Animator.StringToHash("Attack");
    private static readonly int AttackTagId = Animator.StringToHash("Attack");
    private static readonly int JumpTagId = Animator.StringToHash("Jump");
    private static readonly int MovingAttackId = Animator.StringToHash("MovingAttack");
    private static readonly int SprintingId = Animator.StringToHash("Sprinting");
    private static readonly int LocomotionRateId = Animator.StringToHash("LocomotionRate");
    private static readonly int AttackPlaybackRateId = Animator.StringToHash("AttackPlaybackRate");
    private static readonly int UpperIdleStateId = Animator.StringToHash("Upper Body Attack.Empty");
    private static readonly int IdleStateId = Animator.StringToHash("Base Layer.Idle");
    private static readonly int WalkStateId = Animator.StringToHash("Base Layer.Walk");
    private static readonly int SprintStateId = Animator.StringToHash("Base Layer.Sprint");
    private const string UpperBodyLayerName = "Upper Body Attack";
    private const float AttackStartTimeout = 1f;

    private int upperBodyLayer = -1;
    private bool attackStateEntered;
    private float attackStartDeadline;

    private int AttackLayer => movingAttack ? upperBodyLayer : 0;
    private int CurrentAttackStateId => StateId(currentAttack, movingAttack);

    private static int StateId(AttackStep step, bool upperBody = false)
    {
        return Animator.StringToHash((upperBody ? UpperBodyLayerName + "." : "Base Layer.") + step);
    }

    private void PlayAttackAnimation(AttackStep step, float blendSeconds)
    {
        if (movingAttack && !aerialLightAttack && IsLayerStateTagged(0, AttackTagId))
        {
            // Si el golpe anterior ocupaba el cuerpo entero, libera las piernas al encadenar.
            int locomotionState = animator.GetBool(SprintingId) ? SprintStateId : WalkStateId;
            animator.CrossFadeInFixedTime(locomotionState, blendSeconds, 0, 0f);
        }

        if (step == AttackStep.Heavy1)
        {
            animator.ResetTrigger(AttackTriggerId);
            animator.SetTrigger(AttackTriggerId);
        }
        else
        {
            animator.CrossFadeInFixedTime(CurrentAttackStateId, blendSeconds, AttackLayer, 0f);
        }
    }

    // El ataque acaba al salir de su estado o si el Animator nunca llegó a entrar.
    private void UpdateAttackState()
    {
        if (!IsAttacking)
        {
            return;
        }

        // La capa base confirma el salto o la caida. En ese caso, el torso deja
        // de atacar para que pueda verse la animacion de cuerpo completo.
        if (!aerialLightAttack && (movingAttack || currentAttack != AttackStep.Heavy1) && IsLayerStateTagged(0, JumpTagId))
        {
            FinishAttack();
            return;
        }

        if (animator.isActiveAndEnabled && IsCurrentAttackStateActive())
        {
            attackStateEntered = true;
        }
        else if (!animator.isActiveAndEnabled || attackStateEntered ||
                 Time.time >= attackStartDeadline)
        {
            bool completed = animator.isActiveAndEnabled && attackStateEntered && CanContinueAfterAttack();
            var bufferedAttack = queuedAttack;
            FinishAttack(completed);
            if (completed && bufferedAttack.step != AttackStep.None)
            {
                StartAttack(bufferedAttack.step, bufferedAttack.timing.blendSeconds);
            }
        }
    }

    private bool IsCurrentAttackStateActive()
    {
        int layer = AttackLayer;
        int expected = CurrentAttackStateId;
        return animator.GetCurrentAnimatorStateInfo(layer).fullPathHash == expected ||
            (animator.IsInTransition(layer) && animator.GetNextAnimatorStateInfo(layer).fullPathHash == expected);
    }

    private bool IsAttackStateActive()
    {
        return IsLayerStateTagged(0, AttackTagId) || IsLayerStateTagged(upperBodyLayer, AttackTagId);
    }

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

    // La capa del torso se mezcla con la locomoción para dejar libres las piernas.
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

    private void FinishAttackAnimation(bool blendOutUpperBody)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            return;
        }

        animator.ResetTrigger(AttackTriggerId);
        if (upperBodyLayer >= 0)
        {
            animator.SetBool(MovingAttackId, false);
            if (!blendOutUpperBody)
            {
                animator.SetLayerWeight(upperBodyLayer, 0f);
            }
        }
    }

    private bool HasValidAttackSetup()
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

        if (!hasTrigger || !hasMovingAttack || !hasLocomotionRate || !hasAttackPlaybackRate ||
            !animator.HasState(0, StateId(AttackStep.Light1)) ||
            !animator.HasState(0, StateId(AttackStep.Light2)) ||
            !animator.HasState(0, StateId(AttackStep.Light3)) ||
            !animator.HasState(0, StateId(AttackStep.Heavy1)) ||
            upperBodyLayer < 0 || !animator.HasState(upperBodyLayer, StateId(AttackStep.Heavy1, upperBody: true)) ||
            leftHandCollider == rightHandCollider ||
            !leftHandCollider.isTrigger || !rightHandCollider.isTrigger)
        {
            Debug.LogError(
                "PlayerAttack necesita los estados Light1, Light2, Light3 y Heavy1, " +
                "los parámetros de ataque del Animator y dos colliders trigger distintos para las manos.", this);
            return false;
        }

        return true;
    }
}
