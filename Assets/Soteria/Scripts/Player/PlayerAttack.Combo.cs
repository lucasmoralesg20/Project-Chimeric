using System;
using UnityEngine;
using UnityEngine.Serialization;

public partial class PlayerAttack
{
    [Serializable]
    private class ComboTiming
    {
        [Tooltip("Desde qué punto del golpe actual se acepta el siguiente clic. 0,25 equivale al 25 %.")]
        [Range(0f, 1f)] public float inputStart;
        [Tooltip("Cuándo se puede iniciar el siguiente golpe. Debe quedar después del último impacto.")]
        [Range(0f, 1f)] public float transitionStart;
        [Tooltip("Segundos que tarda el Animator en mezclar las dos poses.")]
        [Min(0.01f)] public float blendSeconds;

        public ComboTiming(float inputStart, float transitionStart, float blendSeconds)
        {
            this.inputStart = inputStart;
            this.transitionStart = transitionStart;
            this.blendSeconds = blendSeconds;
        }
    }

    [Header("Combos")]
    [SerializeField, InspectorName("Light 1 → Light 2")]
    private ComboTiming light1ToLight2 = new ComboTiming(0.15f, 0.74f, 0.16f);
    [SerializeField, InspectorName("Light 2 → Light 3")]
    private ComboTiming light2ToLight3 = new ComboTiming(0.28f, 0.74f, 0.12f);
    [SerializeField, InspectorName("Light 3 → Heavy 3")]
    private ComboTiming light3ToHeavy3 = new ComboTiming(0.24f, 0.60f, 0.20f);
    [SerializeField, InspectorName("Heavy 1 → Heavy 2")]
    private ComboTiming heavy1ToHeavy2 = new ComboTiming(0.40f, 0.74f, 0.18f);
    [Tooltip("Tiempo adicional para encadenar después de completar el retorno a locomoción.")]
    [SerializeField, Min(0f)] private float comboInputGraceSeconds = 0.12f;
    [FormerlySerializedAs("lightEntryBlendSeconds")]
    [SerializeField, Min(0.01f)] private float attackEntryBlendSeconds = 0.09f;

    // Se guarda un solo clic con los tiempos del enlace que lo aceptó.
    private (AttackStep step, ComboTiming timing) queuedAttack;
    private AttackStep lastComboAttack;
    private float comboInputDeadline;

    private bool StartComboOrFirstAttack(bool heavy, bool inAir)
    {
        var lateAttack = GetComboContinuation(lastComboAttack, heavy, inAir);
        if (lateAttack.step != AttackStep.None && Time.time < comboInputDeadline && CanContinueAfterAttack() &&
            animator.HasState(0, StateId(lateAttack.step)))
        {
            return StartAttack(lateAttack.step, lateAttack.timing.blendSeconds);
        }

        AttackStep firstAttack = heavy ? AttackStep.Heavy1 : AttackStep.Light1;
        return StartAttack(firstAttack, attackEntryBlendSeconds);
    }

    private bool TryQueueAttack(bool heavy, bool inAir)
    {
        var next = GetComboContinuation(currentAttack, heavy, inAir);
        if (next.step == AttackStep.None || queuedAttack.step != AttackStep.None ||
            !animator.HasState(0, StateId(next.step)) || !ReadComboProgress(out float progress, out _) ||
            progress < next.timing.inputStart)
        {
            return false;
        }

        queuedAttack = next;
        return true;
    }

    // Cada ruta indica qué golpe sigue y qué tiempos usar en ambas capas del Animator.
    private (AttackStep step, ComboTiming timing) GetComboContinuation(AttackStep source, bool heavy, bool inAir)
    {
        switch (source)
        {
            case AttackStep.Light1 when !heavy:
                return (AttackStep.Light2, light1ToLight2);
            case AttackStep.Light2 when !heavy && !inAir:
                return (AttackStep.Light3, light2ToLight3);
            case AttackStep.Light3 when heavy && !inAir:
                return (AttackStep.Heavy3, light3ToHeavy3);
            case AttackStep.Heavy1 when heavy && !inAir:
                return (AttackStep.Heavy2, heavy1ToHeavy2);
            default:
                return default;
        }
    }

    private bool ReadComboProgress(out float progress, out bool returningToLocomotion)
    {
        int layer = AttackLayer;
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(layer);
        progress = state.normalizedTime;
        returningToLocomotion = false;
        if (state.fullPathHash != CurrentAttackStateId)
        {
            return false;
        }

        if (!animator.IsInTransition(layer))
        {
            return true;
        }

        int destination = animator.GetNextAnimatorStateInfo(layer).fullPathHash;
        returningToLocomotion = movingAttack ? destination == UpperIdleStateId : IsLocomotionState(destination);
        return returningToLocomotion;
    }

    private bool CanContinueAfterAttack()
    {
        if (aerialCombat.CanAttackInAir)
        {
            return true;
        }

        if (movement.IsJumping || movement.IsDashing)
        {
            return false;
        }

        AnimatorStateInfo state = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        return IsLocomotionState(state.fullPathHash);
    }

    private static bool IsLocomotionState(int state)
    {
        return state == IdleStateId || state == WalkStateId || state == SprintStateId;
    }

    private void PlayQueuedAttack()
    {
        if (queuedAttack.step == AttackStep.None || Time.timeScale <= 0f ||
            (movement.IsJumping && (!CanUseInAir(queuedAttack.step) || !aerialCombat.CanAttackInAir)) ||
            !ReadComboProgress(out float progress, out bool returningToLocomotion) ||
            (!returningToLocomotion && progress < queuedAttack.timing.transitionStart))
        {
            return;
        }

        var next = queuedAttack;
        queuedAttack = default;
        StartAttack(next.step, next.timing.blendSeconds);
    }

    private static bool IsLight(AttackStep step)
    {
        return step == AttackStep.Light1 || step == AttackStep.Light2 || step == AttackStep.Light3;
    }

    private static bool CanUseInAir(AttackStep step)
    {
        return step == AttackStep.Light1 || step == AttackStep.Light2;
    }
}
