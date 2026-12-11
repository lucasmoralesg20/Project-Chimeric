using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

// Controla el objetivo que sigue Cinemachine y el giro con el raton.
// Al crecer la quimera, sube el objetivo y aumenta la distancia suavemente.
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Transform pitchPivot;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private CinemachineThirdPersonFollow thirdPersonFollow;

    [SerializeField] private Vector3 followOffset = new Vector3(0f, 2.5f, 0f);
    [SerializeField] private float cameraDistance = 10f;
    [SerializeField] private float growthSmoothTime = 0.65f;
    [SerializeField] private float mouseSensitivity = 0.15f;
    [SerializeField] private float minPitch = -35f;
    [SerializeField] private float maxPitch = 70f;

    private InputAction lookAction;
    private float yaw;
    private float pitch = 15f;
    private float initialPlayerScale;
    private float currentScale = 1f;
    private float scaleVelocity;

    // Unity lo llama una vez. Busca la accion Player/Look y conserva el giro
    // horizontal inicial del objeto para empezar desde la orientacion de la escena.
    private void Awake()
    {
        lookAction = playerInput.actions.FindAction("Player/Look", true);
        yaw = transform.eulerAngles.y;
        initialPlayerScale = target.lossyScale.y;
    }

    // Al habilitar la camara, captura y oculta el cursor para poder mirar con el raton.
    private void OnEnable()
    {
        LockCursor();
    }

    // Al deshabilitarla, libera y muestra el cursor para poder usar las ventanas.
    private void OnDisable()
    {
        UnlockCursor();
    }

    // Primero prepara el objetivo para que Cinemachine lo lea en LateUpdate.
    // Despues lee el raton y acumula los angulos de mirada, limitando el vertical.
    // Escape libera el cursor; un clic izquierdo vuelve a capturarlo.
    // Mientras el cursor esta libre, no actualiza la direccion de mirada.
    private void Update()
    {
        UpdateFraming();

        if (Time.timeScale == 0f)
        {
            return;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            UnlockCursor();
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                LockCursor();
            }

            return;
        }

        Vector2 lookInput = lookAction.ReadValue<Vector2>();

        yaw += lookInput.x * mouseSensitivity;
        pitch -= lookInput.y * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        pitchPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    // Compara el tamaño actual con el inicial. Un crecimiento del 10 % aumenta
    // tambien un 10 % la altura del objetivo y la distancia de la camara.
    // El tiempo real permite terminar la transicion durante el menu de mejoras.
    private void UpdateFraming()
    {
        float targetScale = target.lossyScale.y / initialPlayerScale;
        currentScale = Mathf.SmoothDamp(currentScale, targetScale, ref scaleVelocity,
            growthSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

        transform.position = target.position + followOffset * currentScale;
        thirdPersonFollow.CameraDistance = cameraDistance * currentScale;
    }

    // Captura el cursor en el centro de la ventana y lo oculta para controlar la mirada.
    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Libera el cursor y lo hace visible para poder interactuar con la interfaz.
    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
