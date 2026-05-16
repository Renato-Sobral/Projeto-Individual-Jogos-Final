using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// HUD do balão — mostra o nível de ar atual via Slider e texto opcional.
/// Liga-se automaticamente ao BalaoGamePlayer na cena.
/// </summary>
public class BalaoHUD : MonoBehaviour
{
    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Referências
    [Header("Referências")]
    [Tooltip("O jogador. Se vazio, procura automaticamente na cena.")]
    [SerializeField] private BalaoGamePlayer player;

    [Header("Slider de Ar")]
    [SerializeField] private Slider airSlider;
    [Tooltip("Texto opcional que mostra a percentagem (ex: '82%'). Pode ser deixado vazio.")]
    [SerializeField] private TMP_Text airLabel;

    [Header("Contagem de Mortes")]
    [Tooltip("Texto opcional para mostrar a contagem de mortes. Pode ser deixado vazio.")]
    [SerializeField] private TMP_Text deathCountLabel;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Cores
    [Header("Cores do Fill")]
    [Tooltip("Imagem de fill do slider (para mudar cor dinamicamente).")]
    [SerializeField] private Image sliderFillImage;
    [Tooltip("Cor quando o ar está cheio (100%).")]
    [SerializeField] private Color colorFull = new Color(0.3f, 0.85f, 1f);
    [Tooltip("Cor quando o ar está a meio (~50%).")]
    [SerializeField] private Color colorMid = new Color(1f, 0.85f, 0.2f);
    [Tooltip("Cor quando o ar está baixo (~0%).")]
    [SerializeField] private Color colorEmpty = new Color(1f, 0.25f, 0.2f);

    [Header("Animação de Aviso")]
    [Tooltip("Percentagem abaixo da qual o slider pulsa.")]
    [SerializeField, Range(0f, 100f)] private float pulseThreshold = 25f;
    [SerializeField] private float pulseSpeed = 4f;
    [SerializeField] private float pulseMinAlpha = 0.4f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Privados
    private float displayedAir = 100f;   // valor suavizado para o slider
    [SerializeField, Tooltip("Velocidade de suavização do slider (0 = instantâneo).")]
    private float smoothSpeed = 8f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Lifecycle
    private void Awake()
    {
        if (player == null)
            player = FindFirstObjectByType<BalaoGamePlayer>();

        if (airSlider != null)
        {
            airSlider.minValue = 0f;
            airSlider.maxValue = 100f;
            airSlider.wholeNumbers = false;
            // Desativar interação — é apenas visual
            airSlider.interactable = false;
        }
    }

    private void Update()
    {
        if (player == null || airSlider == null) return;

        float targetAir = player.AirAmountPercent;

        // Suavizar o valor exibido
        displayedAir = smoothSpeed > 0f
            ? Mathf.Lerp(displayedAir, targetAir, smoothSpeed * Time.deltaTime)
            : targetAir;

        airSlider.value = displayedAir;

        UpdateFillColor(targetAir);
        UpdateLabel(targetAir);
        UpdatePulse(targetAir);
        UpdateDeathCount();
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Visuais
    private void UpdateFillColor(float air)
    {
        if (sliderFillImage == null) return;

        // Gradiente: cheio → meio → vazio
        Color c;
        float t = air / 100f;
        if (t > 0.5f)
            c = Color.Lerp(colorMid, colorFull, (t - 0.5f) * 2f);
        else
            c = Color.Lerp(colorEmpty, colorMid, t * 2f);

        // Preservar alpha atual (pode estar a pulsar)
        c.a = sliderFillImage.color.a;
        sliderFillImage.color = c;
    }

    private void UpdateLabel(float air)
    {
        if (airLabel == null) return;
        airLabel.text = Mathf.RoundToInt(air) + "%";
    }

    private void UpdatePulse(float air)
    {
        if (sliderFillImage == null) return;

        if (air <= pulseThreshold && !player.IsDead)
        {
            // Pulsar alpha
            float alpha = Mathf.Lerp(pulseMinAlpha, 1f,
                (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f);
            var c = sliderFillImage.color;
            c.a = alpha;
            sliderFillImage.color = c;
        }
        else
        {
            // Alpha totalmente visível
            var c = sliderFillImage.color;
            c.a = 1f;
            sliderFillImage.color = c;
        }
    }

    private void UpdateDeathCount()
    {
        if (deathCountLabel == null || player == null) return;

        deathCountLabel.text = "Mortes: " + BalaoGamePlayer.TotalDeathCount;
    }
    #endregion
}
