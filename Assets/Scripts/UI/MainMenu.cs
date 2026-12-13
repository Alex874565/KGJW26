using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(MenuStaggerAnimation))]
[RequireComponent(typeof(CanvasGroup))]
public class MainMenu : MonoBehaviour
{
    public static MainMenu Instance { get; private set; }

    [SerializeField] private string gameSceneName = "Room";

    private MenuStaggerAnimation animationController;
    private CanvasGroup canvasGroup;

    private bool isClosing;

    private void Awake()
    {
        Instance = this;

        animationController = GetComponent<MenuStaggerAnimation>();
        canvasGroup = GetComponent<CanvasGroup>();
        foreach (var button in GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            if (button.GetComponent<UiButtonMotion>() == null)
            {
                button.gameObject.AddComponent<UiButtonMotion>();
            }

            ButtonSFX.Ensure(button);
        }
    }

    private void Start()
    {
        SettingsMenu.Ensure().HideImmediate();
        SettingsMenu.ApplySavedVolumes();
        Show();
        SoundPlayer.PlayMenuMusic();
    }

    public void Show()
    {
        gameObject.SetActive(true);

        isClosing = false;
        canvasGroup.interactable = false;

        animationController.OpenMenu(() =>
        {
            canvasGroup.interactable = true;
        });
    }

    public void Hide()
    {
        CloseMenu(() =>
        {
            gameObject.SetActive(false);
        });
    }

    public void Play()
    {
        SoundPlayer.PlayUi();
        CloseMenu(() =>
        {
            SceneFade.OutThen(() => SceneManager.LoadScene(gameSceneName));
        });
    }

    public void OpenSettings()
    {
        SoundPlayer.PlayUi();
        SettingsMenu.Open();
    }

    public void Quit()
    {
        SoundPlayer.PlayUi();
        CloseMenu(() =>
        {
            Application.Quit();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        });
    }

    private void CloseMenu(System.Action onComplete)
    {
        if (isClosing)
            return;

        isClosing = true;
        canvasGroup.interactable = false;

        animationController.CloseMenu(onComplete);
    }

    public void SetInteractable(bool value)
    {
        canvasGroup.interactable = value;
    }
}