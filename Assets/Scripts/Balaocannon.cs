using System.Collections;
using UnityEngine;

/// <summary>
/// Canhão que roda para o jogador antes de disparar e reproduz animação de disparo.
/// </summary>
public class BalaoCannon : MonoBehaviour
{
    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Disparo
    [Header("Disparo")]
    [Tooltip("Prefab do projétil a instanciar.")]
    [SerializeField] private GameObject bulletPrefab;
    [Tooltip("Ponto de origem do disparo. Se vazio usa a posição do canhão.")]
    [SerializeField] private Transform firePoint;
    [Tooltip("Cadência de tiro em disparos por segundo.")]
    [SerializeField] private float fireRate = 1.5f;

    [Tooltip("Velocidade do projétil disparado por este canhão. (0 = usar a velocidade do prefab do projétil)")]
    [SerializeField] private float projectileSpeed = 8f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Áudio
    [Header("Áudio")]
    [Tooltip("AudioSource para reproduzir o som do tiro (PlayOneShot). Se vazio tenta usar um AudioSource no mesmo GameObject.")]
    [SerializeField] private AudioSource cannonAudioSource;
    [SerializeField] private AudioClip shootClip;
    [SerializeField, Range(0f, 1f)] private float shootVolume = 1f;

    [Tooltip("Som tocado quando a torreta é destruída.")]
    [SerializeField] private AudioClip destroyClip;
    [SerializeField, Range(0f, 1f)] private float destroyVolume = 1f;

    [Header("Áudio — Rotação")]
    [Tooltip("Som em loop para rotação da torreta (volume/pitch seguem a velocidade de rotação).")]
    [SerializeField] private AudioSource rotationAudioSource;
    [SerializeField] private AudioClip rotationLoopClip;
    [SerializeField] private float rotationMinDegPerSecForSound = 25f;
    [SerializeField] private float rotationMaxDegPerSecForSound = 180f;
    [SerializeField, Range(0f, 1f)] private float rotationMaxVolume = 0.45f;
    [SerializeField] private Vector2 rotationPitchRange = new Vector2(0.9f, 1.1f);
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Rotação
    [Header("Rotação")]
    [Tooltip("O canhão roda para olhar para o jogador antes de disparar.")]
    [SerializeField] private bool rotateToPlayer = true;
    [Tooltip("Velocidade de rotação em graus/segundo.")]
    [SerializeField] private float rotationSpeed = 180f;
    [Tooltip("Ângulo base do sprite (0 = sprite aponta para cima).")]
    [SerializeField] private float spriteUpAngle = 0f;
    [Tooltip("Parte do canhão que roda. Se vazio, roda o próprio GameObject.")]
    [SerializeField] private Transform rotatingPart;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Animação de Disparo
    [Header("Animação de Disparo")]
    [SerializeField] private SpriteRenderer cannonSpriteRenderer;
    [Tooltip("Frames da animação de disparo (reproduzidos uma vez por tiro).")]
    [SerializeField] private Sprite[] shootSprites;
    [Tooltip("Sprite idle (exibido quando não está a disparar).")]
    [SerializeField] private Sprite idleSprite;
    [SerializeField] private float shootAnimFrameRate = 16f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Morte (Blink)
    [Header("Morte (Blink)")]
    [Tooltip("Se ativo, ao morrer a torreta pisca por alguns segundos antes de ser destruída.")]
    [SerializeField] private bool blinkOnDeath = true;
    [SerializeField, Min(0f)] private float deathBlinkDuration = 0.6f;
    [SerializeField, Min(0.01f)] private float deathBlinkInterval = 0.08f;
    [SerializeField, Range(0f, 1f)] private float deathBlinkMinAlpha = 0.1f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Deteção
    [Header("Deteção do Jogador")]
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Se true, o canhão só dispara quando o jogador está no range.")]
    [SerializeField] private bool onlyFireInRange = false;
    [SerializeField] private float detectionRange = 15f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Line of Sight
    [Header("Line of Sight")]
    [Tooltip("Layers consideradas parede/obstáculo. O canhão não dispara se houver algo no caminho.")]
    [SerializeField] private LayerMask wallLayers = Physics2D.DefaultRaycastLayers;
    [Tooltip("Se true, desenha o linecast no editor enquanto o jogo corre.")]
    [SerializeField] private bool debugLinecast = true;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Gizmos
    [Header("Gizmos")]
    [SerializeField] private Color gizmoColor = new Color(1f, 0.3f, 0.3f, 0.4f);
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Privados
    private Transform playerTransform;
    private float fireTimer;
    private bool isShooting;
    private Coroutine shootAnimCoroutine;
    private Transform Pivot => rotatingPart != null ? rotatingPart : transform;

    private float lastAngleZ;
    private float rotationBaseVolume = 1f;

    private bool isDead;
    private Coroutine deathCoroutine;
    private Color originalSpriteColor;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Lifecycle
    private void Start()
    {
        var playerObj = GameObject.FindGameObjectWithTag(playerTag);
        if (playerObj != null) playerTransform = playerObj.transform;

        if (firePoint == null) firePoint = transform;

        fireTimer = 1f / Mathf.Max(fireRate, 0.01f);

        if (cannonAudioSource == null)
            cannonAudioSource = GetComponent<AudioSource>();

        EnsureRotationAudioSource();
        lastAngleZ = Pivot.eulerAngles.z;

        if (idleSprite != null && cannonSpriteRenderer != null)
            cannonSpriteRenderer.sprite = idleSprite;

        if (cannonSpriteRenderer != null)
            originalSpriteColor = cannonSpriteRenderer.color;
    }

    private void OnDisable()
    {
        StopRotationAudio();
    }

    private void OnDestroy()
    {
        if (!Application.isPlaying) return;
        PlayDestroySound();
    }

    private void Update()
    {
        if (isDead) return;

        if (rotateToPlayer) UpdateRotation();
        else StopRotationAudio();

        if (bulletPrefab == null) return;

        fireTimer -= Time.deltaTime;

        if (fireTimer <= 0f)
        {
            fireTimer = 1f / Mathf.Max(fireRate, 0.01f);

            if ((!onlyFireInRange || PlayerInRange()) && HasLineOfSight() && !PlayerIsInvisible())
                StartCoroutine(ShootSequence());
        }

        UpdateRotationAudio();
    }

    /// <summary>
    /// Mata a torreta com um pequeno blink antes de destruir.
    /// Chamado pelos projéteis repelidos.
    /// </summary>
    public void Die()
    {
        if (isDead) return;
        isDead = true;

        // Para som/anim/tiro
        StopRotationAudio();
        if (shootAnimCoroutine != null)
        {
            StopCoroutine(shootAnimCoroutine);
            shootAnimCoroutine = null;
        }

        // Desliga colisores para não levar múltiplos hits durante o blink
        var cols = GetComponentsInChildren<Collider2D>();
        if (cols != null)
        {
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null) cols[i].enabled = false;
        }

        if (deathCoroutine != null) StopCoroutine(deathCoroutine);
        deathCoroutine = StartCoroutine(DeathBlinkThenDestroy());
    }

    private IEnumerator DeathBlinkThenDestroy()
    {
        if (!blinkOnDeath || deathBlinkDuration <= 0f || cannonSpriteRenderer == null)
        {
            Destroy(gameObject);
            yield break;
        }

        float elapsed = 0f;
        bool high = true;

        while (elapsed < deathBlinkDuration)
        {
            float a = high ? originalSpriteColor.a : Mathf.Clamp01(deathBlinkMinAlpha);
            var c = cannonSpriteRenderer.color;
            c.a = a;
            cannonSpriteRenderer.color = c;

            high = !high;
            float step = Mathf.Min(deathBlinkInterval, deathBlinkDuration - elapsed);
            elapsed += step;
            yield return new WaitForSecondsRealtime(step);
        }

        // Restaura antes de destruir
        var restore = cannonSpriteRenderer.color;
        restore.a = originalSpriteColor.a;
        cannonSpriteRenderer.color = restore;

        Destroy(gameObject);
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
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

    private void EnsureRotationAudioSource()
    {
        if (rotationAudioSource != null)
        {
            rotationBaseVolume = Mathf.Max(0f, rotationAudioSource.volume);
            rotationAudioSource.loop = true;
            return;
        }

        if (rotationLoopClip == null) return;

        // Cria um AudioSource dedicado (loop) para não interferir com o som do tiro.
        rotationAudioSource = gameObject.AddComponent<AudioSource>();
        rotationAudioSource.playOnAwake = false;
        rotationAudioSource.loop = true;

        if (cannonAudioSource != null)
        {
            rotationAudioSource.outputAudioMixerGroup = cannonAudioSource.outputAudioMixerGroup;
            rotationAudioSource.mute = cannonAudioSource.mute;
            rotationAudioSource.bypassEffects = cannonAudioSource.bypassEffects;
            rotationAudioSource.bypassListenerEffects = cannonAudioSource.bypassListenerEffects;
            rotationAudioSource.bypassReverbZones = cannonAudioSource.bypassReverbZones;
            rotationAudioSource.priority = cannonAudioSource.priority;
            rotationAudioSource.volume = cannonAudioSource.volume;
            rotationAudioSource.pitch = cannonAudioSource.pitch;
            rotationAudioSource.panStereo = cannonAudioSource.panStereo;
            rotationAudioSource.spatialBlend = cannonAudioSource.spatialBlend;
            rotationAudioSource.reverbZoneMix = cannonAudioSource.reverbZoneMix;
            rotationAudioSource.dopplerLevel = cannonAudioSource.dopplerLevel;
            rotationAudioSource.spread = cannonAudioSource.spread;
            rotationAudioSource.rolloffMode = cannonAudioSource.rolloffMode;
            rotationAudioSource.minDistance = cannonAudioSource.minDistance;
            rotationAudioSource.maxDistance = cannonAudioSource.maxDistance;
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

    // ──────────────────────────────────────────────────────────────────────────
    #region Disparo
    private IEnumerator ShootSequence()
    {
        if (isShooting) yield break;
        isShooting = true;

        // Dispara e anima ao mesmo tempo
        FireBullet();

        if (shootAnimCoroutine != null) StopCoroutine(shootAnimCoroutine);
        shootAnimCoroutine = StartCoroutine(PlayShootAnimation());
        yield return shootAnimCoroutine;

        isShooting = false;
    }

    private IEnumerator PlayShootAnimation()
    {
        if (cannonSpriteRenderer == null || shootSprites == null || shootSprites.Length == 0)
            yield break;

        float frameTime = shootAnimFrameRate > 0f ? 1f / shootAnimFrameRate : 0.05f;

        foreach (var sprite in shootSprites)
        {
            if (sprite != null) cannonSpriteRenderer.sprite = sprite;
            yield return new WaitForSeconds(frameTime);
        }

        if (idleSprite != null) cannonSpriteRenderer.sprite = idleSprite;
    }

    private void FireBullet()
    {
        Vector2 shootDir = playerTransform != null
            ? ((Vector2)playerTransform.position - (Vector2)firePoint.position).normalized
            : (Vector2)Pivot.up;

        PlayShootSound();

        var bulletGO = Instantiate(bulletPrefab, firePoint.position, Quaternion.identity);
        var bullet = bulletGO.GetComponent<BalaoProjectile>();

        if (bullet != null)
            bullet.Initialize(playerTransform, shootDir, projectileSpeed);
    }

    private void PlayShootSound()
    {
        if (shootClip == null) return;
        if (cannonAudioSource == null) return;
        if (shootVolume <= 0f) return;

        cannonAudioSource.PlayOneShot(shootClip, shootVolume);
    }

    private void PlayDestroySound()
    {
        if (destroyClip == null) return;
        if (destroyVolume <= 0f) return;

        // O objeto está a ser destruído; usa um one-shot AudioSource temporário.
        var go = new GameObject("Cannon_DestroySFX");
        go.transform.position = transform.position;

        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = false;
        src.clip = destroyClip;
        src.volume = destroyVolume;

        // Se existir um AudioSource base, copia o output mixer e o modo 2D/3D.
        if (cannonAudioSource != null)
        {
            src.outputAudioMixerGroup = cannonAudioSource.outputAudioMixerGroup;
            src.spatialBlend = cannonAudioSource.spatialBlend;
        }

        // Faz o som respeitar slow-mo (se houver).
        src.pitch = Mathf.Clamp(Time.timeScale, 0.05f, 3f);

        src.Play();
        Destroy(go, destroyClip.length / Mathf.Max(0.05f, Mathf.Abs(src.pitch)));
    }

    private bool PlayerInRange()
    {
        if (playerTransform == null) return false;
        return Vector2.Distance(transform.position, playerTransform.position) <= detectionRange;
    }

    private bool PlayerIsInvisible()
    {
        if (playerTransform == null) return false;
        var inventory = playerTransform.GetComponent<BalaoInventory>();
        return inventory != null && inventory.IsInvisible;
    }

    private bool HasLineOfSight()
    {
        if (playerTransform == null) return false;

        Vector2 origin = firePoint.position;
        Vector2 target = playerTransform.position;

        // Linecast da boca do canhão até ao jogador
        var hit = Physics2D.Linecast(origin, target, wallLayers);

        // Se não bateu em nada, ou bateu em qualquer collider pertencente ao jogador (inclui shield visual)
        bool clear = hit.collider == null
            || hit.collider.CompareTag(playerTag)
            || hit.collider.GetComponentInParent<BalaoGamePlayer>() != null;

        if (debugLinecast)
        {
            Debug.DrawLine(origin, target, clear ? Color.green : Color.red);
        }

        return clear;
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Gizmos
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = gizmoColor;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(Pivot.position, Pivot.up * 2f);
    }
    #endregion
}