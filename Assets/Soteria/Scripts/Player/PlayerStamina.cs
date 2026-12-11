using System;
using UnityEngine;

// Mantiene una reserva de energia compartida por sprint, dash y ataque.
// Los otros scripts piden gastar; este controla cuanto queda y cuando se recupera.
[DisallowMultipleComponent]
public class PlayerStamina : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maxStamina = 100f;
    [SerializeField, Min(0f)] private float regenerationPerSecond = 20f;
    [Tooltip("Espera desde el ultimo gasto antes de recuperar stamina.")]
    [SerializeField, Min(0f)] private float regenerationDelay = 1f;

    private PlayerHealth health;
    private float regenerationStartsAt;

    public float CurrentStamina { get; private set; }
    public float MaxStamina => maxStamina;
    // Avisa de la reserva actual y maxima. StaminaUI escucha este evento para dibujarla.
    public event Action<float, float> StaminaChanged;

    // Unity lo llama una vez. Busca la vida para detectar la muerte y empieza
    // con toda la stamina configurada en el Inspector.
    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        CurrentStamina = maxStamina;
    }

    // Al habilitarse, envia la reserva actual a la interfaz que este escuchando.
    private void OnEnable()
    {
        StaminaChanged?.Invoke(CurrentStamina, maxStamina);
    }

    // Cada frame recupera stamina segun el tiempo transcurrido. Espera el retraso
    // desde el ultimo gasto y deja de recuperar al estar lleno o muerto.
    private void Update()
    {
        if ((health != null && health.IsDead) || Time.time < regenerationStartsAt ||
            CurrentStamina >= maxStamina)
        {
            return;
        }

        SetStamina(CurrentStamina + regenerationPerSecond * Time.deltaTime);
    }

    // Intenta pagar un coste completo, como el del dash. Si no alcanza, devuelve
    // false y no gasta nada. Si alcanza, lo descuenta una vez y devuelve true.
    public bool TrySpend(float amount)
    {
        if (!CanUse(amount) || CurrentStamina < amount)
        {
            return false;
        }
        Spend(amount);
        return true;
    }

    // Permite iniciar el ataque con cualquier reserva positiva y cobra hasta el coste.
    // Ejemplo: si quedan 3 y el ataque cuesta 10, gasta 3 y devuelve true.
    // Con reserva cero devuelve false, por lo que no se inicia el ataque.
    public bool TrySpendUpTo(float amount)
    {
        if (!CanUse(amount) || CurrentStamina <= 0f)
        {
            return false;
        }
        Spend(Mathf.Min(amount, CurrentStamina));
        return true;
    }

    // Cobra un gasto continuo, como el sprint de este paso de fisica. Si no queda
    // suficiente, consume el resto y devuelve false para avisar del agotamiento.
    // Se diferencia de TrySpend porque si puede dejar la reserva a cero al fallar.
    public bool TryDrain(float amount)
    {
        if (!CanUse(amount) || (amount > 0f && CurrentStamina <= 0f))
        {
            return false;
        }
        bool enough = CurrentStamina >= amount;
        Spend(Mathf.Min(amount, CurrentStamina));
        return enough;
    }

    // Comprueba las condiciones comunes antes de gastar: estar jugando, componente
    // habilitado, jugador vivo, sin pausa y cantidad numerica valida no negativa.
    private bool CanUse(float amount)
    {
        return Application.isPlaying && isActiveAndEnabled && Time.timeScale > 0f &&
            (health == null || !health.IsDead) && amount >= 0f &&
            !float.IsNaN(amount) && !float.IsInfinity(amount);
    }

    // Los metodos de gasto la llaman tras aceptar la peticion. Descuenta la cantidad
    // y retrasa la regeneracion hasta que pase el tiempo configurado sin otro gasto.
    private void Spend(float amount)
    {
        if (amount <= 0f)
        {
            return;
        }
        regenerationStartsAt = Time.time + regenerationDelay;
        SetStamina(CurrentStamina - amount);
    }

    // Cambia la reserva sin permitir valores menores que cero ni mayores al maximo.
    // Solo emite StaminaChanged cuando la cantidad cambia realmente.
    private void SetStamina(float value)
    {
        float next = Mathf.Clamp(value, 0f, maxStamina);
        if (next == CurrentStamina)
        {
            return;
        }
        CurrentStamina = next;
        StaminaChanged?.Invoke(CurrentStamina, maxStamina);
    }

    // Rellena la reserva durante Play desde el menu del componente.
    // Sirve para recuperarla manualmente y permite regenerar sin otra espera.
    [ContextMenu("Restore Full Stamina")]
    public void RestoreFullStamina()
    {
        if (Application.isPlaying)
        {
            regenerationStartsAt = Time.time;
            SetStamina(maxStamina);
        }
    }
    public void IncreaseMaxStamina(float amount)
    {
        maxStamina += amount;
        SetStamina(CurrentStamina + amount);
    }
    public void IncreaseStaminaRegen(float amount)
    {
        regenerationPerSecond += amount;
    }
}
