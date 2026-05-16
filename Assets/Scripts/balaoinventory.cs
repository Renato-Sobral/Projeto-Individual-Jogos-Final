using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// ─────────────────────────────────────────────────────────────────────────────
/// <summary>Todos os tipos de power-up disponíveis.</summary>
public enum PowerType
{
    Invisible,      // Torretas não veem o balão
    BulletRepel,    // Repele projéteis ao perto
    Shield,         // Absorve um hit (spike ou bala)
    SlowMotion      // Tudo fica em slow-mo
}

// ─────────────────────────────────────────────────────────────────────────────
/// <summary>
/// Inventário e gestor de powers do balão.
/// Coloca este componente no mesmo GameObject que BalaoGamePlayer.
/// Os powers são ativados por slot (Q/E ou botões configuráveis).
/// </summary>
public class BalaoInventory : MonoBehaviour
{
    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Inventário
    [Header("Inventário")]
    [Tooltip("Número máximo de powers que o balão pode carregar ao mesmo tempo.")]
    [SerializeField] private int maxSlots = 6;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Duração dos Powers
    [Header("Duração dos Powers (segundos)")]
    [SerializeField] private float invisibleDuration = 8f;
    [SerializeField] private float repelDuration = 6f;
    [SerializeField] private float shieldDuration = 0f;   // 0 = até quebrar (por hits)
    [SerializeField] private float slowMotionDuration = 5f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Cooldowns
    [Header("Cooldowns (segundos)")]
    [Tooltip("Cooldown após terminar o efeito de Invisível.")]
    [SerializeField] private float invisibleCooldown = 3f;
    [Tooltip("Cooldown após terminar o efeito de Repelente.")]
    [SerializeField] private float repelCooldown = 3f;
    [Tooltip("Cooldown após o shield quebrar/expirar.")]
    [SerializeField] private float shieldCooldown = 3f;
    [Tooltip("Cooldown após terminar o efeito de Slow Motion.")]
    [SerializeField] private float slowMotionCooldown = 3f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Shield
    [Header("Shield")]
    [Tooltip("Número de tiros/hits que o shield aguenta antes de quebrar.")]
    [SerializeField, Min(1)] private int shieldMaxHits = 3;

    [Tooltip("Sprites por estágio de dano (0 = intacto; depois vai rachando). Opcional.")]
    [SerializeField] private Sprite[] shieldStageSprites;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Slow Motion
    [Header("Slow Motion")]
    [Tooltip("Time.timeScale durante o slow-mo.")]
    [SerializeField, Range(0.05f, 1f)] private float slowTimeScale = 0.3f;
    [Tooltip("Velocidade de transição para slow-mo.")]
    [SerializeField] private float slowTransitionSpeed = 4f;

    [Header("Slow Motion — Áudio")]
    [Tooltip("Se ativo, durante o slow-mo também altera o pitch dos sons para combinar com o Time.timeScale.")]
    [SerializeField] private bool slowMotionAffectsAudioPitch = true;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Repelente
    [Header("Repelente de Projéteis")]
    [Tooltip("Raio em que os projéteis são repelidos.")]
    [SerializeField] private float repelRadius = 3f;
    [Tooltip("Força de repulsão aplicada aos projéteis.")]
    [SerializeField] private float repelForce = 12f;
    [Tooltip("Tag dos projéteis a repelir.")]
    [SerializeField] private string bulletTag = "Bullet";
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Visuais
    [Header("Visuais — Invisível")]
    [Tooltip("Opacidade do sprite quando invisível (0 = totalmente invisível para o jogador também).")]
    [SerializeField, Range(0f, 1f)] private float invisibleAlpha = 0.25f;

    [Header("Visuais — Shield")]
    [Tooltip("GameObject do efeito visual do shield (anel, brilho, etc.).")]
    [SerializeField] private GameObject shieldVisual;

    [Tooltip("SpriteRenderer do shield (se vazio tenta buscar no shieldVisual).")]
    [SerializeField] private SpriteRenderer shieldVisualRenderer;

    [Header("Visuais — Repelente")]
    [Tooltip("GameObject do efeito visual do repelente (aura, partículas, etc.).")]
    [SerializeField] private GameObject repelVisual;

    [Header("Visuais — Slow Motion")]
    [Tooltip("GameObject do efeito visual de slow-mo (opcional).")]
    [SerializeField] private GameObject slowMotionVisual;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Piscar (quase a acabar)
    [Header("Piscar (quase a acabar)")]
    [Tooltip("Se ativo, quando faltar pouco para o power acabar ele começa a piscar (aviso visual).")]
    [SerializeField] private bool blinkWhenPowerEnding = true;

    [Tooltip("Quantos segundos antes de acabar começa a piscar (0 = desliga).")]
    [SerializeField, Min(0f)] private float blinkWarningTime = 1.5f;

    [Tooltip("Intervalo entre piscadas (segundos).")]
    [SerializeField, Min(0.01f)] private float blinkInterval = 0.12f;

    [Tooltip("Opacidade mínima durante o piscar (aplicado a SpriteRenderers que piscam por alpha).")]
    [SerializeField, Range(0f, 1f)] private float blinkMinAlpha = 0.1f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Input
    [Header("Input — Ativar Powers")]
#if ENABLE_INPUT_SYSTEM
    [SerializeField] private InputActionReference activateSlot1Action;
    [SerializeField] private InputActionReference activateSlot2Action;
    [SerializeField] private InputActionReference activateSlot3Action;
    [SerializeField] private InputActionReference activateSlot4Action;
#endif
    [Header("Input — Legacy (fallback)")]
    [SerializeField] private KeyCode activateSlot1Key = KeyCode.Q;
    [SerializeField] private KeyCode activateSlot2Key = KeyCode.E;
    [SerializeField] private KeyCode activateSlot3Key = KeyCode.R;
    [SerializeField] private KeyCode activateSlot4Key = KeyCode.F;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Eventos
    [Header("Eventos")]
    public UnityEvent<PowerType> onPowerActivated;
    public UnityEvent<PowerType> onPowerExpired;
    public UnityEvent onInventoryChanged;
    public UnityEvent onShieldAbsorbed;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Áudio
    [Header("Áudio — Powers")]
    [Tooltip("AudioSource para reproduzir sons de ativação de powers (PlayOneShot). Se vazio tenta usar um AudioSource no mesmo GameObject.")]
    [SerializeField] private AudioSource powerAudioSource;

    [Tooltip("Volume (0–1) aplicado aos sons de ativação dos powers.")]
    [SerializeField, Range(0f, 1f)] private float powerActivateVolume = 1f;

    [SerializeField] private AudioClip invisibleActivateClip;
    [SerializeField] private AudioClip repelActivateClip;
    [SerializeField] private AudioClip shieldActivateClip;
    [SerializeField] private AudioClip slowMotionActivateClip;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Estado Privado
    private readonly List<PowerType> inventory = new();
    private readonly Dictionary<PowerType, Coroutine> activeCoroutines = new();
    private readonly Dictionary<PowerType, float> cooldownUntil = new();

    // Flags de estado consultáveis por outros scripts
    private bool isInvisible;
    private bool hasShield;
    private bool isSlowMotion;
    private bool isRepelling;

    private int shieldHitsRemaining;

    private SpriteRenderer spriteRenderer;
    private Color originalColor;
    private float targetTimeScale = 1f;

    private float baseFixedDeltaTime;
    private readonly List<AudioSource> cachedAudioSources = new();
    private readonly Dictionary<AudioSource, float> cachedAudioBasePitch = new();
    private bool audioPitchActive;
    private float audioPitchScaleApplied = 1f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Propriedades Públicas
    public bool IsInvisible => isInvisible;
    public bool HasShield => hasShield;
    public bool IsSlowMotion => isSlowMotion;
    public bool IsRepelling => isRepelling;
    public int ShieldHitsRemaining => shieldHitsRemaining;
    public IReadOnlyList<PowerType> Inventory => inventory;
    public int MaxSlots => maxSlots;

    /// <summary>
    /// Define se um collider pertencente ao jogador deve contar como "hit" (dano).
    /// Evita, por exemplo, que o collider do repelente cause dano ao balão.
    /// </summary>
    public bool IsDamageCollider(Collider2D col)
    {
        if (col == null) return false;

        // Ignorar zona/visual do repelente
        if (repelVisual != null && col.transform.IsChildOf(repelVisual.transform))
            return false;

        // Collider principal do balão
        var main = GetComponent<Collider2D>();
        if (main != null && col == main)
            return true;

        // Shield (se tiver collider)
        if (shieldVisual != null && col.transform.IsChildOf(shieldVisual.transform))
            return true;

        return false;
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Cooldowns — API
    public float GetCooldownDuration(PowerType type)
    {
        return type switch
        {
            PowerType.Invisible => Mathf.Max(0f, invisibleCooldown),
            PowerType.BulletRepel => Mathf.Max(0f, repelCooldown),
            PowerType.Shield => Mathf.Max(0f, shieldCooldown),
            PowerType.SlowMotion => Mathf.Max(0f, slowMotionCooldown),
            _ => 0f
        };
    }

    public float GetCooldownRemaining(PowerType type)
    {
        if (!cooldownUntil.TryGetValue(type, out float until)) return 0f;
        return Mathf.Max(0f, until - Time.unscaledTime);
    }

    public bool IsOnCooldown(PowerType type) => GetCooldownRemaining(type) > 0f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Lifecycle
    private void Awake()
    {
        baseFixedDeltaTime = Time.fixedDeltaTime;

        if (powerAudioSource == null)
            powerAudioSource = GetComponent<AudioSource>();

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) originalColor = spriteRenderer.color;

        if (shieldVisualRenderer == null && shieldVisual != null)
            shieldVisualRenderer = shieldVisual.GetComponentInChildren<SpriteRenderer>(true);

        shieldHitsRemaining = 0;
        if (shieldVisual != null) shieldVisual.SetActive(false);
        if (repelVisual != null) repelVisual.SetActive(false);

#if ENABLE_INPUT_SYSTEM
        activateSlot1Action?.action?.Enable();
        activateSlot2Action?.action?.Enable();
        activateSlot3Action?.action?.Enable();
        activateSlot4Action?.action?.Enable();
#endif
    }

    private void OnDisable()
    {
        RestoreTimeAndAudio();

#if ENABLE_INPUT_SYSTEM
        activateSlot1Action?.action?.Disable();
        activateSlot2Action?.action?.Disable();
        activateSlot3Action?.action?.Disable();
        activateSlot4Action?.action?.Disable();
#endif
    }

    private void Update()
    {
        ReadActivationInput();
        SmoothTimeScale();
    }

    private void LateUpdate()
    {
        // Aplica o pitch do slow-mo no fim do frame para não “lutar” com scripts
        // que ajustam pitch dinamicamente em Update.
        UpdateAudioPitchForTimeScale();
    }

    private void FixedUpdate()
    {
        HandleRepelUpdate();
    }

    private void OnDestroy()
    {
        RestoreTimeAndAudio();

#if ENABLE_INPUT_SYSTEM
        activateSlot1Action?.action?.Disable();
        activateSlot2Action?.action?.Disable();
        activateSlot3Action?.action?.Disable();
        activateSlot4Action?.action?.Disable();
#endif
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inventário — Pickup
    /// <summary>
    /// Adiciona um power ao inventário. Chamado pelo BalãoPowerPickup ao colidir.
    /// </summary>
    public bool TryAddPower(PowerType type)
    {
        if (inventory.Count >= maxSlots) return false;
        if (inventory.Contains(type)) return false; // já tem este power no HUD

        inventory.Add(type);
        onInventoryChanged?.Invoke();
        return true;
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Input — Ativar Slots
    private void ReadActivationInput()
    {
        bool slot1Pressed = false;
        bool slot2Pressed = false;
        bool slot3Pressed = false;
        bool slot4Pressed = false;

#if ENABLE_INPUT_SYSTEM
        slot1Pressed = activateSlot1Action?.action != null && activateSlot1Action.action.WasPressedThisFrame();
        slot2Pressed = activateSlot2Action?.action != null && activateSlot2Action.action.WasPressedThisFrame();
        slot3Pressed = activateSlot3Action?.action != null && activateSlot3Action.action.WasPressedThisFrame();
        slot4Pressed = activateSlot4Action?.action != null && activateSlot4Action.action.WasPressedThisFrame();
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        // Fallback: se não há actions configuradas (ou não foram pressionadas), usa as teclas legacy.
        if (!slot1Pressed) slot1Pressed = Input.GetKeyDown(activateSlot1Key);
        if (!slot2Pressed) slot2Pressed = Input.GetKeyDown(activateSlot2Key);
        if (!slot3Pressed) slot3Pressed = Input.GetKeyDown(activateSlot3Key);
        if (!slot4Pressed) slot4Pressed = Input.GetKeyDown(activateSlot4Key);
#endif

        if (slot1Pressed && inventory.Count > 0) ActivatePower(0);
        if (slot2Pressed && inventory.Count > 1) ActivatePower(1);
        if (slot3Pressed && inventory.Count > 2) ActivatePower(2);
        if (slot4Pressed && inventory.Count > 3) ActivatePower(3);
    }

    /// <summary>Ativa o power no slot indicado (0-based). Pode ser chamado pela UI.</summary>
    public void ActivatePower(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= inventory.Count) return;

        PowerType type = inventory[slotIndex];

        if (!CanActivate(type)) return;

        var coroutine = StartCoroutine(RunPower(type));
        activeCoroutines[type] = coroutine;

        onPowerActivated?.Invoke(type);
        PlayPowerActivateSound(type);
    }

    /// <summary>
    /// Ativa um power imediatamente (sem passar pelo inventário/slots).
    /// Útil para pickups que devem aplicar o efeito no momento.
    /// </summary>
    public void ActivatePowerDirect(PowerType type)
    {
        if (!CanActivate(type)) return;

        var coroutine = StartCoroutine(RunPower(type));
        activeCoroutines[type] = coroutine;

        onPowerActivated?.Invoke(type);
        PlayPowerActivateSound(type);
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Powers — Coroutines
    private IEnumerator RunPower(PowerType type)
    {
        switch (type)
        {
            case PowerType.Invisible: yield return RunInvisible(); break;
            case PowerType.BulletRepel: yield return RunRepel(); break;
            case PowerType.Shield: yield return RunShield(); break;
            case PowerType.SlowMotion: yield return RunSlowMotion(); break;
        }

        activeCoroutines.Remove(type);
        StartCooldown(type);
        onPowerExpired?.Invoke(type);
    }

    // ── Invisível ─────────────────────────────────────────────────────────────
    private IEnumerator RunInvisible()
    {
        isInvisible = true;
        SetSpriteAlpha(invisibleAlpha);

        if (invisibleDuration > 0f)
        {
            float blinkTime = GetBlinkTimeForDuration(invisibleDuration);
            if (blinkTime > 0f)
            {
                float preBlink = Mathf.Max(0f, invisibleDuration - blinkTime);
                if (preBlink > 0f)
                    yield return new WaitForSeconds(preBlink);

                // Pisca alternando entre o alpha de invisível e o alpha original do jogador.
                yield return BlinkSpriteRendererAlpha(spriteRenderer, blinkTime, invisibleAlpha, originalColor.a, useUnscaledDeltaTime: false);
            }
            else
            {
                yield return new WaitForSeconds(invisibleDuration);
            }
        }

        isInvisible = false;
        SetSpriteAlpha(originalColor.a);
    }

    // ── Repelente ─────────────────────────────────────────────────────────────
    private IEnumerator RunRepel()
    {
        isRepelling = true;
        if (repelVisual != null) repelVisual.SetActive(true);

        if (repelDuration > 0f)
        {
            float blinkTime = GetBlinkTimeForDuration(repelDuration);
            if (blinkTime > 0f)
            {
                float preBlink = Mathf.Max(0f, repelDuration - blinkTime);
                if (preBlink > 0f)
                    yield return new WaitForSeconds(preBlink);

                if (repelVisual != null)
                {
                    yield return BlinkGameObjectActive(repelVisual, blinkTime, useUnscaledDeltaTime: false);
                }
                else if (spriteRenderer != null && !isInvisible)
                {
                    yield return BlinkSpriteRendererAlpha(spriteRenderer, blinkTime, blinkMinAlpha, originalColor.a, useUnscaledDeltaTime: false);
                }
            }
            else
            {
                yield return new WaitForSeconds(repelDuration);
            }
        }

        isRepelling = false;
        if (repelVisual != null) repelVisual.SetActive(false);
    }

    private void HandleRepelUpdate()
    {
        if (!isRepelling) return;

        // Encontra todos os projéteis dentro do raio e empurra-os para longe
        var hits = Physics2D.OverlapCircleAll(transform.position, repelRadius);
        foreach (var hit in hits)
        {
            if (hit == null) continue;

            // Nota: OverlapCircleAll devolve Colliders. Muitas vezes o collider está num filho
            // e a tag/rigidbody/script estão no objeto pai. Por isso usamos *InParent*.
            bool isBulletTagged = hit.CompareTag(bulletTag)
                || (hit.attachedRigidbody != null && hit.attachedRigidbody.CompareTag(bulletTag))
                || (hit.transform != null && hit.transform.root != null && hit.transform.root.CompareTag(bulletTag));

            var projectile = hit.GetComponentInParent<BalaoProjectile>();
            if (projectile != null)
            {
                if (!isBulletTagged && !projectile.gameObject.CompareTag(bulletTag))
                    continue;

                projectile.Repel(transform);
                continue;
            }

            if (!isBulletTagged) continue;

            var rb = hit.attachedRigidbody != null
                ? hit.attachedRigidbody
                : hit.GetComponentInParent<Rigidbody2D>();
            if (rb == null) continue;

            // Fallback: inverte a velocidade mantendo a mesma magnitude
            Vector2 v = rb.linearVelocity;
            float speed = v.magnitude;
            if (speed <= 0.001f) speed = repelForce;

            Vector2 dir = v.sqrMagnitude > 0.0001f
                ? -v.normalized
                : ((Vector2)transform.position - (Vector2)hit.transform.position).normalized;

            rb.linearVelocity = dir * speed;
        }
    }

    // ── Shield ────────────────────────────────────────────────────────────────
    private IEnumerator RunShield()
    {
        hasShield = true;
        shieldHitsRemaining = Mathf.Max(1, shieldMaxHits);
        UpdateShieldVisual();

        if (shieldDuration > 0f)
        {
            float blinkTime = GetBlinkTimeForDuration(shieldDuration);
            if (blinkTime > 0f)
            {
                float preBlink = Mathf.Max(0f, shieldDuration - blinkTime);
                if (preBlink > 0f)
                    yield return new WaitForSeconds(preBlink);

                // No shield preferimos piscar por alpha no sprite (não desativa o GO, evitando mexer em colliders).
                if (shieldVisualRenderer != null)
                    yield return BlinkSpriteRendererAlpha(shieldVisualRenderer, blinkTime, blinkMinAlpha, shieldVisualRenderer.color.a, useUnscaledDeltaTime: false);
            }
            else
            {
                yield return new WaitForSeconds(shieldDuration);
            }
        }
        else
        {
            yield return new WaitUntil(() => !hasShield); // espera até ser absorvido
        }

        hasShield = false;
        shieldHitsRemaining = 0;
        UpdateShieldVisual();
    }

    /// <summary>
    /// Chamado pelo BalaoGamePlayer quando recebe dano com shield ativo.
    /// Retorna true se o hit foi absorvido.
    /// </summary>
    public bool TryAbsorbHit()
    {
        if (!hasShield) return false;

        shieldHitsRemaining = Mathf.Max(0, shieldHitsRemaining - 1);

        if (shieldHitsRemaining > 0)
        {
            UpdateShieldVisual();
            return true;
        }

        // Quebrou completamente
        hasShield = false;
        UpdateShieldVisual();
        onShieldAbsorbed?.Invoke();

        // Parar a coroutine do shield se ainda estiver à espera
        if (activeCoroutines.TryGetValue(PowerType.Shield, out var c) && c != null)
            StopCoroutine(c);
        activeCoroutines.Remove(PowerType.Shield);
        StartCooldown(PowerType.Shield);
        onPowerExpired?.Invoke(PowerType.Shield);

        return true;
    }

    // ── Slow Motion ───────────────────────────────────────────────────────────
    private IEnumerator RunSlowMotion()
    {
        isSlowMotion = true;
        targetTimeScale = slowTimeScale;
        if (slowMotionVisual != null) slowMotionVisual.SetActive(true);

        if (slowMotionDuration > 0f)
        {
            float blinkTime = GetBlinkTimeForDuration(slowMotionDuration);
            if (blinkTime > 0f)
            {
                float preBlink = Mathf.Max(0f, slowMotionDuration - blinkTime);
                if (preBlink > 0f)
                    yield return new WaitForSecondsRealtime(preBlink);

                if (slowMotionVisual != null)
                {
                    yield return BlinkGameObjectActive(slowMotionVisual, blinkTime, useUnscaledDeltaTime: true);
                }
                else if (spriteRenderer != null && !isInvisible)
                {
                    yield return BlinkSpriteRendererAlpha(spriteRenderer, blinkTime, blinkMinAlpha, originalColor.a, useUnscaledDeltaTime: true);
                }
            }
            else
            {
                yield return new WaitForSecondsRealtime(slowMotionDuration);
            }
        }

        targetTimeScale = 1f;
        isSlowMotion = false;
        if (slowMotionVisual != null) slowMotionVisual.SetActive(false);
    }

    private void SmoothTimeScale()
    {
        if (!Mathf.Approximately(Time.timeScale, targetTimeScale))
            Time.timeScale = Mathf.MoveTowards(Time.timeScale, targetTimeScale, slowTransitionSpeed * Time.unscaledDeltaTime);

        // Mantém a física consistente (respeitando o fixedDeltaTime original do projeto)
        Time.fixedDeltaTime = baseFixedDeltaTime * Time.timeScale;
    }

    private void UpdateAudioPitchForTimeScale()
    {
        if (!slowMotionAffectsAudioPitch) return;

        bool controllingSlowMo = isSlowMotion
                                || !Mathf.Approximately(targetTimeScale, 1f)
                                || !Mathf.Approximately(Time.timeScale, 1f);

        if (controllingSlowMo)
        {
            if (!audioPitchActive)
                CacheAudioSources();

            ApplyAudioPitchScale(Time.timeScale);
            return;
        }

        if (audioPitchActive)
            RestoreAudioPitch();
    }

    private void CacheAudioSources()
    {
        cachedAudioSources.Clear();
        cachedAudioBasePitch.Clear();

        // (FindObjectsByType é relativamente pesado, por isso fazemos isto só ao entrar no slow-mo.)
        var sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (sources != null)
        {
            for (int i = 0; i < sources.Length; i++)
            {
                var src = sources[i];
                if (src == null) continue;
                if (src.GetComponent<BalaoMusicController>() != null) continue;
                cachedAudioSources.Add(src);
                cachedAudioBasePitch[src] = src.pitch;
            }
        }

        audioPitchActive = true;
        audioPitchScaleApplied = 1f;
    }

    private void ApplyAudioPitchScale(float desiredScale)
    {
        if (!audioPitchActive) return;

        desiredScale = Mathf.Clamp(desiredScale, 0.05f, 3f);

        // Aplica o pitch como: pitch = basePitch * desiredScale.
        // Mas antes, detecta se algum script mudou o pitch desde o último frame.
        // Se mudou, assumimos que o valor atual é o novo *basePitch* (não escalado).
        for (int i = 0; i < cachedAudioSources.Count; i++)
        {
            var src = cachedAudioSources[i];
            if (src == null) continue;

            if (!cachedAudioBasePitch.TryGetValue(src, out float basePitch))
            {
                basePitch = src.pitch;
                cachedAudioBasePitch[src] = basePitch;
            }

            float expected = basePitch * audioPitchScaleApplied;
            if (!Mathf.Approximately(src.pitch, expected))
            {
                basePitch = src.pitch;
                cachedAudioBasePitch[src] = basePitch;
            }

            src.pitch = basePitch * desiredScale;
        }

        audioPitchScaleApplied = desiredScale;
    }

    private void RestoreAudioPitch()
    {
        if (!audioPitchActive) return;

        // Volta ao pitch normal, preservando alterações dinâmicas feitas este frame.
        ApplyAudioPitchScale(1f);

        cachedAudioSources.Clear();
        cachedAudioBasePitch.Clear();
        audioPitchActive = false;
        audioPitchScaleApplied = 1f;
    }

    private void RestoreTimeAndAudio()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = baseFixedDeltaTime > 0f ? baseFixedDeltaTime : 0.02f;
        RestoreAudioPitch();
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Áudio — Powers
    private void PlayPowerActivateSound(PowerType type)
    {
        if (powerAudioSource == null) return;
        if (powerActivateVolume <= 0f) return;

        AudioClip clip = type switch
        {
            PowerType.Invisible => invisibleActivateClip,
            PowerType.BulletRepel => repelActivateClip,
            PowerType.Shield => shieldActivateClip,
            PowerType.SlowMotion => slowMotionActivateClip,
            _ => null
        };

        if (clip == null) return;
        powerAudioSource.PlayOneShot(clip, powerActivateVolume);
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Utilidades
    private float GetBlinkTimeForDuration(float duration)
    {
        if (!blinkWhenPowerEnding) return 0f;
        if (blinkWarningTime <= 0f) return 0f;
        if (duration <= 0f) return 0f;
        return Mathf.Clamp(blinkWarningTime, 0f, duration);
    }

    private IEnumerator BlinkGameObjectActive(GameObject go, float duration, bool useUnscaledDeltaTime)
    {
        if (go == null) yield break;
        if (duration <= 0f) yield break;
        if (blinkInterval <= 0f) yield break;

        bool initialActive = go.activeSelf;
        bool state = initialActive;
        float elapsed = 0f;
        float toggleTimer = 0f;

        while (elapsed < duration)
        {
            float dt = useUnscaledDeltaTime ? Time.unscaledDeltaTime : Time.deltaTime;
            elapsed += dt;
            toggleTimer -= dt;

            if (toggleTimer <= 0f)
            {
                state = !state;
                go.SetActive(state);
                toggleTimer = blinkInterval;
            }

            yield return null;
        }

        // Restaura o estado (o caller é quem desliga/limpa quando o power expira)
        if (go != null) go.SetActive(initialActive);
    }

    private IEnumerator BlinkSpriteRendererAlpha(SpriteRenderer sr, float duration, float lowAlpha, float highAlpha, bool useUnscaledDeltaTime)
    {
        if (sr == null) yield break;
        if (duration <= 0f) yield break;
        if (blinkInterval <= 0f) yield break;

        lowAlpha = Mathf.Clamp01(lowAlpha);
        highAlpha = Mathf.Clamp01(highAlpha);

        float initialAlpha = sr.color.a;
        bool high = true;
        float elapsed = 0f;
        float toggleTimer = 0f;

        while (elapsed < duration)
        {
            float dt = useUnscaledDeltaTime ? Time.unscaledDeltaTime : Time.deltaTime;
            elapsed += dt;
            toggleTimer -= dt;

            if (toggleTimer <= 0f)
            {
                high = !high;
                float a = high ? highAlpha : lowAlpha;
                var c = sr.color;
                c.a = a;
                sr.color = c;
                toggleTimer = blinkInterval;
            }

            yield return null;
        }

        // Restaura o alpha que estava antes de começar a piscar
        if (sr != null)
        {
            var c = sr.color;
            c.a = initialAlpha;
            sr.color = c;
        }
    }

    private void SetSpriteAlpha(float alpha)
    {
        if (spriteRenderer == null) return;
        var c = spriteRenderer.color;
        c.a = alpha;
        spriteRenderer.color = c;
    }

    private void UpdateShieldVisual()
    {
        if (shieldVisual != null)
            shieldVisual.SetActive(hasShield);

        if (!hasShield) return;
        if (shieldVisualRenderer == null) return;
        if (shieldStageSprites == null || shieldStageSprites.Length == 0) return;

        // 0 = intacto, 1 = levou 1 hit, 2 = levou 2 hits, ...
        int damageIndex = Mathf.Clamp(shieldMaxHits - shieldHitsRemaining, 0, shieldStageSprites.Length - 1);
        var sprite = shieldStageSprites[damageIndex];
        if (sprite != null) shieldVisualRenderer.sprite = sprite;
    }

    private bool IsPowerActive(PowerType type)
    {
        return activeCoroutines.TryGetValue(type, out var c) && c != null;
    }

    private bool CanActivate(PowerType type)
    {
        // Não deixa re-ativar enquanto está ativo ou em cooldown
        if (IsPowerActive(type)) return false;
        if (IsOnCooldown(type)) return false;
        return true;
    }

    private void StartCooldown(PowerType type)
    {
        float cd = GetCooldownDuration(type);
        if (cd <= 0f) return;
        cooldownUntil[type] = Time.unscaledTime + cd;
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Gizmos
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, repelRadius);
    }
    #endregion
}