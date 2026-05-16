using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Controla a tela de vitoria, exibindo mortes e tempo de jogo,
/// e oferece um botao para voltar ao menu principal.
/// </summary>
[DisallowMultipleComponent]
public class VictoryScreenController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text mortesText;
    [SerializeField] private TMP_Text tempoText;
    [SerializeField] private Button menuPrincipalButton;

    [Header("Cena")]
    [SerializeField] private string menuPrincipalSceneName = "MainMenu";

    private static float runStartRealtime;
    private static bool timerInitialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitRunTimer()
    {
        runStartRealtime = Time.realtimeSinceStartup;
        timerInitialized = true;
    }

    /// <summary>
    /// Opcional: pode ser chamado ao clicar em Jogar no menu para reiniciar o cronometro.
    /// </summary>
    public static void ResetRunTimer()
    {
        runStartRealtime = Time.realtimeSinceStartup;
        timerInitialized = true;
    }

    private void Awake()
    {
        if (menuPrincipalButton != null)
            menuPrincipalButton.onClick.AddListener(VoltarMenuPrincipal);
    }

    private void OnDestroy()
    {
        if (menuPrincipalButton != null)
            menuPrincipalButton.onClick.RemoveListener(VoltarMenuPrincipal);
    }

    private void Start()
    {
        AtualizarUI();
    }

    public void AtualizarUI()
    {
        int mortes = BalaoGamePlayer.TotalDeathCount;
        float segundos = GetTempoDeJogo();

        if (mortesText != null)
            mortesText.text = "Mortes: " + mortes;

        if (tempoText != null)
            tempoText.text = "Tempo: " + FormatarTempo(segundos);
    }

    public void VoltarMenuPrincipal()
    {
        Time.timeScale = 1f;

        if (!string.IsNullOrWhiteSpace(menuPrincipalSceneName))
            SceneManager.LoadScene(menuPrincipalSceneName);
    }

    private float GetTempoDeJogo()
    {
        if (!timerInitialized)
        {
            runStartRealtime = Time.realtimeSinceStartup;
            timerInitialized = true;
        }

        return Mathf.Max(0f, Time.realtimeSinceStartup - runStartRealtime);
    }

    private static string FormatarTempo(float totalSegundos)
    {
        int segundosInteiros = Mathf.FloorToInt(Mathf.Max(0f, totalSegundos));
        int minutos = segundosInteiros / 60;
        int segundos = segundosInteiros % 60;

        return minutos.ToString("00") + ":" + segundos.ToString("00");
    }
}
