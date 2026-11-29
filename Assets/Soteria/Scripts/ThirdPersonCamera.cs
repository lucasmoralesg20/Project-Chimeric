using UnityEngine;
using UnityEngine.InputSystem;

// Sigue al jugador en tercera persona y convierte el movimiento del raton
// en giro horizontal y vertical, con limites para no voltear la camara.
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Transform pitchPivot;
    [SerializeField] private PlayerInput playerInput;

    [SerializeField] private Vector3 followOffset = new Vector3(0f, 2.5f, 0f);
    [SerializeField] private float mouseSensitivity = 0.15f;
    [SerializeField] private float minPitch = -35f;
    [SerializeField] private float maxPitch = 70f;

    private InputAction lookAction;
    private float yaw;
    private float pitch = 15f;

    // Unity lo llama una vez. Busca la accion Player/Look y conserva el giro
    // horizontal inicial del objeto para empezar desde la orientacion de la escena.
    private void Awake()
    {
        lookAction = playerInput.actions.FindAction("Player/Look", true);
        yaw = transform.eulerAngles.y;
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

    // Cada frame lee el raton y acumula los angulos de mirada, limitando el vertical.
    // Escape libera el cursor; un clic izquierdo vuelve a capturarlo.
    // Mientras el cursor esta libre, no actualiza la direccion de mirada.
    private void Update()
    {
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
    }

    // Unity lo ejecuta despues de Update. Coloca el conjunto de camara junto
    // al jugador con el desplazamiento followOffset y aplica los angulos guardados:
    // el objeto principal gira en horizontal y pitchPivot se inclina en vertical.
    private void LateUpdate()
    {
        transform.position = target.position + followOffset;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        pitchPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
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
