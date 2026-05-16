using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main Menu simples (Jogar / Modos / Sair).
/// IMPORTANTe: este script NÃO cria botões nem painéis. Ele só usa
/// GameObjects já existentes na cena (referenciados no Inspector).
/// </summary>
[DisallowMultipleComponent]
public class MainMenuController : MonoBehaviour
{
    private const string PlayLabelNormal = "Jogar";
    private const string PlayLabelPaused = "Continuar";

    [Header("Cenas")]
    [SerializeField] private string playSceneName = "Demo";

    [Tooltip("Cenas disponíveis em 'Modos'. Mesma ordem que os botões de modo.")]
    [SerializeField] private string[] modeSceneNames = new[] { "SampleScene", "Demo", "demo2" };

    [Tooltip("Nomes mostrados nos botões de modo (opcional). Se vazio, usa o nome da cena.")]
    [SerializeField] private string[] modeDisplayNames = new[] { "Sample", "Demo", "Demo 2" };

    [Header("UI (já existente)")]
    [Tooltip("Se ativo, faz o wiring automático dos botões referenciados abaixo no Awake. Não cria nada.")]
    [SerializeField] private bool buildUIOnAwake = true;

    [Tooltip("Painel/Group do menu principal.")]
    [SerializeField] private GameObject mainPanel;
    [Tooltip("Painel/Group do menu de modos.")]
    [SerializeField] private GameObject modesPanel;

    [Header("Botões — Principal")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button modesButton;
    [SerializeField] private Button quitButton;

    [Header("Botões — Modos")]
    [SerializeField] private Button backButton;
    [Tooltip("Botões de cada modo (mesma ordem de modeSceneNames).")]
    [SerializeField] private Button[] modeButtons;

    [Header("Botões — Áudio")]
    [Tooltip("Botão opcional para ligar/desligar a música.")]
    [SerializeField] private Button musicButton;

    [Tooltip("Controlador da música. Se vazio, o script tenta encontrar um na cena.")]
    [SerializeField] private BalaoMusicController musicController;

    [Header("OnClick")]
    [Tooltip("Se true, limpa listeners existentes antes de ligar os botões. Mantém os Persistent Calls do Inspector se false.")]
    [SerializeField] private bool overrideRuntimeOnClick;

    private void OnEnable()
    {
        ApplyPauseContextToUI();
    }

    private void Awake()
    {
        ApplyPauseContextToUI();

        if (buildUIOnAwake)
        {
            WireButtons();
            RefreshModeLabels();
            ShowMain();
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Métodos para ligar no Inspector (OnClick)

    public void Play()
    {
        if (IsPauseMenu())
        {
            Continue();
            return;
        }

        LoadSceneSafe(playSceneName);
    }

    public void Continue()
    {
        var gameSceneName = PauseMenuContext.GameSceneName;

        Time.timeScale = 1f;

        if (!string.IsNullOrWhiteSpace(gameSceneName))
        {
            var gameScene = SceneManager.GetSceneByName(gameSceneName);
            if (gameScene.IsValid() && gameScene.isLoaded)
                SceneManager.SetActiveScene(gameScene);
        }

        // Se este MainMenu foi carregado em additive (pausa), descarrega-o.
        if (gameObject.scene.IsValid() && gameObject.scene.isLoaded)
        {
            var unload = SceneManager.UnloadSceneAsync(gameObject.scene);
            if (unload != null)
            {
                unload.completed += _ =>
                {
                    PauseMenuContext.RestoreEventSystems();
                    PauseMenuContext.Clear();
                };
                return;
            }
        }

        PauseMenuContext.RestoreEventSystems();
        PauseMenuContext.Clear();
    }

    public void OpenModes()
    {
        if (modeSceneNames == null || modeSceneNames.Length == 0)
            return;

        ShowModes();
    }

    public void Back() => ShowMain();

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void LoadModeByIndex(int index)
    {
        if (modeSceneNames == null)
            return;

        if (index < 0 || index >= modeSceneNames.Length)
            return;

        LoadSceneSafe(modeSceneNames[index]);
    }

    public void LoadSceneByName(string sceneName) => LoadSceneSafe(sceneName);

    public void ShowMain()
    {
        if (mainPanel != null) mainPanel.SetActive(true);
        if (modesPanel != null) modesPanel.SetActive(false);
    }

    public void ShowModes()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (modesPanel != null) modesPanel.SetActive(true);
    }

    public void ToggleMusic()
    {
        var controller = GetMusicController();
        if (controller == null)
            return;

        controller.ToggleMusic();
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Wiring / labels

    public void WireButtons()
    {
        Wire(playButton, Play);
        Wire(modesButton, OpenModes);
        Wire(quitButton, Quit);
        Wire(backButton, Back);
        Wire(musicButton, ToggleMusic);

        if (modeButtons == null)
            return;

        for (int i = 0; i < modeButtons.Length; i++)
        {
            int idx = i;
            Wire(modeButtons[i], () => LoadModeByIndex(idx));
        }
    }

    public void RefreshModeLabels()
    {
        if (modeButtons == null)
            return;

        for (int i = 0; i < modeButtons.Length; i++)
        {
            var btn = modeButtons[i];
            if (btn == null)
                continue;

            var sceneName = (modeSceneNames != null && i >= 0 && i < modeSceneNames.Length)
                ? modeSceneNames[i]
                : null;

            if (string.IsNullOrWhiteSpace(sceneName))
                continue;

            var label = GetModeLabel(i, sceneName);
            TrySetButtonLabel(btn, label);
        }
    }

    private void Wire(Button button, Action action)
    {
        if (button == null || action == null)
            return;

        if (overrideRuntimeOnClick)
            button.onClick.RemoveAllListeners();

        button.onClick.AddListener(() => action.Invoke());
    }

    private string GetModeLabel(int index, string sceneName)
    {
        if (modeDisplayNames != null && index >= 0 && index < modeDisplayNames.Length)
        {
            var display = modeDisplayNames[index];
            if (!string.IsNullOrWhiteSpace(display))
                return display;
        }

        return sceneName;
    }

    private static void TrySetButtonLabel(Button button, string text)
    {
        if (button == null)
            return;

        var tmp = button.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null)
        {
            tmp.text = text;
            return;
        }

        var legacy = button.GetComponentInChildren<Text>(true);
        if (legacy != null)
            legacy.text = text;
    }

    private void ApplyPauseContextToUI()
    {
        if (!IsPauseMenu())
            return;

        SwapTextInThisScene(PlayLabelNormal, PlayLabelPaused);
    }

    private BalaoMusicController GetMusicController()
    {
        if (musicController != null)
            return musicController;

        musicController = FindFirstObjectByType<BalaoMusicController>();
        return musicController;
    }

    private bool IsPauseMenu()
    {
        // Pausa válida: pedido ativo + temos uma cena do jogo guardada.
        return PauseMenuContext.IsPauseMenuRequested && !string.IsNullOrWhiteSpace(PauseMenuContext.GameSceneName);
    }

    private void SwapTextInThisScene(string from, string to)
    {
        // TMP
        var tmps = FindObjectsOfType<TMP_Text>(true);
        foreach (var t in tmps)
        {
            if (t == null) continue;
            if (t.gameObject.scene != gameObject.scene) continue;

            if (IsExactText(t.text, from))
                t.text = to;
        }

        // Legacy UI Text
        var texts = FindObjectsOfType<Text>(true);
        foreach (var t in texts)
        {
            if (t == null) continue;
            if (t.gameObject.scene != gameObject.scene) continue;

            if (IsExactText(t.text, from))
                t.text = to;
        }
    }

    private static bool IsExactText(string value, string expected)
    {
        if (value == null) return false;
        return string.Equals(value.Trim(), expected, StringComparison.OrdinalIgnoreCase);
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Scene loading

    private static void LoadSceneSafe(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return;

        if (PauseMenuContext.IsPauseMenuRequested)
        {
            PauseMenuContext.RestoreEventSystems();
            PauseMenuContext.Clear();
        }

        Time.timeScale = 1f;

        try
        {
            SceneManager.LoadScene(sceneName);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[MainMenuController] Falha ao carregar cena '{sceneName}'. Confirma se ela está no Build Settings.\n{ex}");
        }
    }
}
