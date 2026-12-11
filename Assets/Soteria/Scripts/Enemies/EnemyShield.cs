using UnityEngine;

// Mantiene la resistencia del escudo y su apariencia al bloquear o bajar la guardia.
// EnemyHealth le pregunta si puede absorber cada golpe antes de quitar vida.
[DisallowMultipleComponent]
public class EnemyShield : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maximumDurability = 20f;
    [SerializeField] private Transform shieldVisual;
    [SerializeField] private bool animateLowering = true;
    [SerializeField] private Vector3 loweredOffset = new Vector3(0f, -0.7f, 0f);
    [SerializeField] private Vector3 loweredRotation = new Vector3(0f, 0f, -45f);

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private EnemyAttack attack;
    private Renderer shieldRenderer;
    private Vector3 guardPosition;
    private Quaternion guardRotation;
    private Color guardColor;
    private MaterialPropertyBlock colors;
    private MaterialPropertyBlock originalColors;
    private float flashUntil;

    public float CurrentDurability { get; private set; }
    public float MaximumDurability => maximumDurability;
    public bool IsBroken => CurrentDurability <= 0f;
    // Bloquea mientras este habilitado, no este roto y el enemigo no este golpeando.
    // Actualmente no comprueba desde que direccion llega el ataque.
    public bool IsBlocking => isActiveAndEnabled && !IsBroken &&
        (attack == null || !attack.IsAttacking);

    // Unity lo llama una vez. Busca el ataque y guarda posicion, giro y color
    // de la guardia para poder bajar el escudo y devolverlo despues a su sitio.
    private void Awake()
    {
        attack = GetComponent<EnemyAttack>();
        if (shieldVisual == null)
        {
            return;
        }
        guardPosition = shieldVisual.localPosition;
        guardRotation = shieldVisual.localRotation;
        shieldRenderer = shieldVisual.GetComponentInChildren<Renderer>();
        if (shieldRenderer != null)
        {
            colors = new MaterialPropertyBlock();
            originalColors = new MaterialPropertyBlock();
            shieldRenderer.GetPropertyBlock(colors);
            shieldRenderer.GetPropertyBlock(originalColors);
            guardColor = shieldRenderer.sharedMaterial.GetColor(ColorId);
        }
    }

    // Al habilitarse durante Play, rellena la resistencia, muestra el escudo
    // y lo coloca en su posicion original de guardia.
    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        CurrentDurability = maximumDurability;
        flashUntil = 0f;
        if (shieldVisual != null)
        {
            shieldVisual.gameObject.SetActive(true);
            shieldVisual.SetLocalPositionAndRotation(guardPosition, guardRotation);
        }
    }

    // EnemyHealth la llama para intentar bloquear un golpe. Si puede, descuenta
    // resistencia, activa un destello y oculta el escudo si se rompe.
    // Devuelve true si absorbio el golpe y entrega el resultado mediante result;
    // el daño sobrante de la rotura no se transfiere a la vida.
    public bool TryAbsorb(DamageInfo damage, out DamageResult result)
    {
        result = default;
        if (!Application.isPlaying || !IsBlocking || damage.Amount <= 0f ||
            float.IsNaN(damage.Amount) || float.IsInfinity(damage.Amount))
        {
            return false;
        }

        float applied = Mathf.Min(CurrentDurability, damage.Amount);
        CurrentDurability = Mathf.Max(0f, CurrentDurability - applied);
        flashUntil = Time.time + 0.12f;
        if (IsBroken && shieldVisual != null)
        {
            shieldVisual.gameObject.SetActive(false);
        }
        // El golpe absorbido cuenta para el registro de la mano, aunque no quite vida.
        result = new DamageResult(0f, false, applied, IsBroken);
        return true;
    }

    // Cada frame baja suavemente el escudo durante la fase activa del ataque
    // y lo sube el resto del tiempo. Tambien muestra el destello breve al bloquear.
    // Un escudo roto deja de actualizarse y permanece oculto.
    private void Update()
    {
        if (shieldVisual == null || IsBroken)
        {
            return;
        }
        bool lowered = animateLowering && attack != null && attack.IsAttacking;
        Vector3 position = guardPosition + (lowered ? loweredOffset : Vector3.zero);
        Quaternion rotation = guardRotation *
            (lowered ? Quaternion.Euler(loweredRotation) : Quaternion.identity);
        float blend = 1f - Mathf.Exp(-18f * Time.deltaTime);
        shieldVisual.localPosition = Vector3.Lerp(shieldVisual.localPosition, position, blend);
        shieldVisual.localRotation = Quaternion.Slerp(shieldVisual.localRotation, rotation, blend);
        if (shieldRenderer != null)
        {
            colors.SetColor(ColorId, Time.time < flashUntil ? Color.cyan : guardColor);
            shieldRenderer.SetPropertyBlock(colors);
        }
    }

    // Al deshabilitarse, devuelve la posicion, el giro y el color originales
    // para no dejar aplicada una reaccion visual parcial.
    private void OnDisable()
    {
        if (originalColors == null)
        {
            return;
        }
        if (shieldVisual != null)
        {
            shieldVisual.SetLocalPositionAndRotation(guardPosition, guardRotation);
        }
        if (shieldRenderer != null)
        {
            shieldRenderer.SetPropertyBlock(originalColors);
        }
    }
}
