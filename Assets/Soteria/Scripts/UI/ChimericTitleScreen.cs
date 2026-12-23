using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed class ChimericTitleScreen : MonoBehaviour
{
    [SerializeField] private GameObject bootScreen;
    [SerializeField] private GameObject cameraScreen;
    [SerializeField] private TMP_Text bootStatus;
    [SerializeField] private RectTransform progressFill;
    [SerializeField] private Button startButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private VideoPlayer cameraLoop;
    [SerializeField] private RawImage cameraImage;
    [SerializeField] private string gameplayScene = "SoteriaWaterfront";

    private bool loading;

    private IEnumerator Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        cameraLoop.Prepare();

        float elapsed = 0f;
        const float bootSeconds = 2.4f;
        while (elapsed < bootSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / bootSeconds);
            progressFill.anchorMax = new Vector2(progress, 1f);
            if (elapsed >= 1.2f)
            {
                bootStatus.text = "CONECTANDO CON CAM 01";
            }
            yield return null;
        }

        bootScreen.SetActive(false);
        cameraScreen.SetActive(true);
        startButton.Select();

        // La imagen del laboratorio cubre el primer fotograma mientras se prepara el video.
        cameraLoop.Play();
        while (cameraLoop.frame < 0 && !loading)
        {
            yield return null;
        }

        if (!loading && cameraLoop.texture != null)
        {
            cameraImage.texture = cameraLoop.texture;
        }
    }

    public void StartGame()
    {
        if (loading || !cameraScreen.activeInHierarchy)
        {
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(gameplayScene))
        {
            Debug.LogError($"La escena {gameplayScene} debe estar habilitada en la lista de compilación.", this);
            return;
        }

        loading = true;
        startButton.interactable = false;
        if (quitButton)
        {
            quitButton.interactable = false;
        }

        SceneManager.LoadSceneAsync(gameplayScene, LoadSceneMode.Single);
    }

    public void QuitGame()
    {
        if (loading)
        {
            return;
        }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
