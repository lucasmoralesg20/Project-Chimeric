using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Un panel para ambos casos. El componente vive en el HUD para escuchar Escape
// y la muerte incluso cuando el panel está oculto.
public class PauseDeathMenu : MonoBehaviour
{
    [Header("Partida")]
    public PlayerHealth playerHealth;
    public PlayerFeedback playerFeedback;
    public UpgradeMenu upgradeMenu;

    [Header("Panel")]
    public GameObject panel;
    public TMP_Text title;
    public Button primaryButton;
    public TMP_Text primaryLabel;

    [Header("Interferencia al morir")]
    [SerializeField] private CanvasGroup deathGlitch;

    private static readonly int TearDirectionId = Shader.PropertyToID("_TearDirection");
    private static readonly int SignalWarpId = Shader.PropertyToID("_SignalWarp");
    private static readonly int BreachId = Shader.PropertyToID("_Breach");
    private static readonly int ScreenAspectId = Shader.PropertyToID("_ScreenAspect");
    private const float SignalDuration = 1.18f;

    // Escala horizontal y vertical, seguidas del desplazamiento en pantalla.
    private static readonly (float Until, Vector4 Warp, float Tear)[] SignalFrames =
    {
        (0.08f, new Vector4(1.18f, 0.24f, -0.06f, 0.04f), -1.05f),
        (0.23f, new Vector4(1.42f, 0.76f, -0.12f, -0.02f), 1.30f),
        (0.36f, new Vector4(2.30f, 1.65f, 0.15f, 0.08f), -1.55f),
        (0.49f, new Vector4(1.42f, 2.02f, -0.19f, -0.09f), 1.65f),
        (0.62f, new Vector4(2.48f, 1.16f, 0.06f, 0.11f), -1.40f),
        (0.77f, new Vector4(0.84f, 0.62f, 0.05f, 0.13f), 0.82f),
        (0.94f, new Vector4(1.59f, 0.40f, -0.12f, 0.14f), -1.13f),
        (SignalDuration, new Vector4(0.89f, 0.82f, 0f, 0.12f), 0.35f)
    };

    private Material signalMaterial;
    private Vector2 titlePosition;
    private Color titleColor;
    private float previousTimeScale;
    private bool ownsPause;
    private bool loadingScene;

    private void OnEnable()
    {
        playerHealth.Died += ShowMenu;
    }

    private void OnDisable()
    {
        playerHealth.Died -= ShowMenu;
        StopAllCoroutines();
        if (deathGlitch != null && deathGlitch.gameObject.activeSelf)
        {
            ClearDeathGlitch();
        }
        if (ownsPause)
        {
            Time.timeScale = previousTimeScale;
            ownsPause = false;
        }
    }

    private void OnDestroy()
    {
        if (signalMaterial != null)
        {
            Destroy(signalMaterial);
        }
    }

    private void Update()
    {
        if (loadingScene || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame ||
            playerHealth.IsDead || upgradeMenu.isActiveAndEnabled)
        {
            return;
        }

        if (panel.activeSelf)
        {
            Resume();
        }
        else if (Time.timeScale > 0f)
        {
            ShowMenu();
        }
    }

    private void ShowMenu()
    {
        // Como en UpgradeMenu, termina primero la cámara lenta de un impacto.
        playerFeedback.CancelHitStop();
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        ownsPause = true;

        title.text = playerHealth.IsDead ? "GAME OVER" : "PAUSA";
        primaryLabel.text = playerHealth.IsDead ? "REINICIAR" : "REANUDAR";
        ShowPanel();
        if (playerHealth.IsDead && deathGlitch != null)
        {
            StartCoroutine(ShowDeathGlitch());
        }
    }

    private IEnumerator ShowDeathGlitch()
    {
        // Primero aparece Game Over. La señal invade el título y alcanza el botón.
        yield return new WaitForSecondsRealtime(0.6f);
        if (signalMaterial == null)
        {
            RawImage entity = deathGlitch.GetComponentInChildren<RawImage>(true);
            signalMaterial = new Material(entity.material);
            entity.material = signalMaterial;
        }

        titlePosition = title.rectTransform.anchoredPosition;
        titleColor = title.color;
        deathGlitch.alpha = 0f;
        deathGlitch.gameObject.SetActive(true);
        var signalRect = (RectTransform)deathGlitch.transform;
        float startedAt = Time.unscaledTime;
        while (Time.unscaledTime - startedAt < SignalDuration)
        {
            float elapsed = Time.unscaledTime - startedAt;
            float reveal = Mathf.Clamp01(elapsed / 0.06f);
            float retreat = Mathf.InverseLerp(0.58f, SignalDuration, elapsed);
            float intensity = reveal * (1f - retreat);
            deathGlitch.alpha = intensity;
            signalMaterial.SetFloat(BreachId, Mathf.SmoothStep(1f, 0f, retreat));
            signalMaterial.SetFloat(ScreenAspectId, signalRect.rect.width / Mathf.Max(1f, signalRect.rect.height));

            foreach (var beat in SignalFrames)
            {
                if (elapsed >= beat.Until)
                {
                    continue;
                }
                signalMaterial.SetVector(SignalWarpId, beat.Warp);
                signalMaterial.SetFloat(TearDirectionId, beat.Tear);
                title.rectTransform.anchoredPosition = titlePosition +
                    new Vector2(beat.Tear * 70f, beat.Warp.w * 180f) * intensity;
                break;
            }

            Color displaced = Color.Lerp(titleColor, new Color32(255, 102, 174, 255), intensity);
            displaced.a = titleColor.a * (1f - intensity);
            title.color = displaced;
            if (elapsed >= 0.62f)
            {
                primaryLabel.text = "OTRA VEZ";
            }
            yield return null;
        }

        ClearDeathGlitch();
        yield return new WaitForSecondsRealtime(0.24f);
        primaryLabel.text = "REINICIAR";
    }

    private void ClearDeathGlitch()
    {
        deathGlitch.gameObject.SetActive(false);
        title.rectTransform.anchoredPosition = titlePosition;
        title.color = titleColor;
    }

    private void ShowPanel()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        panel.SetActive(true);
        primaryButton.Select();
    }

    // On Click del primer botón. Una muerte solo permite empezar otra partida.
    public void ResumeOrRestart()
    {
        if (playerHealth.IsDead)
        {
            LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }

        Resume();
    }

    private void Resume()
    {
        panel.SetActive(false);
        Time.timeScale = previousTimeScale;
        ownsPause = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void Quit()
    {
        LoadScene(0);
    }

    private void LoadScene(int buildIndex)
    {
        if (loadingScene)
        {
            return;
        }

        loadingScene = true;
        ownsPause = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(buildIndex);
    }
}
