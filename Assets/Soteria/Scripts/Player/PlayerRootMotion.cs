using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class PlayerRootMotion : MonoBehaviour
{
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private Transform motionRoot;

    private Animator animator;
    private Quaternion motionRootBasis;

    private void Awake()
    {
        animator = GetComponent<Animator>();

        if (movement == null)
        {
            movement = GetComponentInParent<PlayerMovement>();
        }

        if (movement == null || motionRoot == null ||
            animator.updateMode != AnimatorUpdateMode.Fixed)
        {
            Debug.LogError(
                "PlayerRootMotion necesita PlayerMovement, la raiz del rig y " +
                "el Animator con Update Mode Fixed.", this);
            enabled = false;
            return;
        }

        // The Blender rig has a rotated bind axis relative to the Animator.
        motionRootBasis = Quaternion.Inverse(animator.transform.rotation) * motionRoot.rotation;
    }

    private void OnAnimatorMove()
    {
        if (!isActiveAndEnabled || movement == null)
        {
            return;
        }

        // Keep the Animator child at its origin. The player's Rigidbody owns travel.
        // Height and facing remain owned by gravity/jump and PlayerMovement.
        Vector3 localDelta = animator.transform.InverseTransformDirection(animator.deltaPosition);
        Vector3 worldDelta = animator.transform.TransformDirection(motionRootBasis * localDelta);
        movement.ApplyAnimationRootMotion(worldDelta);
    }
}
