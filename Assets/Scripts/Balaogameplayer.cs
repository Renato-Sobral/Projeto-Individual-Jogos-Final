using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Controlador principal do balão jogável.
/// Gere movimento, sistema de ar/boost, visuais, colisões e morte.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class BalaoGamePlayer : MonoBehaviour
{
    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Movimento
    [Header("Movimento")]
    [SerializeField] private float maxSpeed = 6f;
    [SerializeField] private float acceleration = 25f;
    [Tooltip("Velocidade máxima de queda (sem boost).")]
    [SerializeField] private float maxFallSpeed = 5f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Flutuação
    [Header("Flutuação")]
    [Tooltip("Gravidade positiva suave. O balão desce devagar sem input.")]
    [SerializeField] private float gravityScale = 0.4f;
    [SerializeField] private float linearDrag = 2f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Boost / Ar
    [Header("Boost / Ar")]
    [Tooltip("Força de impulso enquanto o boost está pressionado.")]
    [SerializeField] private float boostForce = 18f;
    [Tooltip("Ar atual em percentagem (0–100).")]
    [SerializeField, Range(0f, 100f)] private float airAmount = 100f;
    [Tooltip("Percentagem de ar consumida por segundo durante o boost.")]
    [SerializeField] private float airDrainRate = 22f;
    [Tooltip("Percentagem de ar recuperada por segundo sem boost.")]
    [SerializeField] private float airRecoveryRate = 10f;
    [Tooltip("Se o ar atingir este valor, o balão estoura.")]
    [SerializeField, Range(0f, 100f)] private float popThreshold = 0f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Collider / Tamanho
    [Header("Collider / Tamanho")]
    [Tooltip("Escala mínima do collider em largura quando o ar está no mínimo.")]
    [SerializeField, Range(0.1f, 1f)] private float minWidthScale = 0.35f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Visuais
    [Header("Sprites")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [Tooltip("SpriteRenderer do GameObject de boost (filho separado).")]
    [SerializeField] private SpriteRenderer boostSpriteRenderer;
    [Tooltip("Sprites do boost ativo (loop enquanto boost estiver pressionado).")]
    [SerializeField] private Sprite[] boostSprites;
    [SerializeField] private float boostAnimFrameRate = 12f;
    [Tooltip("Sprites do balão: índice 0 = cheio, último = vazio.")]
    [SerializeField] private Sprite[] airLevelSprites;
    [Tooltip("Sprite exibido quando o ar está baixo e a recuperar.")]
    [SerializeField] private Sprite recoveringSprite;
    [SerializeField, Range(0f, 100f)] private float recoveringSpriteThreshold = 25f;

    [Header("Animação de Estouro")]
    [SerializeField] private Sprite[] popSprites;
    [SerializeField] private float popFrameRate = 18f;

    [Header("Rotação")]
    [Tooltip("O balão roda para a direção de movimento.")]
    [SerializeField] private bool rotateToMovement = true;
    [Tooltip("Velocidade de rotação em graus/segundo. 0 = instantâneo.")]
    [SerializeField] private float rotationSpeed = 360f;
    [Tooltip("Ângulo base do sprite (0 = sprite aponta para cima).")]
    [SerializeField] private float spriteUpAngle = 0f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Áudio
    [Header("Áudio")]
    [SerializeField] private AudioSource audioSource;
    [Tooltip("AudioSource dedicado ao som de boost em loop (para poder parar ao soltar o boost). Se vazio, será criado automaticamente em runtime.")]
    [SerializeField] private AudioSource boostAudioSource;
    [SerializeField] private AudioClip popClip;
    [SerializeField] private AudioClip boostClip;
    [SerializeField] private AudioClip lowAirClip;
    [Tooltip("Percentagem de ar abaixo da qual o som de aviso é reproduzido.")]
    [SerializeField, Range(0f, 100f)] private float lowAirSoundThreshold = 20f;

    [Header("Áudio — Movimento / Rotação")]
    [Tooltip("Som em loop para movimento (volume/pitch seguem a velocidade).")]
    [SerializeField] private AudioSource movementAudioSource;
    [SerializeField] private AudioClip movementLoopClip;
    [SerializeField] private float movementMinSpeedForSound = 0.25f;
    [SerializeField] private float movementMaxSpeedForSound = 6f;
    [SerializeField, Range(0f, 1f)] private float movementMaxVolume = 0.6f;
    [SerializeField] private Vector2 movementPitchRange = new Vector2(0.9f, 1.2f);

    [Tooltip("Som em loop para rotação (volume/pitch seguem a velocidade angular).")]
    [SerializeField] private AudioSource rotationAudioSource;
    [SerializeField] private AudioClip rotationLoopClip;
    [SerializeField] private float rotationMinDegPerSecForSound = 25f;
    [SerializeField] private float rotationMaxDegPerSecForSound = 360f;
    [SerializeField, Range(0f, 1f)] private float rotationMaxVolume = 0.45f;
    [SerializeField] private Vector2 rotationPitchRange = new Vector2(0.9f, 1.1f);
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Game Over
    [Header("Game Over")]
    [SerializeField] private float gameOverDelay = 1.5f;
    [Tooltip("Nome da cena de game over. Vazio = recarregar cena atual.")]
    [SerializeField] private string gameOverSceneName;
    [SerializeField] private bool reloadCurrentSceneOnGameOver = true;
    [SerializeField] private UnityEvent onGameOver;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Pause / Main Menu
    [Header("Pause / Main Menu")]
    [Tooltip("Se ativo, ao pressionar ESC durante o jogo abre a cena MainMenu em modo additive e pausa o tempo.")]
    [SerializeField] private bool escapeOpensMainMenu = true;
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [Tooltip("Se ativo, define Time.timeScale = 0 ao abrir o menu.")]
    [SerializeField] private bool pauseTimeScaleWhenMenuOpens = true;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Input
#if ENABLE_INPUT_SYSTEM
    [Header("Input — New Input System")]
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private InputActionReference moveAction;
    [SerializeField] private InputActionReference boostAction;
    [SerializeField] private string actionMapName = "Player";
    [SerializeField] private string moveActionName = "Move";
    [SerializeField] private string boostActionName = "Sprint";
#endif

    [Header("Input — Legacy")]
    [SerializeField] private string horizontalAxis = "Horizontal";
    [SerializeField] private KeyCode boostKey = KeyCode.LeftShift;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Debug
    [Header("Debug")]
    [Tooltip("Se ativo, o balão não toma dano nem estoura (útil para testes).")]
    [SerializeField] private bool godMode;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Campos Privados
    private Rigidbody2D rb;
    private Collider2D mainCollider;

    // Tipos de collider suportados
    private CapsuleCollider2D capsuleCollider;
    private BoxCollider2D boxCollider;
    private CircleCollider2D circleCollider;

    // Valores originais dos colliders
    private Vector2 capsuleOriginalSize;
    private Vector2 capsuleOriginalOffset;
    private Vector2 boxOriginalSize;
    private Vector2 boxOriginalOffset;
    private float circleOriginalRadius;
    private Vector2 circleOriginalOffset;
    private Vector3 originalLocalScale;

    // Estado de input
    private Vector2 moveInput;
    private bool boostHeld;
    private bool wasBoostHeldLastFrame;

    // Estado do jogador
    private bool isDead;
    private bool lowAirSoundPlayed;
    private Coroutine popAnimCoroutine;
    private Coroutine boostAnimCoroutine;
    private int deathCount;

    private static int totalDeathCount;

    private bool isMainMenuLoading;

    private float lastAngleZ;
    private float movementBaseVolume = 1f;
    private float rotationBaseVolume = 1f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Propriedades Públicas
    /// <summary>Percentagem de ar atual (0–100).</summary>
    public float AirAmountPercent => airAmount;
    /// <summary>Valor de ar (0–100) no qual o balão estoura.</summary>
    public float PopThresholdPercent => popThreshold;
    /// <summary>True se o balão estourou.</summary>
    public bool IsDead => isDead;
    /// <summary>Número de vezes que este jogador morreu nesta instância.</summary>
    public int DeathCount => deathCount;
    /// <summary>Número total de mortes desta sessão, preservado entre recarregamentos de cena.</summary>
    public static int TotalDeathCount => totalDeathCount;
    /// <summary>True se o boost está ativo este frame.</summary>
    public bool IsBoostActive => boostHeld && !isDead;
    /// <summary>True se o God Mode está ativo.</summary>
    public bool IsGodMode => godMode;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Debug API
    public void Debug_ToggleGodMode()
    {
        godMode = !godMode;
    }

    public void Debug_SetGodMode(bool enabled)
    {
        godMode = enabled;
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Unity — Lifecycle
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        mainCollider = GetComponent<Collider2D>();

        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();

        EnsureBoostAudioSource();
        EnsureMovementAndRotationAudioSources();
        lastAngleZ = transform.eulerAngles.z;

        CacheColliderData();
        originalLocalScale = transform.localScale;

#if ENABLE_INPUT_SYSTEM
        if (playerInput == null) playerInput = GetComponent<PlayerInput>();
#endif

        ApplyPhysicsSettings();
        UpdateVisualsAndCollider();
    }

    private void OnEnable()
    {
#if ENABLE_INPUT_SYSTEM
        moveAction?.action?.Enable();
        boostAction?.action?.Enable();
#endif
    }

    private void OnDisable()
    {
#if ENABLE_INPUT_SYSTEM
        moveAction?.action?.Disable();
        boostAction?.action?.Disable();
#endif

        StopBoostAudio();
        StopMovementAndRotationAudio();
    }

    private void Update()
    {
        if (escapeOpensMainMenu && ReadPausePressedThisFrame())
        {
            OpenPauseMainMenu();
            return;
        }

        if (IsPauseMainMenuOpen())
            return;

        if (isDead) return;

        ReadInput();
        HandleAir();
        HandleAudioFeedback();
        HandleBoostSprite();
        UpdateVisualsAndCollider();
        UpdateRotation();
        UpdateMovementAndRotationAudio();

        wasBoostHeldLastFrame = boostHeld;
    }

    private void FixedUpdate()
    {
        if (isDead) return;

        ApplyHorizontalMovement();
        ApplyBoostForce();
        ClampVelocity();
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Input
    private void ReadInput()
    {
        moveInput = ReadMoveVector();
        if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
        boostHeld = ReadBoostHeld();
    }

    private Vector2 ReadMoveVector()
    {
#if ENABLE_INPUT_SYSTEM
        if (TryGetInputAction(moveActionName, out var action))
            return action.ReadValue<Vector2>();
        if (moveAction?.action != null)
            return moveAction.action.ReadValue<Vector2>();
#endif
        return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
    }

    private bool ReadBoostHeld()
    {
#if ENABLE_INPUT_SYSTEM
        if (TryGetInputAction(boostActionName, out var action))
            return action.IsPressed();
        if (boostAction?.action != null)
            return boostAction.action.IsPressed();
#endif
        return Input.GetKey(boostKey);
    }

#if ENABLE_INPUT_SYSTEM
    private bool TryGetInputAction(string actionName, out InputAction result)
    {
        result = null;
        if (playerInput?.actions == null) return false;

        var map = playerInput.actions.FindActionMap(actionMapName, false);
        result = map?.FindAction(actionName, false)
               ?? playerInput.actions.FindAction(actionName, false);
        return result != null;
    }
#endif
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Pause / Main Menu
    private bool ReadPausePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
            return Keyboard.current.escapeKey.wasPressedThisFrame;
#endif
        return Input.GetKeyDown(KeyCode.Escape);
    }

    private bool IsPauseMainMenuOpen()
    {
        if (!PauseMenuContext.IsPauseMenuRequested)
            return false;

        if (string.IsNullOrWhiteSpace(mainMenuSceneName))
            return false;

        var menuScene = SceneManager.GetSceneByName(mainMenuSceneName);
        return menuScene.IsValid() && menuScene.isLoaded;
    }

    private void OpenPauseMainMenu()
    {
        if (isMainMenuLoading)
            return;

        if (string.IsNullOrWhiteSpace(mainMenuSceneName))
            return;

        if (IsPauseMainMenuOpen())
            return;

        if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            Debug.LogError($"[{nameof(BalaoGamePlayer)}] Cena '{mainMenuSceneName}' não está no Build Settings (não pode ser carregada).", this);
            return;
        }

        PauseMenuContext.Request(SceneManager.GetActiveScene().name);
        PauseMenuContext.CaptureAndDisableActiveEventSystems();

        StopBoostAudio();
        StopMovementAndRotationAudio();

        if (pauseTimeScaleWhenMenuOpens)
            Time.timeScale = 0f;

        StartCoroutine(LoadMainMenuAdditiveRoutine());
    }

    private IEnumerator LoadMainMenuAdditiveRoutine()
    {
        isMainMenuLoading = true;

        var op = SceneManager.LoadSceneAsync(mainMenuSceneName, LoadSceneMode.Additive);
        if (op != null)
            yield return op;

        var menuScene = SceneManager.GetSceneByName(mainMenuSceneName);
        if (menuScene.IsValid() && menuScene.isLoaded)
            SceneManager.SetActiveScene(menuScene);

        isMainMenuLoading = false;
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Física
    private void ApplyHorizontalMovement()
    {
        // Movimento livre em X e Y baseado no input
        Vector2 vel = rb.linearVelocity;
        float targetX = moveInput.x * maxSpeed;
        float targetY = moveInput.y * maxSpeed;
        vel.x = Mathf.MoveTowards(vel.x, targetX, acceleration * Time.fixedDeltaTime);
        vel.y = Mathf.MoveTowards(vel.y, targetY, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = vel;
    }

    private void ApplyBoostForce()
    {
        if (!boostHeld) return;

        // Boost na direção do input; se não houver input, empurra para cima por defeito
        Vector2 dir = moveInput.sqrMagnitude > 0.01f ? moveInput : Vector2.up;
        rb.AddForce(dir * boostForce, ForceMode2D.Force);
    }

    private void ClampVelocity()
    {
        Vector2 vel = rb.linearVelocity;
        // Em boost, permite velocidade total em qualquer direção; fora do boost, limita queda
        float maxY = boostHeld ? maxSpeed : maxFallSpeed;
        vel.x = Mathf.Clamp(vel.x, -maxSpeed, maxSpeed);
        vel.y = Mathf.Clamp(vel.y, -maxY, maxSpeed);
        rb.linearVelocity = vel;
    }

    private void ApplyPhysicsSettings()
    {
        rb.gravityScale = gravityScale;
        rb.linearDamping = Mathf.Max(0f, linearDrag);
    }

    private void UpdateRotation()
    {
        if (!rotateToMovement || isDead) return;

        // Usa a velocidade real do Rigidbody para uma rotação mais suave
        Vector2 vel = rb.linearVelocity;
        if (vel.sqrMagnitude < 0.1f) return; // parado — mantém última rotação

        float targetAngle = Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg - 90f + spriteUpAngle;
        float currentAngle = transform.eulerAngles.z;

        float newAngle = rotationSpeed > 0f
            ? Mathf.MoveTowardsAngle(currentAngle, targetAngle, rotationSpeed * Time.deltaTime)
            : targetAngle;

        transform.rotation = Quaternion.Euler(0f, 0f, newAngle);
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Sistema de Ar
    private void HandleAir()
    {
        if (boostHeld)
            airAmount -= airDrainRate * Time.deltaTime;
        else
            airAmount += airRecoveryRate * Time.deltaTime;

        airAmount = Mathf.Clamp(airAmount, 0f, 100f);

        if (!godMode && airAmount <= popThreshold)
        {
            PopBalloon();
        }
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Áudio
    private void HandleAudioFeedback()
    {
        // Som de boost (loop enquanto boost estiver pressionado)
        if (boostHeld && !wasBoostHeldLastFrame)
            StartBoostAudio();
        else if (!boostHeld && wasBoostHeldLastFrame)
            StopBoostAudio();

        // Aviso de ar baixo (toca uma vez ao descer abaixo do limiar)
        if (!lowAirSoundPlayed && airAmount <= lowAirSoundThreshold && lowAirClip != null && audioSource != null)
        {
            audioSource.PlayOneShot(lowAirClip);
            lowAirSoundPlayed = true;
        }

        // Reset da flag quando o ar recupera
        if (lowAirSoundPlayed && airAmount > lowAirSoundThreshold)
            lowAirSoundPlayed = false;
    }

    private void EnsureBoostAudioSource()
    {
        if (boostAudioSource != null) return;

        // Cria um AudioSource dedicado ao boost para permitir parar o som ao soltar.
        boostAudioSource = gameObject.AddComponent<AudioSource>();
        boostAudioSource.playOnAwake = false;
        boostAudioSource.loop = true;

        // Copia algumas configs do AudioSource principal (se existir), para manter consistência.
        if (audioSource != null)
        {
            boostAudioSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
            boostAudioSource.mute = audioSource.mute;
            boostAudioSource.bypassEffects = audioSource.bypassEffects;
            boostAudioSource.bypassListenerEffects = audioSource.bypassListenerEffects;
            boostAudioSource.bypassReverbZones = audioSource.bypassReverbZones;
            boostAudioSource.priority = audioSource.priority;
            boostAudioSource.volume = audioSource.volume;
            boostAudioSource.pitch = audioSource.pitch;
            boostAudioSource.panStereo = audioSource.panStereo;
            boostAudioSource.spatialBlend = audioSource.spatialBlend;
            boostAudioSource.reverbZoneMix = audioSource.reverbZoneMix;
            boostAudioSource.dopplerLevel = audioSource.dopplerLevel;
            boostAudioSource.spread = audioSource.spread;
            boostAudioSource.rolloffMode = audioSource.rolloffMode;
            boostAudioSource.minDistance = audioSource.minDistance;
            boostAudioSource.maxDistance = audioSource.maxDistance;
        }
    }

    private void EnsureMovementAndRotationAudioSources()
    {
        // Só cria AudioSources automaticamente se houver clip atribuído.
        if (movementAudioSource == null && movementLoopClip != null)
            EnsureLoopAudioSource(ref movementAudioSource);
        if (rotationAudioSource == null && rotationLoopClip != null)
            EnsureLoopAudioSource(ref rotationAudioSource);

        if (movementAudioSource != null) movementBaseVolume = Mathf.Max(0f, movementAudioSource.volume);
        if (rotationAudioSource != null) rotationBaseVolume = Mathf.Max(0f, rotationAudioSource.volume);
    }

    private void EnsureLoopAudioSource(ref AudioSource src)
    {
        if (src != null) return;

        // Cria um AudioSource dedicado (loop) para não interferir com PlayOneShot.
        src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;

        // Copia configs do AudioSource principal (se existir) para manter consistência.
        if (audioSource != null)
        {
            src.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
            src.mute = audioSource.mute;
            src.bypassEffects = audioSource.bypassEffects;
            src.bypassListenerEffects = audioSource.bypassListenerEffects;
            src.bypassReverbZones = audioSource.bypassReverbZones;
            src.priority = audioSource.priority;
            src.volume = audioSource.volume;
            src.pitch = audioSource.pitch;
            src.panStereo = audioSource.panStereo;
            src.spatialBlend = audioSource.spatialBlend;
            src.reverbZoneMix = audioSource.reverbZoneMix;
            src.dopplerLevel = audioSource.dopplerLevel;
            src.spread = audioSource.spread;
            src.rolloffMode = audioSource.rolloffMode;
            src.minDistance = audioSource.minDistance;
            src.maxDistance = audioSource.maxDistance;
        }
    }

    private void UpdateMovementAndRotationAudio()
    {
        if (isDead)
        {
            StopMovementAndRotationAudio();
            return;
        }

        UpdateMovementAudio();
        UpdateRotationAudio();
    }

    private void UpdateMovementAudio()
    {
        if (movementAudioSource == null || movementLoopClip == null)
        {
            if (movementAudioSource != null && movementAudioSource.isPlaying)
                movementAudioSource.Stop();
            return;
        }

        if (movementAudioSource.clip != movementLoopClip)
            movementAudioSource.clip = movementLoopClip;
        movementAudioSource.loop = true;

        float speed = rb != null ? rb.linearVelocity.magnitude : 0f;
        float minSpeed = Mathf.Max(0f, movementMinSpeedForSound);

        if (speed < minSpeed)
        {
            if (movementAudioSource.isPlaying) movementAudioSource.Stop();
            return;
        }

        float t = movementMaxSpeedForSound > minSpeed
            ? Mathf.InverseLerp(minSpeed, movementMaxSpeedForSound, speed)
            : 1f;

        movementAudioSource.volume = movementBaseVolume * movementMaxVolume * t;
        movementAudioSource.pitch = Mathf.Lerp(movementPitchRange.x, movementPitchRange.y, t);

        if (!movementAudioSource.isPlaying)
            movementAudioSource.Play();
    }

    private void UpdateRotationAudio()
    {
        if (rotationAudioSource == null || rotationLoopClip == null)
        {
            if (rotationAudioSource != null && rotationAudioSource.isPlaying)
                rotationAudioSource.Stop();
            return;
        }

        if (rotationAudioSource.clip != rotationLoopClip)
            rotationAudioSource.clip = rotationLoopClip;
        rotationAudioSource.loop = true;

        float currentAngle = transform.eulerAngles.z;
        float dt = Mathf.Max(0.0001f, Time.deltaTime);
        float degPerSec = Mathf.Abs(Mathf.DeltaAngle(lastAngleZ, currentAngle)) / dt;
        lastAngleZ = currentAngle;

        float minDeg = Mathf.Max(0f, rotationMinDegPerSecForSound);
        if (degPerSec < minDeg)
        {
            if (rotationAudioSource.isPlaying) rotationAudioSource.Stop();
            return;
        }

        float t = rotationMaxDegPerSecForSound > minDeg
            ? Mathf.InverseLerp(minDeg, rotationMaxDegPerSecForSound, degPerSec)
            : 1f;

        rotationAudioSource.volume = rotationBaseVolume * rotationMaxVolume * t;
        rotationAudioSource.pitch = Mathf.Lerp(rotationPitchRange.x, rotationPitchRange.y, t);

        if (!rotationAudioSource.isPlaying)
            rotationAudioSource.Play();
    }

    private void StopMovementAndRotationAudio()
    {
        if (movementAudioSource != null && movementAudioSource.isPlaying)
            movementAudioSource.Stop();
        if (rotationAudioSource != null && rotationAudioSource.isPlaying)
            rotationAudioSource.Stop();
    }

    private void StartBoostAudio()
    {
        if (boostClip == null) return;
        if (boostAudioSource == null) EnsureBoostAudioSource();
        if (boostAudioSource == null) return;

        if (boostAudioSource.clip != boostClip)
            boostAudioSource.clip = boostClip;

        boostAudioSource.loop = true;
        if (!boostAudioSource.isPlaying)
            boostAudioSource.Play();
    }

    private void StopBoostAudio()
    {
        if (boostAudioSource == null) return;
        if (boostAudioSource.isPlaying)
            boostAudioSource.Stop();
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Boost Sprite
    private void HandleBoostSprite()
    {
        if (boostSpriteRenderer == null) return;

        if (boostHeld && !wasBoostHeldLastFrame)
        {
            // Boost começou — ativar e iniciar animação
            boostSpriteRenderer.gameObject.SetActive(true);
            if (boostAnimCoroutine != null) StopCoroutine(boostAnimCoroutine);
            if (boostSprites != null && boostSprites.Length > 0)
                boostAnimCoroutine = StartCoroutine(PlayBoostAnimation());
        }
        else if (!boostHeld && wasBoostHeldLastFrame)
        {
            // Boost terminou — desativar
            if (boostAnimCoroutine != null)
            {
                StopCoroutine(boostAnimCoroutine);
                boostAnimCoroutine = null;
            }
            boostSpriteRenderer.gameObject.SetActive(false);
        }
    }

    private IEnumerator PlayBoostAnimation()
    {
        float frameTime = boostAnimFrameRate > 0f ? 1f / boostAnimFrameRate : 0.05f;
        int index = 0;
        while (true)
        {
            if (boostSprites[index] != null)
                boostSpriteRenderer.sprite = boostSprites[index];
            index = (index + 1) % boostSprites.Length;
            yield return new WaitForSeconds(frameTime);
        }
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Morte — Pop
    /// <summary>
    /// Mata o jogador: reproduz animação/som de estouro e desencadeia o Game Over.
    /// Pode ser chamado externamente (ex: projéteis, spikes).
    /// </summary>
    public void PopBalloon()
    {
        if (isDead) return;
        if (godMode) return;

        isDead = true;
        deathCount++;
        totalDeathCount++;
        boostHeld = false;

        StopBoostAudio();
        StopMovementAndRotationAudio();

        // Parar animação de boost
        if (boostAnimCoroutine != null)
        {
            StopCoroutine(boostAnimCoroutine);
            boostAnimCoroutine = null;
        }
        if (boostSpriteRenderer != null)
            boostSpriteRenderer.gameObject.SetActive(false);

        // Animação
        if (popAnimCoroutine != null) StopCoroutine(popAnimCoroutine);
        if (popSprites != null && popSprites.Length > 0)
            popAnimCoroutine = StartCoroutine(PlayPopAnimation());

        // Som
        if (audioSource != null && popClip != null)
            audioSource.PlayOneShot(popClip);

        // Desativar física e collider
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;
        if (mainCollider != null) mainCollider.enabled = false;

        StartCoroutine(GameOverRoutine());
    }

    private IEnumerator PlayPopAnimation()
    {
        if (spriteRenderer == null) yield break;

        float frameTime = popFrameRate > 0f ? 1f / popFrameRate : 0.05f;
        foreach (var sprite in popSprites)
        {
            if (sprite != null) spriteRenderer.sprite = sprite;
            yield return new WaitForSeconds(frameTime);
        }
    }

    private IEnumerator GameOverRoutine()
    {
        yield return new WaitForSeconds(Mathf.Max(0f, gameOverDelay));

        onGameOver?.Invoke();

        if (!string.IsNullOrWhiteSpace(gameOverSceneName))
        {
            SceneManager.LoadScene(gameOverSceneName);
            yield break;
        }

        if (reloadCurrentSceneOnGameOver)
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Visuais & Collider
    private void UpdateVisualsAndCollider()
    {
        float air01 = airAmount / 100f;
        float widthScale = Mathf.Lerp(minWidthScale, 1f, air01);

        ScaleCollider(widthScale);
        UpdateSprite(air01);
    }

    private void ScaleCollider(float widthScale)
    {
        if (capsuleCollider != null)
        {
            Vector2 size = capsuleOriginalSize;
            if (capsuleCollider.direction == CapsuleDirection2D.Vertical)
                size.x = capsuleOriginalSize.x * widthScale;
            else
                size.y = capsuleOriginalSize.y * widthScale;

            capsuleCollider.size = size;
            capsuleCollider.offset = capsuleOriginalOffset;
        }
        else if (boxCollider != null)
        {
            Vector2 size = boxOriginalSize;
            size.x = boxOriginalSize.x * widthScale;
            boxCollider.size = size;
            boxCollider.offset = boxOriginalOffset;
        }
        else if (circleCollider != null)
        {
            circleCollider.radius = circleOriginalRadius * widthScale;
            circleCollider.offset = circleOriginalOffset;
        }
        // Transform X scale intencionalmente não alterado — apenas o collider escala.
    }

    private void UpdateSprite(float air01)
    {
        if (spriteRenderer == null) return;

        // Sprite de recuperação (ar baixo + sem boost)
        if (!boostHeld && recoveringSprite != null && airAmount <= recoveringSpriteThreshold)
        {
            spriteRenderer.sprite = recoveringSprite;
            return;
        }

        // Sprites por nível de ar
        if (airLevelSprites == null || airLevelSprites.Length == 0) return;

        int maxIndex = airLevelSprites.Length - 1;
        int index = Mathf.Clamp(Mathf.RoundToInt((1f - air01) * maxIndex), 0, maxIndex);

        if (airLevelSprites[index] != null)
            spriteRenderer.sprite = airLevelSprites[index];
    }

    private void CacheColliderData()
    {
        capsuleCollider = mainCollider as CapsuleCollider2D;
        boxCollider = mainCollider as BoxCollider2D;
        circleCollider = mainCollider as CircleCollider2D;

        if (capsuleCollider != null)
        {
            capsuleOriginalSize = capsuleCollider.size;
            capsuleOriginalOffset = capsuleCollider.offset;
        }
        else if (boxCollider != null)
        {
            boxOriginalSize = boxCollider.size;
            boxOriginalOffset = boxCollider.offset;
        }
        else if (circleCollider != null)
        {
            circleOriginalRadius = circleCollider.radius;
            circleOriginalOffset = circleCollider.offset;
        }
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Colisões
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (isDead || collision.collider == null) return;
        if (!collision.collider.CompareTag("Spike")) return;

        // Só conta como dano se o collider principal do balão for o que tocou no spike
        if (mainCollider != null && collision.otherCollider != mainCollider) return;

        TryTakeDamage();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isDead || other == null) return;
        if (!other.CompareTag("Spike")) return;

        // Triggers podem vir de colliders auxiliares (repel/shield). Só aceita se o mainCollider estiver a tocar.
        if (mainCollider != null && !mainCollider.IsTouching(other)) return;

        TryTakeDamage();
    }

    /// <summary>
    /// Ponto central de dano. Verifica se o shield absorve o hit antes de estourar.
    /// Chamado também externamente pelos projéteis.
    /// </summary>
    public void TryTakeDamage()
    {
        if (isDead) return;
        if (godMode) return;

        var inventory = GetComponent<BalaoInventory>();
        if (inventory != null && inventory.TryAbsorbHit()) return; // shield absorveu

        PopBalloon();
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region OnValidate
    private void OnValidate()
    {
        airAmount = Mathf.Clamp(airAmount, 0f, 100f);
        popThreshold = Mathf.Clamp(popThreshold, 0f, 100f);

        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

        rb = GetComponent<Rigidbody2D>();
        if (rb != null) ApplyPhysicsSettings();

        if (!Application.isPlaying)
        {
            originalLocalScale = transform.localScale;
            CacheColliderData();
            UpdateVisualsAndCollider();
        }
    }
    #endregion

    #region Dano Externo (Beam do Boss)
    [SerializeField] private float beamAirDrainPerSecond = 40f;

    public void DrainAirByBeam()
    {
        if (isDead) return;
        if (godMode) return;
        airAmount -= beamAirDrainPerSecond * Time.deltaTime;
        airAmount = Mathf.Max(airAmount, popThreshold);
        if (airAmount <= popThreshold)
            PopBalloon();
    }
    #endregion
}