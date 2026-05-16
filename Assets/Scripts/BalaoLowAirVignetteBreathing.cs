using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Mostra um vinhete vermelho com efeito de "breathing" quando o balão está perto de estourar.
/// Anima a intensidade do Vignette num Volume (URP).
/// </summary>
public sealed class BalaoLowAirVignetteBreathing : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Referência ao BalaoGamePlayer. Se estiver vazio, tenta encontrar pelo Tag do Player no Start.")]
    [SerializeField] private BalaoGamePlayer balao;
    [SerializeField] private bool findBalaoOnStart = true;
    [SerializeField] private string balaoTag = "Player";

    [Tooltip("Volume a usar para o efeito. Se estiver vazio, tenta encontrar um Volume na cena.")]
    [SerializeField] private Volume volume;
    [SerializeField] private bool findVolumeOnStart = true;

    [Tooltip("Se não existir nenhum Volume na cena, cria um Global Volume automaticamente.")]
    [SerializeField] private bool createVolumeIfMissing = true;

    [Tooltip("Câmara a configurar para post-processing. Se estiver vazio, usa Camera.main.")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private bool autoConfigureCameraForPostFx = true;
    [Tooltip("Se a câmara não tiver UniversalAdditionalCameraData, adiciona automaticamente.")]
    [SerializeField] private bool autoAddUrpCameraDataIfMissing = true;

    [Header("When to start")]
    [Tooltip("A partir desta percentagem de ar, o efeito começa a aparecer (quanto menor o ar, mais forte).")]
    [SerializeField, Range(0f, 100f)] private float startBreathingAtPercent = 20f;
    [Tooltip("Percentagem de ar em que o efeito está no máximo. 0 = usa o PopThreshold do balão.")]
    [SerializeField, Range(0f, 100f)] private float fullyActiveAtPercent = 0f;

    [Header("Vignette")]
    [SerializeField] private Color dangerColor = new Color(1f, 0.1f, 0.1f, 1f);
    [Tooltip("Intensidade mínima quando o ar atinge o limiar (ex: 20%).")]
    [SerializeField, Range(0f, 1f)] private float minIntensityAtStart = 0.06f;
    [SerializeField, Range(0f, 1f)] private float maxIntensity = 0.45f;
    [Tooltip("Quanto do 'dangerColor' aplicar no limiar. 1 = vermelho total assim que ativa.")]
    [SerializeField, Range(0f, 1f)] private float dangerColorAtStart = 1f;
    [Tooltip("Velocidade de pulsação (breathing) em Hz.")]
    [SerializeField, Min(0f)] private float breathingFrequency = 1.15f;
    [Tooltip("Quão forte é a variação do breathing (0 = sem pulsar).")]
    [SerializeField, Range(0f, 1f)] private float breathingAmplitude = 0.35f;
    [Tooltip("Velocidade de fade in/out do vinhete.")]
    [SerializeField, Min(0f)] private float fadeSpeed = 6f;

    [Header("Runtime safety")]
    [Tooltip("Se verdadeiro, cria uma cópia do Profile em runtime para evitar alterar o asset no editor.")]
    [SerializeField] private bool instantiateProfileAtRuntime = true;

    [Tooltip("Se o Volume não tiver Profile, cria um VolumeProfile em runtime.")]
    [SerializeField] private bool createProfileIfMissing = true;

    [Tooltip("Força o Volume a ser Global (recomendado para este efeito).")]
    [SerializeField] private bool forceGlobalVolume = true;

    private Vignette vignette;

    private bool cachedOriginal;
    private Color originalColor;
    private float originalIntensity;

    private float currentIntensity;
    private float currentColorT;

    private void Awake()
    {
        if (volume == null)
            volume = GetComponent<Volume>();

        if (volume == null && findVolumeOnStart)
            volume = FindFirstObjectByType<Volume>();

        if (volume == null)
        {
            if (!createVolumeIfMissing)
            {
                Debug.LogWarning("[BalaoLowAirVignetteBreathing] Nenhum Volume encontrado. Adiciona um Global Volume na cena (URP).", this);
                enabled = false;
                return;
            }

            var go = new GameObject("LowAir Global Volume");
            volume = go.AddComponent<Volume>();
        }

        if (forceGlobalVolume)
        {
            volume.isGlobal = true;
            volume.weight = 1f;
        }

        if (autoConfigureCameraForPostFx)
            ConfigureCameraForPostFx();

        if (createProfileIfMissing && volume != null && volume.profile == null && volume.sharedProfile == null)
        {
            volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        }

        if (instantiateProfileAtRuntime && volume != null && volume.sharedProfile != null)
        {
            volume.profile = Instantiate(volume.sharedProfile);
        }

        var profile = volume != null ? volume.profile : null;
        if (profile == null)
        {
            Debug.LogWarning("[BalaoLowAirVignetteBreathing] O Volume não tem Profile atribuído.", volume);
            enabled = false;
            return;
        }

        if (!profile.TryGet(out vignette) || vignette == null)
        {
            vignette = profile.Add<Vignette>(true);
        }

        vignette.active = true;
        vignette.intensity.overrideState = true;
        vignette.color.overrideState = true;

        CacheOriginal();
        currentIntensity = vignette.intensity.value;
        currentColorT = 0f;
    }

    private void Start()
    {
        if (balao == null && findBalaoOnStart)
        {
            TryFindBalao();
        }
    }

    private void OnDisable()
    {
        RestoreOriginal();
    }

    private void Update()
    {
        if (balao == null)
        {
            if (findBalaoOnStart)
                TryFindBalao();

            SetVignette(0f, 0f);
            return;
        }

        if (balao.IsDead)
        {
            SetVignette(0f, 0f);
            return;
        }

        float air = Mathf.Clamp(balao.AirAmountPercent, 0f, 100f);

        float endPercent = fullyActiveAtPercent;
        if (Mathf.Approximately(endPercent, 0f))
            endPercent = balao.PopThresholdPercent;

        endPercent = Mathf.Clamp(endPercent, 0f, 100f);

        float startPercent = Mathf.Clamp(startBreathingAtPercent, 0f, 100f);

        // Garantir que temos um intervalo válido: start (alto) -> end (baixo)
        float high = Mathf.Max(startPercent, endPercent + 0.01f);
        float low = Mathf.Min(endPercent, high - 0.01f);

        // danger01 = 0 quando air >= high; danger01 = 1 quando air <= low
        float danger01 = 1f - Mathf.InverseLerp(low, high, air);
        danger01 = Mathf.Clamp01(danger01);

        bool isActive = air <= high;
        float active01 = isActive ? 1f : 0f;

        float breath01 = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * breathingFrequency * Mathf.PI * 2f);
        float pulse = Mathf.Lerp(1f - breathingAmplitude, 1f, breath01);

        float intensityRange = Mathf.Max(0f, maxIntensity - minIntensityAtStart);
        float desiredIntensity = active01 * (minIntensityAtStart + intensityRange * danger01) * pulse;

        float desiredColorT = active01 * (dangerColorAtStart + (1f - dangerColorAtStart) * danger01);
        SetVignette(desiredIntensity, desiredColorT);
    }

    private void SetVignette(float desiredIntensity, float desiredColorT)
    {
        if (vignette == null) return;

        currentIntensity = Mathf.MoveTowards(currentIntensity, desiredIntensity, fadeSpeed * Time.unscaledDeltaTime);
        currentColorT = Mathf.MoveTowards(currentColorT, desiredColorT, fadeSpeed * Time.unscaledDeltaTime);

        vignette.intensity.value = currentIntensity;
        vignette.color.value = Color.Lerp(originalColor, dangerColor, currentColorT);
    }

    private void TryFindBalao()
    {
        if (!string.IsNullOrWhiteSpace(balaoTag))
        {
            var go = GameObject.FindGameObjectWithTag(balaoTag);
            if (go != null)
            {
                balao = go.GetComponent<BalaoGamePlayer>();
                if (balao != null) return;
            }
        }

        balao = FindFirstObjectByType<BalaoGamePlayer>();
    }

    private void ConfigureCameraForPostFx()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null) return;

        var urpData = targetCamera.GetComponent<UniversalAdditionalCameraData>();
        if (urpData == null && autoAddUrpCameraDataIfMissing)
            urpData = targetCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
        if (urpData == null) return;

        urpData.renderPostProcessing = true;

        // Garantir que a layer do Volume está incluída no VolumeLayerMask.
        int volumeLayer = volume != null ? volume.gameObject.layer : 0;
        urpData.volumeLayerMask |= (1 << volumeLayer);

        // Por defeito, usar a própria câmara como trigger.
        if (urpData.volumeTrigger == null)
            urpData.volumeTrigger = targetCamera.transform;
    }

    private void CacheOriginal()
    {
        if (cachedOriginal || vignette == null) return;

        originalColor = vignette.color.value;
        originalIntensity = vignette.intensity.value;
        cachedOriginal = true;
    }

    private void RestoreOriginal()
    {
        if (!cachedOriginal || vignette == null) return;

        vignette.intensity.value = originalIntensity;
        vignette.color.value = originalColor;
    }
}
