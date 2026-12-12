using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Menüler: ana menü, duraklat, ayarlar, yapımcılar, oyun sonu. Menü açıkken oyun durur.
// Gamepad: sol analog / D-pad gezinir, A seçer, B geri döner, Start duraklatır.
// Klavye: ok tuşları, Enter, Esc. Görünüm Prefabs/UI/GameMenu prefab'ından düzenlenir.
public class GameMenu : MonoBehaviour
{
    public static GameMenu Instance { get; private set; }

    public static bool IsOpen => Instance != null && Instance.current != null;
    // Kapandığı karede de oyun girdisi yok sayılır: menüde basılan A tuşu dash attırmasın
    public static bool BlocksInput => Instance != null && (Instance.current != null || Time.frameCount <= Instance.closedFrame);

    [Header("Paneller")]
    [SerializeField] private GameObject background;
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject creditsPanel;
    [SerializeField] private GameObject gameOverPanel;

    [Header("Öğeler")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private Toggle fullscreenToggle;
    [SerializeField] private Text cameraLabel;
    [SerializeField] private GameObject quitButton;

    private const string VolumeKey = "ses";
    private const string CameraKey = "kamera";
    private static bool startInGame;    // "tekrar oyna" denince ana menü atlanır

    private CamFollow follow;
    private GameObject current;         // açık panel; null = oyundayız
    private GameObject returnPanel;     // ayarlar/yapımcılardan "geri" nereye döner
    private GameObject returnSelection;
    private int closedFrame;
    private float selectAfter;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { startInGame = false; }

    void Awake() { Instance = this; }

    void Start()
    {
        volumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(VolumeKey, 1f));
        AudioListener.volume = volumeSlider.value;
        fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);

        follow = FindFirstObjectByType<CamFollow>();
        follow.ZoomIndex = PlayerPrefs.GetInt(CameraKey, 0);
        RefreshCameraLabel();

        quitButton.SetActive(Application.platform != RuntimePlatform.WebGLPlayer); // tarayıcıda çıkış olmaz

        foreach (GameObject panel in new[] { mainPanel, pausePanel, settingsPanel, creditsPanel, gameOverPanel })
            panel.SetActive(false);
        Show(startInGame ? null : mainPanel);
    }

    void Update()
    {
        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool escape = keys != null && keys.escapeKey.wasPressedThisFrame;
        bool start = pad != null && pad.startButton.wasPressedThisFrame;
        bool cancel = escape || (pad != null && pad.buttonEast.wasPressedThisFrame);

        if (current == null)
        {
            if (escape || start) Show(pausePanel);
            return;
        }

        if (current == settingsPanel || current == creditsPanel)
        {
            if (cancel) Back();
        }
        else if (current == pausePanel)
        {
            if (cancel || start) Resume();
        }
        else if (current == gameOverPanel)
        {
            if (start || (keys != null && keys.rKey.wasPressedThisFrame)) Restart();
        }

        // Fareyle boşluğa tıklanınca seçim kaybolur; gamepad çalışmaya devam etsin
        if (current != null && EventSystem.current.currentSelectedGameObject == null && Time.unscaledTime >= selectAfter)
            Select(FirstSelectable(current));
    }

    // --- Düğmeler (prefab'daki OnClick / OnValueChanged bunları çağırır) ---

    public void Play()
    {
        startInGame = true;
        Show(null);
    }

    public void Resume() { Show(null); }

    public void OpenSettings() { OpenSubPanel(settingsPanel); }

    public void OpenCredits() { OpenSubPanel(creditsPanel); }

    public void Back()
    {
        PlayerPrefs.Save();
        Show(returnPanel);
        Select(returnSelection); // geldiğimiz düğme seçili kalsın
    }

    public void Restart() { Reload(true); }

    public void MainMenu() { Reload(false); }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void SetVolume(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumeKey, value);
    }

    public void SetFullscreen(bool on) { Screen.fullScreen = on; }

    public void NextCameraDistance()
    {
        follow.ZoomIndex++;
        PlayerPrefs.SetInt(CameraKey, follow.ZoomIndex);
        RefreshCameraLabel();
    }

    // Oyun bitti (SnowballDamage çağırır)
    public void ShowGameOver()
    {
        Show(gameOverPanel);
        Select(null);
        selectAfter = Time.unscaledTime + 0.6f; // dash tuşuna basarken ekran kaçmasın
    }

    // Boss yenildi (BossFight çağırır): oyun sonu ekranı, başlığı "kazandın"
    public void ShowWin(string detail)
    {
        Text title = gameOverPanel.GetComponentInChildren<Text>(true); // paneldeki ilk yazı başlık
        title.text = "KAZANDIN!\n<size=44>" + detail + "</size>";
        title.horizontalOverflow = HorizontalWrapMode.Overflow;
        var layout = title.GetComponent<LayoutElement>();
        if (layout != null) layout.preferredHeight = 290f; // iki satır düğmelere binmesin
        ShowGameOver();
    }

    // ---

    void OpenSubPanel(GameObject panel)
    {
        returnPanel = current;
        returnSelection = EventSystem.current.currentSelectedGameObject;
        RefreshCameraLabel(); // oyunda C / Y ile değişmiş olabilir
        Show(panel);
    }

    void Show(GameObject panel)
    {
        if (current != null) current.SetActive(false);
        current = panel;
        background.SetActive(panel != null);
        Time.timeScale = panel != null ? 0f : 1f;

        if (panel == null)
        {
            closedFrame = Time.frameCount;
            Select(null);
            return;
        }

        panel.SetActive(true);
        Select(FirstSelectable(panel));
    }

    void Reload(bool skipMainMenu)
    {
        startInGame = skipMainMenu;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void RefreshCameraLabel()
    {
        cameraLabel.text = "KAMERA UZAKLIĞI: " + follow.Distance.ToString("F0");
    }

    static void Select(GameObject target) { EventSystem.current.SetSelectedGameObject(target); }

    static GameObject FirstSelectable(GameObject panel)
    {
        return panel.GetComponentInChildren<Selectable>().gameObject;
    }
}
