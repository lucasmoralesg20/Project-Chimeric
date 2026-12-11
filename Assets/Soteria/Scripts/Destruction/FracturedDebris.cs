using UnityEngine;

// Activa la fisica de los fragmentos de un objeto roto y controla su desaparicion.
// El tiempo de vida incluye el tramo final en el que se vuelven transparentes.
[DisallowMultipleComponent]
public class FracturedDebris : MonoBehaviour
{
    [Header("Restos")]
    [SerializeField] private Rigidbody[] fragments;
    [SerializeField, Min(0.1f)] private float lifetime = 5f;

    [Header("Difuminado antes de desaparecer")]
    [SerializeField, Min(0f)] private float fadeDuration = RendererFade.DefaultDuration;
    [SerializeField] private Material standardFadeMaterial;
    [SerializeField] private Shader celFadeShader;

    [Header("Movimiento al romperse")]
    [SerializeField, Min(0f)] private float pushSpeed = 7f;
    [SerializeField, Min(0f)] private float liftSpeed = 2f;
    [SerializeField, Min(0f)] private float spreadSpeed = 1f;
    [SerializeField, Min(0f)] private float spinSpeed = 2f;

    private bool released;

    public bool IsReleased => released;
    public float Lifetime => lifetime;
    public float FadeDuration => Mathf.Min(fadeDuration, lifetime);

    // Unity lo llama una vez. Si no hay una lista asignada, busca los Rigidbody
    // de los hijos para saber que piezas debe soltar al romperse.
    private void Awake()
    {
        if (fragments == null || fragments.Length == 0)
        {
            fragments = GetComponentsInChildren<Rigidbody>(true);
        }
    }

    // DestructibleObject la llama despues de crear la version fracturada.
    // Suelta cada pieza, activa gravedad y aplica avance, elevacion, dispersion
    // y giro. Solo se permite una liberacion; despues programa el difuminado y borrado.
    public void Release(DamageInfo damage)
    {
        if (!Application.isPlaying || released)
        {
            return;
        }

        released = true;
        foreach (Rigidbody fragment in fragments)
        {
            Vector3 spread = fragment.worldCenterOfMass - damage.Point;
            spread = spread.sqrMagnitude > 0.0001f ? spread.normalized : Vector3.up;
            fragment.isKinematic = false;
            fragment.useGravity = true;
            fragment.AddForce(damage.Direction * pushSpeed + Vector3.up * liftSpeed +
                spread * spreadSpeed, ForceMode.VelocityChange);
            fragment.angularVelocity = Random.insideUnitSphere * spinSpeed;
        }

        var fade = gameObject.AddComponent<RendererFade>();
        fade.Play(lifetime, FadeDuration, celFadeShader, standardFadeMaterial);
        // El borrado elimina el grupo entero con sus colliders, aunque el
        // difuminado no llegue a ejecutarse o algun material no sea compatible.
        Destroy(gameObject, lifetime);
    }
}
