using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Boss Final — Canhão com múltiplas fases de combate.
/// 
/// FASES:
///   Fase 1 (100% → 66% HP): Disparo normal + spread shot ocasional
///   Fase 2  (66% → 33% HP): Beam laser + spawna minions + disparo rápido
///   Fase 3  (33% →  0% HP): Tudo da fase 2 + beam giratório + escudo de balas + dash
///
/// MECÂNICAS QUE FORÇAM OS 4 PODERES:
///   1. Repelir (parry)      — única forma de causar dano
///   2. Invisibilidade       — necessária durante o escudo de balas (fase 3)
///   3. Escudo / Bloqueio    — protege do beam laser (fase 2+)
///   4. Dash / Velocidade    — necessário para fugir do beam giratório (fase 3)
///
/// O boss só pode ser danificado por balas repelidas (IsRepelled == true).
/// </summary>
public class BalaoBossCannon : MonoBehaviour
{
    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Boss / Vida
    [Header("Boss — Vida")]
    [Tooltip("Vida máxima do boss.")]
    [SerializeField] private int maxHealth = 30;

    [Tooltip("Dano por bala repelida que acerta no boss.")]
    [SerializeField] private float damagePerRepelledBullet = 1f;

    [Tooltip("Slider de UI para a barra de vida do boss.")]
    [SerializeField] private Slider bossHealthSlider;

    [Tooltip("Texto opcional que mostra o nome do boss / fase.")]
    [SerializeField] private TMP_Text bossPhaseText;

    [Tooltip("Se true, esconde o slider ao morrer.")]
    [SerializeField] private bool hideSliderOnDeath = true;

    [Tooltip("Se true, destrói o GameObject ao morrer.")]
    [SerializeField] private bool destroyOnDeath = true;

    [Tooltip("Atraso antes de destruir (para animações).")]
    [SerializeField] private float destroyDelay = 1.5f;

    [Tooltip("Se true, após morrer redireciona para a cena de vitória.")]
    [SerializeField] private bool loadVictorySceneOnDeath = true;

    [Tooltip("Nome da cena de vitória a carregar quando o boss morrer.")]
    [SerializeField] private string victorySceneName = "Victory";

    [Tooltip("Tempo de imunidade (flash) após levar dano.")]
    [SerializeField] private float damageImmunityTime = 0.1f;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Disparo Normal
    [Header("Disparo Normal")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Transform firePoint;

    [Tooltip("Cadência base (disparos/seg) na fase 1.")]
    [SerializeField] private float fireRatePhase1 = 1.2f;

    [Tooltip("Cadência na fase 2.")]
    [SerializeField] private float fireRatePhase2 = 2f;

    [Tooltip("Cadência na fase 3.")]
    [SerializeField] private float fireRatePhase3 = 3f;

    [Tooltip("Velocidade do projétil.")]
    [SerializeField] private float projectileSpeed = 8f;

    [Tooltip("Offset (unidades) para a bala nascer à frente do firePoint, evitando nascer dentro de colliders.")]
    [SerializeField] private float bulletSpawnForwardOffset = 0.25f;

    [Tooltip("Número de balas no spread shot (disparo em leque).")]
    [SerializeField] private int spreadBulletCount = 5;

    [Tooltip("Ângulo total do leque (graus).")]
    [SerializeField] private float spreadAngle = 60f;

    [Tooltip("Intervalo (seg) entre spread shots.")]
    [SerializeField] private float spreadShotInterval = 5f;

    [Tooltip("Tempo (seg) entre a geração de projéteis e a auto-colisão ser reativada.")]
    [SerializeField] private float selfCollisionIgnoreTime = 0.15f;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Áudio
    [Header("Áudio")]
    [Tooltip("AudioSource para reproduzir o som dos tiros (PlayOneShot). Se vazio tenta usar um AudioSource no mesmo GameObject.")]
    [SerializeField] private AudioSource bossAudioSource;
    [SerializeField] private AudioClip shootClip;
    [SerializeField, Range(0f, 1f)] private float shootVolume = 1f;

    [Tooltip("Som tocado quando a torreta/boss é destruída.")]
    [SerializeField] private AudioClip destroyClip;
    [SerializeField, Range(0f, 1f)] private float destroyVolume = 1f;

    [Header("Áudio — Rotação")]
    [Tooltip("Som em loop para rotação do canhão do boss (volume/pitch seguem a velocidade de rotação).")]
    [SerializeField] private AudioSource rotationAudioSource;
    [SerializeField] private AudioClip rotationLoopClip;
    [SerializeField] private float rotationMinDegPerSecForSound = 25f;
    [SerializeField] private float rotationMaxDegPerSecForSound = 180f;
    [SerializeField, Range(0f, 1f)] private float rotationMaxVolume = 0.45f;
    [SerializeField] private Vector2 rotationPitchRange = new Vector2(0.9f, 1.1f);
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Beam Laser
    [Header("Beam Laser")]
    [Tooltip("Prefab do beam laser (LineRenderer + Collider).")]
    [SerializeField] private GameObject beamPrefab;

    [Tooltip("Duração do aviso antes do beam disparar.")]
    [SerializeField] private float beamWarningDuration = 1.5f;

    [Tooltip("Duração do beam activo.")]
    [SerializeField] private float beamActiveDuration = 2.5f;

    [Tooltip("Intervalo entre beams (seg).")]
    [SerializeField] private float beamInterval = 8f;

    [Tooltip("Cor do aviso de beam.")]
    [SerializeField] private Color beamWarningColor = new Color(1f, 0.2f, 0.2f, 0.5f);

    [Tooltip("Cor do beam activo.")]
    [SerializeField] private Color beamActiveColor = new Color(1f, 0f, 0f, 1f);

    [Tooltip("Largura do collider do beam (usado para OverlapBox).")]
    [SerializeField] private float beamWidth = 0.6f;

    [Tooltip("Layers que o beam pode atingir.")]
    [SerializeField] private LayerMask beamHitLayers;

    [Tooltip("Camada do jogador para detectar hit do beam.")]
    [SerializeField] private string playerTag = "Player";

    [Header("Beam — Projetéis")]
    [Tooltip("Se true, o beam destrói projéteis repelidos pelo jogador. Se false, projéteis não são destruídos pelo beam.")]
    [SerializeField] private bool beamDestroysProjectiles = false;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Beam Giratório (Fase 3)
    [Header("Beam Giratório (Fase 3)")]
    [Tooltip("Prefab do beam giratório (igual ao normal mas roda).")]
    [SerializeField] private GameObject spinBeamPrefab;

    [Tooltip("Velocidade de rotação do beam (graus/seg).")]
    [SerializeField] private float spinBeamRotationSpeed = 90f;

    [Tooltip("Duração do beam giratório.")]
    [SerializeField] private float spinBeamDuration = 5f;

    [Tooltip("Intervalo entre beams giratórios (seg).")]
    [SerializeField] private float spinBeamInterval = 15f;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Escudo de Balas (Fase 3)
    [Header("Escudo de Balas (Fase 3)")]
    [Tooltip("Se true, activa o escudo de balas em órbita.")]
    [SerializeField] private bool useBulletShield = true;

    [Tooltip("Número de balas que orbitam o boss.")]
    [SerializeField] private int shieldBulletCount = 8;

    [Tooltip("Raio da órbita das balas de escudo.")]
    [SerializeField] private float shieldOrbitRadius = 2.5f;

    [Tooltip("Velocidade de rotação das balas de escudo (graus/seg).")]
    [SerializeField] private float shieldOrbitSpeed = 120f;

    [Tooltip("Duração do escudo antes de disparar as balas para fora.")]
    [SerializeField] private float shieldDuration = 6f;

    [Tooltip("Intervalo entre activações do escudo.")]
    [SerializeField] private float shieldInterval = 20f;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Minions (Fase 2+)
    [Header("Minions (Fase 2+)")]
    [Tooltip("Prefab do minion a spawnar.")]
    [SerializeField] private GameObject minionPrefab;

    [Tooltip("Posições onde os minions podem spawnar.")]
    [SerializeField] private Transform[] spawnPoints;

    [Tooltip("Número de minions por wave.")]
    [SerializeField] private int minionsPerWave = 2;

    [Tooltip("Intervalo entre waves de minions.")]
    [SerializeField] private float minionSpawnInterval = 12f;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Dash (Fase 3)
    [Header("Dash / Movimento (Fase 3)")]
    [Tooltip("Se true, o boss faz dash para longe do jogador na fase 3.")]
    [SerializeField] private bool useDash = true;

    [Tooltip("Distância do dash.")]
    [SerializeField] private float dashDistance = 4f;

    [Tooltip("Duração do dash (segundos).")]
    [SerializeField] private float dashDuration = 0.3f;

    [Tooltip("Intervalo entre dashes (seg).")]
    [SerializeField] private float dashInterval = 7f;

    [Tooltip("(Opcional) Collider que define os limites da arena. Se definido, o dash é sempre mantido dentro destes bounds.")]
    [SerializeField] private Collider2D dashBoundsCollider;

    [Tooltip("Margem (em unidades do mundo) para o dash parar antes de tocar/entrar em paredes.")]
    [SerializeField] private float dashCollisionSkin = 0.05f;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Rotação
    [Header("Rotação")]
    [SerializeField] private bool rotateToPlayer = true;
    [SerializeField] private float rotationSpeed = 180f;
    [SerializeField] private float spriteUpAngle = 0f;
    [SerializeField] private Transform rotatingPart;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Animação
    [Header("Animação")]
    [SerializeField] private SpriteRenderer cannonSpriteRenderer;
    [SerializeField] private Sprite[] shootSprites;
    [SerializeField] private Sprite idleSprite;
    [SerializeField] private float shootAnimFrameRate = 16f;

    [Tooltip("Cor do flash ao receber dano.")]
    [SerializeField] private Color damageFlashColor = Color.white;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Detecção / Line of Sight
    [Header("Detecção")]
    [SerializeField] private bool onlyFireInRange = false;
    [SerializeField] private float detectionRange = 20f;

    [Header("Line of Sight")]
    [SerializeField] private LayerMask wallLayers = Physics2D.DefaultRaycastLayers;
    [SerializeField] private bool debugLinecast = true;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Gizmos
    [Header("Gizmos")]
    [SerializeField] private Color gizmoColor = new Color(1f, 0.3f, 0.3f, 0.4f);
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Estado Interno
    private Transform playerTransform;
    private float currentHealth;
    private int currentPhase = 1; // 1, 2 ou 3
    private bool isDead;
    private bool isShooting;
    private bool isImmune;

    // Timers
    private float fireTimer;
    private float spreadShotTimer;
    private float beamTimer;
    private float spinBeamTimer;
    private float shieldTimer;
    private float minionTimer;
    private float dashTimer;

    // Colliders
    private Collider2D[] cachedBossColliders;

    private readonly RaycastHit2D[] dashCastHits = new RaycastHit2D[16];

    // Beam activo
    private GameObject activeBeam;
    private LineRenderer activeBeamLine;

    // Escudo
    private readonly List<GameObject> shieldBullets = new List<GameObject>();
    private Coroutine shieldCoroutine;

    // Animação
    private Coroutine shootAnimCoroutine;
    private Color originalSpriteColor;

    private Transform Pivot => rotatingPart != null ? rotatingPart : transform;

    private float lastAngleZ;
    private float rotationBaseVolume = 1f;

    // Thresholds das fases
    private float Phase2Threshold => maxHealth * 0.66f;
    private float Phase3Threshold => maxHealth * 0.33f;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Lifecycle

    private void Awake()
    {
        cachedBossColliders = GetComponentsInChildren<Collider2D>();
    }

    private void Start()
    {
        var playerObj = GameObject.FindGameObjectWithTag(playerTag);
        if (playerObj != null) playerTransform = playerObj.transform;

        if (bossAudioSource == null)
            bossAudioSource = GetComponent<AudioSource>();

        EnsureRotationAudioSource();
        lastAngleZ = Pivot.eulerAngles.z;

        currentHealth = Mathf.Max(1f, maxHealth);

        currentHealth = Mathf.Max(1, maxHealth);
        SetupHealthSlider();
        UpdateHealthSlider();

        if (cannonSpriteRenderer != null)
        {
            originalSpriteColor = cannonSpriteRenderer.color;
            if (idleSprite != null) cannonSpriteRenderer.sprite = idleSprite;
        }

        // Inicializar timers
        fireTimer = 1f / Mathf.Max(fireRatePhase1, 0.01f);
        spreadShotTimer = spreadShotInterval;
        beamTimer = beamInterval * 0.5f; // primeiro beam aparece mais cedo
        spinBeamTimer = spinBeamInterval;
        shieldTimer = shieldInterval;
        minionTimer = minionSpawnInterval;
        dashTimer = dashInterval;

        UpdatePhaseText();
    }

    private void Update()
    {
        if (isDead) return;

        CheckPhaseTransition();

        if (rotateToPlayer) UpdateRotation();
        else StopRotationAudio();

        UpdateTimers();

        UpdateRotationAudio();
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        CleanupBeam();
        CleanupShield();

        StopRotationAudio();
    }

    private void OnDestroy()
    {
        if (!Application.isPlaying) return;
        PlayDestroySound();
    }

    private void EnsureRotationAudioSource()
    {
        if (rotationAudioSource != null)
        {
            rotationBaseVolume = Mathf.Max(0f, rotationAudioSource.volume);
            rotationAudioSource.loop = true;
            return;
        }

        if (rotationLoopClip == null) return;

        rotationAudioSource = gameObject.AddComponent<AudioSource>();
        rotationAudioSource.playOnAwake = false;
        rotationAudioSource.loop = true;

        if (bossAudioSource != null)
        {
            rotationAudioSource.outputAudioMixerGroup = bossAudioSource.outputAudioMixerGroup;
            rotationAudioSource.mute = bossAudioSource.mute;
            rotationAudioSource.bypassEffects = bossAudioSource.bypassEffects;
            rotationAudioSource.bypassListenerEffects = bossAudioSource.bypassListenerEffects;
            rotationAudioSource.bypassReverbZones = bossAudioSource.bypassReverbZones;
            rotationAudioSource.priority = bossAudioSource.priority;
            rotationAudioSource.volume = bossAudioSource.volume;
            rotationAudioSource.pitch = bossAudioSource.pitch;
            rotationAudioSource.panStereo = bossAudioSource.panStereo;
            rotationAudioSource.spatialBlend = bossAudioSource.spatialBlend;
            rotationAudioSource.reverbZoneMix = bossAudioSource.reverbZoneMix;
            rotationAudioSource.dopplerLevel = bossAudioSource.dopplerLevel;
            rotationAudioSource.spread = bossAudioSource.spread;
            rotationAudioSource.rolloffMode = bossAudioSource.rolloffMode;
            rotationAudioSource.minDistance = bossAudioSource.minDistance;
            rotationAudioSource.maxDistance = bossAudioSource.maxDistance;
        }

        rotationBaseVolume = Mathf.Max(0f, rotationAudioSource.volume);
    }

    private void UpdateRotationAudio()
    {
        if (rotationLoopClip == null)
        {
            StopRotationAudio();
            return;
        }

        if (rotationAudioSource == null)
            EnsureRotationAudioSource();
        if (rotationAudioSource == null)
            return;

        if (rotationAudioSource.clip != rotationLoopClip)
            rotationAudioSource.clip = rotationLoopClip;

        float currentAngle = Pivot.eulerAngles.z;
        float dt = Mathf.Max(0.0001f, Time.deltaTime);
        float degPerSec = Mathf.Abs(Mathf.DeltaAngle(lastAngleZ, currentAngle)) / dt;
        lastAngleZ = currentAngle;

        float minDeg = Mathf.Max(0f, rotationMinDegPerSecForSound);
        if (degPerSec < minDeg)
        {
            StopRotationAudio();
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

    private void StopRotationAudio()
    {
        if (rotationAudioSource != null && rotationAudioSource.isPlaying)
            rotationAudioSource.Stop();
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Fases

    private void CheckPhaseTransition()
    {
        int newPhase = currentPhase;

        if (currentHealth <= Phase3Threshold)
            newPhase = 3;
        else if (currentHealth <= Phase2Threshold)
            newPhase = 2;

        if (newPhase != currentPhase)
        {
            currentPhase = newPhase;
            OnPhaseChanged(currentPhase);
        }
    }

    private void OnPhaseChanged(int phase)
    {
        UpdatePhaseText();
        StartCoroutine(PhaseTransitionEffect());

        // Na fase 3, activa imediatamente o escudo e um beam
        if (phase == 3)
        {
            beamTimer = 0.5f;
            shieldTimer = 2f;
            spinBeamTimer = spinBeamInterval * 0.5f;
        }
    }

    private IEnumerator PhaseTransitionEffect()
    {
        // Flash rápido para avisar mudança de fase
        if (cannonSpriteRenderer == null) yield break;

        for (int i = 0; i < 6; i++)
        {
            cannonSpriteRenderer.color = Color.yellow;
            yield return new WaitForSeconds(0.1f);
            cannonSpriteRenderer.color = originalSpriteColor;
            yield return new WaitForSeconds(0.1f);
        }
    }

    private void UpdatePhaseText()
    {
        if (bossPhaseText == null) return;

        string[] phaseNames = { "FASE I — DESPERTAR", "FASE II — FÚRIA", "FASE III — DESESPERO" };
        bossPhaseText.text = currentPhase >= 1 && currentPhase <= 3
            ? phaseNames[currentPhase - 1]
            : "";
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Update de Timers

    private void UpdateTimers()
    {
        float currentFireRate = currentPhase == 1 ? fireRatePhase1
                              : currentPhase == 2 ? fireRatePhase2
                              : fireRatePhase3;

        // Disparo normal
        if (bulletPrefab != null)
        {
            fireTimer -= Time.deltaTime;
            if (fireTimer <= 0f)
            {
                fireTimer = 1f / Mathf.Max(currentFireRate, 0.01f);
                if (CanShoot())
                    StartCoroutine(ShootSequence());
            }

            // Spread shot
            spreadShotTimer -= Time.deltaTime;
            if (spreadShotTimer <= 0f)
            {
                spreadShotTimer = spreadShotInterval;
                if (CanShoot())
                    StartCoroutine(SpreadShotSequence());
            }
        }

        // Beam laser (fase 2+) — funciona mesmo sem prefab (usa CreateDefaultBeam)
        if (currentPhase >= 2)
        {
            beamTimer -= Time.deltaTime;
            if (beamTimer <= 0f)
            {
                beamTimer = beamInterval;
                StartCoroutine(FireBeam());
            }
        }

        // Beam giratório (fase 3) — funciona mesmo sem prefab (usa CreateDefaultBeam)
        if (currentPhase >= 3)
        {
            spinBeamTimer -= Time.deltaTime;
            if (spinBeamTimer <= 0f)
            {
                spinBeamTimer = spinBeamInterval;
                StartCoroutine(FireSpinBeam());
            }
        }

        // Escudo de balas (fase 3)
        if (currentPhase >= 3 && useBulletShield && bulletPrefab != null)
        {
            shieldTimer -= Time.deltaTime;
            if (shieldTimer <= 0f)
            {
                shieldTimer = shieldInterval;
                if (shieldCoroutine != null) StopCoroutine(shieldCoroutine);
                shieldCoroutine = StartCoroutine(BulletShieldSequence());
            }
        }

        // Minions (fase 2+)
        if (currentPhase >= 2 && minionPrefab != null && spawnPoints != null && spawnPoints.Length > 0)
        {
            minionTimer -= Time.deltaTime;
            if (minionTimer <= 0f)
            {
                minionTimer = minionSpawnInterval;
                SpawnMinions();
            }
        }

        // Dash (fase 3)
        if (currentPhase >= 3 && useDash)
        {
            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0f)
            {
                dashTimer = dashInterval;
                StartCoroutine(DashAway());
            }
        }
    }

    private bool CanShoot()
    {
        return (!onlyFireInRange || PlayerInRange()) && HasLineOfSight() && !PlayerIsInvisible();
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Rotação

    private void UpdateRotation()
    {
        if (playerTransform == null) return;

        Vector2 dir = (playerTransform.position - Pivot.position).normalized;
        float targetAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f + spriteUpAngle;
        float currentAngle = Pivot.eulerAngles.z;

        float newAngle = rotationSpeed > 0f
            ? Mathf.MoveTowardsAngle(currentAngle, targetAngle, rotationSpeed * Time.deltaTime)
            : targetAngle;

        Pivot.rotation = Quaternion.Euler(0f, 0f, newAngle);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Disparo Normal + Spread

    private IEnumerator ShootSequence()
    {
        if (isShooting) yield break;
        isShooting = true;

        FireSingleBullet((Vector2)playerTransform.position - (Vector2)firePoint.position);

        if (shootAnimCoroutine != null) StopCoroutine(shootAnimCoroutine);
        shootAnimCoroutine = StartCoroutine(PlayShootAnimation());
        yield return shootAnimCoroutine;

        isShooting = false;
    }

    private IEnumerator SpreadShotSequence()
    {
        // Pequeno aviso
        if (cannonSpriteRenderer != null)
            cannonSpriteRenderer.color = Color.yellow;
        yield return new WaitForSeconds(0.4f);
        if (cannonSpriteRenderer != null)
            cannonSpriteRenderer.color = originalSpriteColor;

        if (playerTransform == null) yield break;

        Vector2 baseDir = ((Vector2)playerTransform.position - (Vector2)firePoint.position).normalized;
        float baseAngle = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
        float step = spreadBulletCount > 1 ? spreadAngle / (spreadBulletCount - 1) : 0f;
        float startAngle = baseAngle - spreadAngle * 0.5f;

        for (int i = 0; i < spreadBulletCount; i++)
        {
            float angle = (startAngle + step * i) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            FireSingleBullet(dir);
        }

        if (shootAnimCoroutine != null) StopCoroutine(shootAnimCoroutine);
        shootAnimCoroutine = StartCoroutine(PlayShootAnimation());
        yield return shootAnimCoroutine;
    }

    private void FireSingleBullet(Vector2 direction)
    {
        if (bulletPrefab == null) return;

        PlayShootSound();

        direction.Normalize();

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        if (bulletSpawnForwardOffset != 0f)
            spawnPos += (Vector3)(direction * bulletSpawnForwardOffset);

        var bulletGO = Instantiate(bulletPrefab, spawnPos, Quaternion.identity);

        if (selfCollisionIgnoreTime > 0f && cachedBossColliders != null)
        {
            var bulletColliders = bulletGO.GetComponentsInChildren<Collider2D>();
            if (bulletColliders != null)
            {
                foreach (var bossCol in cachedBossColliders)
                    foreach (var bulletCol in bulletColliders)
                        if (bossCol != null && bulletCol != null)
                            Physics2D.IgnoreCollision(bossCol, bulletCol, true);

                StartCoroutine(ReenableCollisionAfterDelay(bulletColliders, selfCollisionIgnoreTime));
            }
        }

        var bullet = bulletGO.GetComponent<BalaoProjectile>();
        if (bullet != null)
            bullet.Initialize(playerTransform, direction, projectileSpeed);
    }

    private void PlayShootSound()
    {
        if (shootClip == null) return;
        if (bossAudioSource == null) return;
        if (shootVolume <= 0f) return;

        bossAudioSource.PlayOneShot(shootClip, shootVolume);
    }

    private void PlayDestroySound()
    {
        if (destroyClip == null) return;
        if (destroyVolume <= 0f) return;

        var go = new GameObject("BossCannon_DestroySFX");
        go.transform.position = transform.position;

        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = false;
        src.clip = destroyClip;
        src.volume = destroyVolume;

        if (bossAudioSource != null)
        {
            src.outputAudioMixerGroup = bossAudioSource.outputAudioMixerGroup;
            src.spatialBlend = bossAudioSource.spatialBlend;
        }

        src.pitch = Mathf.Clamp(Time.timeScale, 0.05f, 3f);

        src.Play();
        Destroy(go, destroyClip.length / Mathf.Max(0.05f, Mathf.Abs(src.pitch)));
    }

    private IEnumerator ReenableCollisionAfterDelay(Collider2D[] bulletColliders, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (cachedBossColliders == null || bulletColliders == null) yield break;

        foreach (var bossCol in cachedBossColliders)
            foreach (var bulletCol in bulletColliders)
                if (bossCol != null && bulletCol != null)
                    Physics2D.IgnoreCollision(bossCol, bulletCol, false);
    }

    private IEnumerator PlayShootAnimation()
    {
        if (cannonSpriteRenderer == null || shootSprites == null || shootSprites.Length == 0) yield break;

        float frameTime = shootAnimFrameRate > 0f ? 1f / shootAnimFrameRate : 0.05f;
        foreach (var sprite in shootSprites)
        {
            if (sprite != null) cannonSpriteRenderer.sprite = sprite;
            yield return new WaitForSeconds(frameTime);
        }

        if (idleSprite != null) cannonSpriteRenderer.sprite = idleSprite;
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Beam Laser
    // ──────────────────────────────────────────────────────────────────────────
    // O beam laser requer que o jogador USE O ESCUDO/BLOQUEIO para sobreviver.
    // Dá um aviso de 1.5 seg (linha vermelha semi-transparente) antes de disparar.
    // Quando activo, destrói qualquer coisa na linha (excepto o jogador com escudo).
    // ──────────────────────────────────────────────────────────────────────────

    private IEnumerator FireBeam()
    {
        if (firePoint == null) firePoint = transform;

        // Criar o objecto do beam
        GameObject beamGO = beamPrefab != null
            ? Instantiate(beamPrefab, firePoint.position, Quaternion.identity)
            : CreateDefaultBeam();

        if (beamGO == null) yield break;

        activeBeam = beamGO;
        var lr = beamGO.GetComponent<LineRenderer>();
        if (lr == null) { Destroy(beamGO); yield break; }

        activeBeamLine = lr;
        lr.positionCount = 2;

        // ── FASE DE AVISO ──
        lr.startColor = beamWarningColor;
        lr.endColor = beamWarningColor;
        lr.startWidth = beamWidth * 0.3f;
        lr.endWidth = beamWidth * 0.3f;

        float warningTimer = 0f;
        while (warningTimer < beamWarningDuration)
        {
            warningTimer += Time.deltaTime;
            Vector2 dir = GetBeamDirection();
            UpdateBeamVisual(lr, dir, 50f);

            // Piscar
            lr.enabled = Mathf.Sin(warningTimer * 20f) > 0f;
            yield return null;
        }

        lr.enabled = true;

        // ── FASE ACTIVA ──
        lr.startColor = beamActiveColor;
        lr.endColor = beamActiveColor;
        lr.startWidth = beamWidth;
        lr.endWidth = beamWidth * 0.1f;

        float activeTimer = 0f;
        while (activeTimer < beamActiveDuration)
        {
            activeTimer += Time.deltaTime;
            Vector2 dir = GetBeamDirection();
            UpdateBeamVisual(lr, dir, 50f);
            DamageAlongBeam(dir, 50f);
            yield return null;
        }

        // Limpar
        CleanupBeam();
    }

    private IEnumerator FireSpinBeam()
    {
        if (firePoint == null) firePoint = transform;
        // Beam giratório — o jogador PRECISA de dar DASH para fugir
        GameObject beamGO = spinBeamPrefab != null
            ? Instantiate(spinBeamPrefab, firePoint.position, Quaternion.identity)
            : CreateDefaultBeam();

        if (beamGO == null) yield break;

        var lr = beamGO.GetComponent<LineRenderer>();
        if (lr == null) { Destroy(beamGO); yield break; }

        lr.positionCount = 2;
        lr.startColor = new Color(1f, 0.5f, 0f, 1f);
        lr.endColor = new Color(1f, 0.5f, 0f, 0f);
        lr.startWidth = beamWidth * 1.2f;
        lr.endWidth = beamWidth * 0.05f;

        // Aviso
        if (cannonSpriteRenderer != null)
            cannonSpriteRenderer.color = new Color(1f, 0.5f, 0f);
        yield return new WaitForSeconds(1f);
        if (cannonSpriteRenderer != null)
            cannonSpriteRenderer.color = originalSpriteColor;

        float currentAngle = 0f;
        float elapsed = 0f;

        while (elapsed < spinBeamDuration)
        {
            elapsed += Time.deltaTime;
            currentAngle += spinBeamRotationSpeed * Time.deltaTime;

            Vector2 dir = new Vector2(
                Mathf.Cos(currentAngle * Mathf.Deg2Rad),
                Mathf.Sin(currentAngle * Mathf.Deg2Rad)
            );

            Vector3 origin = firePoint.position;
            beamGO.transform.position = origin;
            lr.SetPosition(0, origin);
            lr.SetPosition(1, origin + (Vector3)(dir * 50f));

            DamageAlongBeam(dir, 50f);
            yield return null;
        }

        Destroy(beamGO);
    }

    private Vector2 GetBeamDirection()
    {
        return playerTransform != null
            ? ((Vector2)playerTransform.position - (Vector2)firePoint.position).normalized
            : (Vector2)Pivot.up;
    }

    private void UpdateBeamVisual(LineRenderer lr, Vector2 dir, float length)
    {
        Vector3 origin = firePoint.position;
        lr.SetPosition(0, origin);
        lr.SetPosition(1, origin + (Vector3)(dir * length));
        if (activeBeam != null)
            activeBeam.transform.position = origin;
    }

    /// <summary>
    /// Usa OverlapBoxAll para detetar e matar tudo ao longo do beam.
    /// O jogador com escudo activo é ignorado — incentiva o uso do poder de escudo.
    /// </summary>
    private void DamageAlongBeam(Vector2 dir, float length)
    {
        Vector2 origin = firePoint.position;
        Vector2 center = origin + dir * (length * 0.5f);
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Vector2 size = new Vector2(length, beamWidth);

        var hits = Physics2D.OverlapBoxAll(center, size, angle, beamHitLayers);
        foreach (var hit in hits)
        {
            if (hit == null) continue;

            // Ignorar o próprio boss
            if (hit.GetComponentInParent<BalaoBossCannon>() != null) continue;

            // Verificar se o jogador tem escudo activo
            if (hit.CompareTag(playerTag))
            {
                var inventory = hit.GetComponentInParent<BalaoInventory>();
                if (inventory != null && inventory.HasShield) continue; // Escudo protege!

                // O beam atinge o jogador — drena o ar do balão como "dano"
                var player = hit.GetComponentInParent<BalaoGamePlayer>();
                if (player != null)
                    player.DrainAirByBeam();
                continue;
            }

            // Apenas destruir projéteis repelidos pelo jogador — nunca as balas do próprio boss
            var proj = hit.GetComponentInParent<BalaoProjectile>();
            if (proj != null)
            {
                if (proj.IsRepelled && beamDestroysProjectiles)
                    Destroy(proj.gameObject);
                // else: bala do boss — ignorar completamente OR beam não destrói projéteis
            }
        }
    }

    private GameObject CreateDefaultBeam()
    {
        // Cria um beam básico via LineRenderer caso não haja prefab atribuído
        var go = new GameObject("BossBeam");
        var lr = go.AddComponent<LineRenderer>();
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.sortingOrder = 10;
        return go;
    }

    private void CleanupBeam()
    {
        if (activeBeam != null)
        {
            Destroy(activeBeam);
            activeBeam = null;
            activeBeamLine = null;
        }
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Escudo de Balas
    // ──────────────────────────────────────────────────────────────────────────
    // O escudo de balas cria projéteis em órbita.
    // Para o jogador passar perto do boss, tem de ficar INVISÍVEL.
    // Após a duração, as balas são disparadas em todas as direcções.
    // ──────────────────────────────────────────────────────────────────────────

    private IEnumerator BulletShieldSequence()
    {
        CleanupShield();

        // Criar balas em órbita
        for (int i = 0; i < shieldBulletCount; i++)
        {
            float angle = (360f / shieldBulletCount) * i * Mathf.Deg2Rad;
            Vector3 pos = transform.position + new Vector3(
                Mathf.Cos(angle) * shieldOrbitRadius,
                Mathf.Sin(angle) * shieldOrbitRadius,
                0f);

            if (bulletPrefab == null) continue;
            var b = Instantiate(bulletPrefab, pos, Quaternion.identity);

            // Desactivar o comportamento de projétil enquanto orbita
            var proj = b.GetComponent<BalaoProjectile>();
            if (proj != null) proj.enabled = false;

            // Ignorar colisão com o boss
            if (cachedBossColliders != null)
            {
                var bCols = b.GetComponentsInChildren<Collider2D>();
                foreach (var bc in cachedBossColliders)
                    foreach (var bb in bCols)
                        if (bc != null && bb != null)
                            Physics2D.IgnoreCollision(bc, bb, true);
            }

            shieldBullets.Add(b);
        }

        // Animar órbita
        float elapsed = 0f;
        float orbitAngle = 0f;

        while (elapsed < shieldDuration && shieldBullets.Count > 0)
        {
            elapsed += Time.deltaTime;
            orbitAngle += shieldOrbitSpeed * Time.deltaTime;

            for (int i = 0; i < shieldBullets.Count; i++)
            {
                if (shieldBullets[i] == null) continue;
                float a = (orbitAngle + (360f / shieldBullets.Count) * i) * Mathf.Deg2Rad;
                shieldBullets[i].transform.position = transform.position + new Vector3(
                    Mathf.Cos(a) * shieldOrbitRadius,
                    Mathf.Sin(a) * shieldOrbitRadius,
                    0f);
            }
            yield return null;
        }

        // Disparar todas as balas para fora
        for (int i = 0; i < shieldBullets.Count; i++)
        {
            if (shieldBullets[i] == null) continue;

            Vector2 outDir = (shieldBullets[i].transform.position - transform.position).normalized;

            var proj = shieldBullets[i].GetComponent<BalaoProjectile>();
            if (proj != null)
            {
                proj.enabled = true;
                proj.Initialize(playerTransform, outDir, projectileSpeed * 1.3f);
            }
        }

        shieldBullets.Clear();
    }

    private void CleanupShield()
    {
        foreach (var b in shieldBullets)
            if (b != null) Destroy(b);
        shieldBullets.Clear();
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Minions

    private void SpawnMinions()
    {
        if (minionPrefab == null || spawnPoints == null || spawnPoints.Length == 0) return;

        // Embaralhar spawn points
        var shuffled = new List<Transform>(spawnPoints);
        for (int i = shuffled.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
        }

        int count = Mathf.Min(minionsPerWave, shuffled.Count);
        for (int i = 0; i < count; i++)
            if (shuffled[i] != null)
            {
                var go = Instantiate(minionPrefab, shuffled[i].position, Quaternion.identity);
                var minion = go.GetComponent<BalaoBossMinion>();
                if (minion != null)
                    minion.Initialize(transform, playerTransform);
            }
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Dash
    // ──────────────────────────────────────────────────────────────────────────
    // O boss faz dash para longe do jogador, obrigando-o a reposicionar-se
    // e a usar o DASH para alcançar as suas balas repelidas.
    // ──────────────────────────────────────────────────────────────────────────

    private IEnumerator DashAway()
    {
        if (playerTransform == null) yield break;

        Vector2 startPos = transform.position;
        Vector2 awayVec = startPos - (Vector2)playerTransform.position;
        if (awayVec.sqrMagnitude < 0.0001f) yield break;

        Vector2 awayDir = awayVec.normalized;
        Vector2 targetPos = ComputeDashTarget(startPos, awayDir);

        if (dashDuration <= 0f)
        {
            transform.position = targetPos;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < dashDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / dashDuration);
            transform.position = Vector2.Lerp(startPos, targetPos, t);
            yield return null;
        }

        transform.position = targetPos;
    }

    private Vector2 ComputeDashTarget(Vector2 startPos, Vector2 direction)
    {
        float desiredDistance = Mathf.Max(0f, dashDistance);
        if (desiredDistance <= 0f) return startPos;
        if (direction.sqrMagnitude < 0.0001f) return startPos;

        Vector2 dir = direction.normalized;
        float allowedDistance = desiredDistance;

        // 1) Respeitar colisões (parar no primeiro collider em wallLayers)
        if (wallLayers.value != 0 && cachedBossColliders != null && cachedBossColliders.Length > 0)
        {
            var filter = new ContactFilter2D();
            filter.SetLayerMask(wallLayers);
            filter.useTriggers = false;

            float minHitDistance = float.PositiveInfinity;
            for (int c = 0; c < cachedBossColliders.Length; c++)
            {
                var col = cachedBossColliders[c];
                if (col == null) continue;

                int hitCount = col.Cast(dir, filter, dashCastHits, desiredDistance);
                for (int i = 0; i < hitCount; i++)
                {
                    var hit = dashCastHits[i];
                    if (hit.collider == null) continue;
                    if (IsSelfCollider(hit.collider)) continue;

                    if (hit.distance < minHitDistance)
                        minHitDistance = hit.distance;
                }
            }

            if (!float.IsPositiveInfinity(minHitDistance))
            {
                float skin = Mathf.Max(0f, dashCollisionSkin);
                allowedDistance = Mathf.Clamp(minHitDistance - skin, 0f, desiredDistance);
            }
        }

        Vector2 targetPos = startPos + dir * allowedDistance;

        // 2) (Opcional) Clamp dentro da arena
        if (dashBoundsCollider != null)
        {
            Bounds arena = dashBoundsCollider.bounds;
            Vector2 ext = GetBossExtents();

            float minX = arena.min.x + ext.x;
            float maxX = arena.max.x - ext.x;
            float minY = arena.min.y + ext.y;
            float maxY = arena.max.y - ext.y;

            targetPos.x = Mathf.Clamp(targetPos.x, minX, maxX);
            targetPos.y = Mathf.Clamp(targetPos.y, minY, maxY);
        }

        return targetPos;
    }

    private bool IsSelfCollider(Collider2D other)
    {
        if (other == null) return false;
        if (cachedBossColliders == null) return false;

        for (int i = 0; i < cachedBossColliders.Length; i++)
            if (cachedBossColliders[i] == other)
                return true;

        return false;
    }

    private Vector2 GetBossExtents()
    {
        if (cachedBossColliders == null || cachedBossColliders.Length == 0)
            return Vector2.zero;

        bool hasBounds = false;
        Bounds combined = default;
        for (int i = 0; i < cachedBossColliders.Length; i++)
        {
            var col = cachedBossColliders[i];
            if (col == null) continue;

            if (!hasBounds)
            {
                combined = col.bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(col.bounds);
            }
        }

        return hasBounds ? (Vector2)combined.extents : Vector2.zero;
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Vida / Dano

    private void SetupHealthSlider()
    {
        if (bossHealthSlider == null) return;
        bossHealthSlider.minValue = 0;
        bossHealthSlider.maxValue = Mathf.Max(1, maxHealth);
        bossHealthSlider.wholeNumbers = false;
        bossHealthSlider.interactable = false;
    }

    private void UpdateHealthSlider()
    {
        if (bossHealthSlider == null) return;
        bossHealthSlider.value = Mathf.Clamp(currentHealth, 0, maxHealth);
    }

    public void TakeDamage(int amount) => TakeDamage((float)amount);

    public void TakeDamage(float amount)
    {
        if (isDead || isImmune || amount <= 0f) return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        UpdateHealthSlider();
        StartCoroutine(DamageFlash());

        if (currentHealth <= 0f)
            Die();
    }

    private IEnumerator DamageFlash()
    {
        isImmune = true;
        if (cannonSpriteRenderer != null)
            cannonSpriteRenderer.color = damageFlashColor;

        yield return new WaitForSeconds(damageImmunityTime);

        if (cannonSpriteRenderer != null)
            cannonSpriteRenderer.color = originalSpriteColor;
        isImmune = false;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        StopAllCoroutines();
        CleanupBeam();
        CleanupShield();

        if (hideSliderOnDeath && bossHealthSlider != null)
            bossHealthSlider.gameObject.SetActive(false);

        if (cachedBossColliders != null)
            foreach (var col in cachedBossColliders)
                if (col != null) col.enabled = false;

        StartCoroutine(DeathSequence());
    }

    private IEnumerator DeathSequence()
    {
        // Flash de morte espectacular
        if (cannonSpriteRenderer != null)
        {
            for (int i = 0; i < 10; i++)
            {
                cannonSpriteRenderer.color = Color.white;
                yield return new WaitForSeconds(0.07f);
                cannonSpriteRenderer.color = Color.red;
                yield return new WaitForSeconds(0.07f);
            }
        }

        yield return new WaitForSeconds(Mathf.Max(0f, destroyDelay - 1.4f));

        if (loadVictorySceneOnDeath && !string.IsNullOrWhiteSpace(victorySceneName))
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(victorySceneName);
            yield break;
        }

        if (destroyOnDeath)
            Destroy(gameObject);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Colisões (recebe dano de balas repelidas)

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isDead || other == null) return;

        var projectile = other.GetComponentInParent<BalaoProjectile>();
        if (projectile == null || !projectile.IsRepelled) return;

        TakeDamage(damagePerRepelledBullet);
        Destroy(projectile.gameObject);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (isDead || collision.collider == null) return;

        var projectile = collision.collider.GetComponentInParent<BalaoProjectile>();
        if (projectile == null || !projectile.IsRepelled) return;

        TakeDamage(damagePerRepelledBullet);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Auxiliares

    private bool PlayerInRange()
    {
        return playerTransform != null &&
               Vector2.Distance(transform.position, playerTransform.position) <= detectionRange;
    }

    private bool PlayerIsInvisible()
    {
        if (playerTransform == null) return false;
        var inv = playerTransform.GetComponent<BalaoInventory>();
        return inv != null && inv.IsInvisible;
    }

    private bool HasLineOfSight()
    {
        if (playerTransform == null) return false;

        Vector2 origin = firePoint.position;
        Vector2 target = playerTransform.position;
        Vector2 dir = target - origin;

        var hits = Physics2D.RaycastAll(origin, dir.normalized, dir.magnitude, wallLayers);
        bool clear = true;

        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.GetComponentInParent<BalaoBossCannon>() != null) continue;

            // Colliders do jogador (inclui shield/repel) não devem bloquear line of sight.
            if (hit.collider.GetComponentInParent<BalaoGamePlayer>() != null) continue;
            if (hit.collider.CompareTag(playerTag)) continue;
            clear = false;
            break;
        }

        if (debugLinecast)
            Debug.DrawLine(origin, target, clear ? Color.green : Color.red);

        return clear;
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Debug (testes via botões no Inspector)

    public void Debug_FireBeamNow()
    {
        if (!Application.isPlaying) return;

        if (playerTransform == null)
            Debug.LogWarning("[BalaoBossCannon] playerTransform não encontrado — o beam vai disparar numa direção padrão.", this);

        StartCoroutine(FireBeam());
    }

    public void Debug_FireSpinBeamNow()
    {
        if (!Application.isPlaying) return;

        StartCoroutine(FireSpinBeam());
    }

    public void Debug_SpreadShotNow()
    {
        if (!Application.isPlaying) return;
        if (bulletPrefab == null)
        {
            Debug.LogWarning("[BalaoBossCannon] bulletPrefab não atribuído.", this);
            return;
        }
        if (playerTransform == null)
        {
            Debug.LogWarning("[BalaoBossCannon] playerTransform não encontrado.", this);
            return;
        }

        StartCoroutine(SpreadShotSequence());
    }

    public void Debug_ShootOnceNow()
    {
        if (!Application.isPlaying) return;
        if (bulletPrefab == null)
        {
            Debug.LogWarning("[BalaoBossCannon] bulletPrefab não atribuído.", this);
            return;
        }
        if (playerTransform == null)
        {
            Debug.LogWarning("[BalaoBossCannon] playerTransform não encontrado.", this);
            return;
        }

        StartCoroutine(ShootSequence());
    }

    public void Debug_BulletShieldNow()
    {
        if (!Application.isPlaying) return;
        if (!useBulletShield)
        {
            Debug.LogWarning("[BalaoBossCannon] useBulletShield está desativado.", this);
            return;
        }
        if (bulletPrefab == null)
        {
            Debug.LogWarning("[BalaoBossCannon] bulletPrefab não atribuído.", this);
            return;
        }

        if (shieldCoroutine != null) StopCoroutine(shieldCoroutine);
        shieldCoroutine = StartCoroutine(BulletShieldSequence());
    }

    public void Debug_SpawnMinionsNow()
    {
        if (!Application.isPlaying) return;
        if (minionPrefab == null)
        {
            Debug.LogWarning("[BalaoBossCannon] minionPrefab não atribuído.", this);
            return;
        }
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("[BalaoBossCannon] spawnPoints vazio.", this);
            return;
        }

        SpawnMinions();
    }

    public void Debug_DashAwayNow()
    {
        if (!Application.isPlaying) return;
        if (!useDash)
        {
            Debug.LogWarning("[BalaoBossCannon] useDash está desativado.", this);
            return;
        }
        if (playerTransform == null)
        {
            Debug.LogWarning("[BalaoBossCannon] playerTransform não encontrado.", this);
            return;
        }

        StartCoroutine(DashAway());
    }

    public void Debug_SetPhase(int phase)
    {
        if (!Application.isPlaying) return;
        phase = Mathf.Clamp(phase, 1, 3);
        if (phase == currentPhase) return;

        currentPhase = phase;
        OnPhaseChanged(currentPhase);
    }

    public void Debug_ResetAttackTimers()
    {
        if (!Application.isPlaying) return;

        fireTimer = 0f;
        spreadShotTimer = 0f;
        beamTimer = 0f;
        spinBeamTimer = 0f;
        shieldTimer = 0f;
        minionTimer = 0f;
        dashTimer = 0f;
    }

    public void Debug_CleanupAttacks()
    {
        if (!Application.isPlaying) return;
        CleanupBeam();
        CleanupShield();
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Gizmos

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = gizmoColor;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.yellow;
        if (Pivot != null)
            Gizmos.DrawRay(Pivot.position, Pivot.up * 2f);

        // Mostrar o raio do escudo de balas
        Gizmos.color = new Color(0f, 0.8f, 1f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, shieldOrbitRadius);
    }

    #endregion
}

// ══════════════════════════════════════════════════════════════════════════════
// NOTA: Este script referencia os seguintes membros que deves garantir que
// existem nos teus outros scripts:
//
//   BalaoInventory.IsInvisible   (já existia)
//   BalaoInventory.IsShielded    (NOVO — precisas de adicionar esta propriedade)
//   BalaoGamePlayer.TakeDamage() (adapta ao teu sistema de dano existente)
//   BalaoHealth.TakeDamage()     (componente de vida para minions/obstáculos)
//   BalaoProjectile.IsRepelled   (já existia)
//   BalaoProjectile.Initialize() (já existia)
// ══════════════════════════════════════════════════════════════════════════════