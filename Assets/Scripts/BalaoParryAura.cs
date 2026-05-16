using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Aura de parry — se o jogador ativar Shield ou BulletRepel enquanto um projétil
/// está próximo (dentro de <see cref="parryWindow"/>), desencadeia uma onda circular
/// que se expande e destrói projéteis + inimigos ao seu alcance.
///
/// COMO USAR:
///   1. Coloca este script no mesmo GameObject que BalaoInventory / BalaoGamePlayer.
///   2. Subscreve os eventos do BalaoInventory em OnEnable/OnDisable (já feito aqui).
///   3. (Opcional) Atribui um prefab de efeito visual ao campo auraVisualPrefab.
///
/// DANO:
///   • Projéteis não repelidos → destruídos imediatamente.
///   • Minions (BalaoBossMinion) → TakeDamage(auraDamageToMinions).
///   • Boss (BalaoBossCannon) → NÃO é afetado (o boss só leva dano por parry directo).
///   • Qualquer Rigidbody2D dentro do raio → recebe impulso para longe.
/// </summary>
[RequireComponent(typeof(BalaoInventory))]
public class BalaoParryAura : MonoBehaviour
{
    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Janela de Parry
    [Header("Janela de Parry")]
    [Tooltip("Raio (unidades) dentro do qual tem de existir um projétil no momento da ativação para o parry ativar.")]
    [SerializeField] private float parryWindow = 3.5f;

    [Tooltip("Tag dos projéteis inimigos a detetar.")]
    [SerializeField] private string bulletTag = "Bullet";

    [Tooltip("Layer mask para detetar projéteis e inimigos durante a expansão da aura.")]
    [SerializeField] private LayerMask auraHitLayers = Physics2D.AllLayers;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Aura
    [Header("Aura — Expansão")]
    [Tooltip("Raio máximo que a aura atinge.")]
    [SerializeField] private float auraMaxRadius = 6f;

    [Tooltip("Velocidade de expansão da aura (unidades/segundo).")]
    [SerializeField] private float auraExpandSpeed = 12f;

    [Tooltip("Espessura da onda (zona activa em unidades). Projéteis dentro desta faixa são destruídos.")]
    [SerializeField] private float auraThickness = 0.8f;

    [Header("Aura — Dano e Impulso")]
    [Tooltip("Dano aplicado a BalaoBossMinion ao ser atingido pela aura.")]
    [SerializeField] private int auraDamageToMinions = 3;

    [Tooltip("Força do impulso aplicado a Rigidbody2D atingidos pela aura.")]
    [SerializeField] private float auraKnockbackForce = 15f;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Visual
    [Header("Visual")]
    [Tooltip("Prefab do efeito visual da aura (SpriteRenderer circular, Line Renderer em anel, partículas, etc.). Instanciado na posição do jogador e destruído no fim.")]
    [SerializeField] private GameObject auraVisualPrefab;

    [Tooltip("Se true, gera um LineRenderer de fallback quando não há prefab atribuído.")]
    [SerializeField] private bool useFallbackVisual = true;

    [Tooltip("Cor interna da aura no fallback.")]
    [SerializeField] private Color auraColorInner = new Color(1f, 0.9f, 0.2f, 0.8f);

    [Tooltip("Cor externa (borda) da aura no fallback.")]
    [SerializeField] private Color auraColorOuter = new Color(1f, 0.4f, 0f, 0f);

    [Tooltip("Largura do anel do LineRenderer de fallback.")]
    [SerializeField] private float fallbackLineWidth = 0.15f;

    [Tooltip("Número de segmentos do círculo no LineRenderer de fallback.")]
    [SerializeField] private int fallbackSegments = 48;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Áudio
    [Header("Áudio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip parryActivateClip;
    [SerializeField, Range(0f, 1f)] private float parryVolume = 1f;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Inspector — Feedback no Jogador
    [Header("Feedback — Freeze Frame")]
    [Tooltip("Duração do freeze-frame ao activar o parry (0 = desligado).")]
    [SerializeField] private float freezeFrameDuration = 0.07f;

    [Tooltip("Time.timeScale durante o freeze-frame.")]
    [SerializeField, Range(0f, 1f)] private float freezeTimeScale = 0.05f;

    [Header("Feedback — Flash do Sprite")]
    [Tooltip("Se true, o sprite do jogador faz flash ao activar o parry.")]
    [SerializeField] private bool flashSpriteOnParry = true;

    [SerializeField] private Color parryFlashColor = Color.white;
    [SerializeField] private float parryFlashDuration = 0.12f;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Estado Privado
    private BalaoInventory inventory;
    private SpriteRenderer spriteRenderer;
    private Color originalSpriteColor;

    // Regista os objectos já atingidos numa passagem da aura para não aplicar dano duas vezes
    private readonly HashSet<GameObject> hitThisWave = new HashSet<GameObject>();

    private bool auraRunning;
    private Coroutine auraCoroutine;
    private Coroutine freezeCoroutine;
    private Coroutine flashCoroutine;
    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Lifecycle

    private void Awake()
    {
        inventory = GetComponent<BalaoInventory>();

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null)
            originalSpriteColor = spriteRenderer.color;

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
    }

    private void OnEnable()
    {
        if (inventory != null)
            inventory.onPowerActivated.AddListener(OnPowerActivated);
    }

    private void OnDisable()
    {
        if (inventory != null)
            inventory.onPowerActivated.RemoveListener(OnPowerActivated);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Detecção de Parry

    private void OnPowerActivated(PowerType type)
    {
        // Só Shield e BulletRepel contam como parry
        if (type != PowerType.Shield && type != PowerType.BulletRepel)
            return;

        if (!HasNearbyBullet())
            return;

        TriggerParryAura();
    }

    /// <summary>
    /// Verifica se existe pelo menos um projétil inimigo (não repelido) dentro da janela de parry.
    /// </summary>
    private bool HasNearbyBullet()
    {
        var hits = Physics2D.OverlapCircleAll(transform.position, parryWindow, auraHitLayers);
        foreach (var hit in hits)
        {
            if (hit == null) continue;

            var proj = hit.GetComponentInParent<BalaoProjectile>();
            if (proj != null && !proj.IsRepelled)
                return true;

            // Fallback: qualquer coisa com a bullet tag e sem BalaoProjectile (compatibilidade)
            if (hit.CompareTag(bulletTag))
                return true;
        }
        return false;
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Trigger da Aura

    public void TriggerParryAura()
    {
        if (auraRunning)
        {
            // Reinicia para permitir parries encadeados
            if (auraCoroutine != null) StopCoroutine(auraCoroutine);
            auraRunning = false;
        }

        PlayParrySound();
        DoFreezeFrame();
        DoSpriteFlash();

        auraCoroutine = StartCoroutine(ExpandAura());
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Aura Expansion Coroutine

    private IEnumerator ExpandAura()
    {
        auraRunning = true;
        hitThisWave.Clear();

        // Visual
        GameObject visualGO = SpawnAuraVisual();
        LineRenderer lr = visualGO != null ? visualGO.GetComponent<LineRenderer>() : null;

        float currentRadius = 0f;
        float innerRadius = 0f;

        while (currentRadius < auraMaxRadius)
        {
            currentRadius += auraExpandSpeed * Time.deltaTime;
            currentRadius = Mathf.Min(currentRadius, auraMaxRadius);
            innerRadius = Mathf.Max(0f, currentRadius - auraThickness);

            // Actualiza visual
            if (lr != null)
                UpdateFallbackCircle(lr, currentRadius);
            else if (visualGO != null)
                visualGO.transform.localScale = Vector3.one * currentRadius * 2f;

            // Aplica dano no anel activo
            ApplyAuraDamage(currentRadius, innerRadius);

            yield return null;
        }

        // Destroy visual
        if (visualGO != null)
            Destroy(visualGO);

        hitThisWave.Clear();
        auraRunning = false;
    }

    /// <summary>
    /// Verifica todos os colliders no anel [innerRadius, outerRadius] e aplica efeitos.
    /// </summary>
    private void ApplyAuraDamage(float outerRadius, float innerRadius)
    {
        var hits = Physics2D.OverlapCircleAll(transform.position, outerRadius, auraHitLayers);

        foreach (var hit in hits)
        {
            if (hit == null) continue;

            // Filtrar pelo anel (innerRadius)
            float dist = Vector2.Distance(transform.position, hit.transform.position);
            if (dist < innerRadius) continue;

            // Ignorar o próprio jogador
            if (hit.GetComponentInParent<BalaoGamePlayer>() != null) continue;

            GameObject root = hit.attachedRigidbody != null
                ? hit.attachedRigidbody.gameObject
                : hit.gameObject;

            if (hitThisWave.Contains(root)) continue;
            hitThisWave.Add(root);

            // ── Projéteis inimigos ─────────────────────────────────────────
            var proj = hit.GetComponentInParent<BalaoProjectile>();
            if (proj != null && !proj.IsRepelled)
            {
                Destroy(proj.gameObject);
                continue;
            }

            // ── Minions ────────────────────────────────────────────────────
            var minion = hit.GetComponentInParent<BalaoBossMinion>();
            if (minion != null)
            {
                minion.TakeDamage(auraDamageToMinions);
                ApplyKnockback(hit.attachedRigidbody, hit.transform.position);
                continue;
            }

            // ── Boss Cannon: não é afectado pela aura ─────────────────────
            if (hit.GetComponentInParent<BalaoBossCannon>() != null)
                continue;

            // ── Qualquer outro Rigidbody2D: só impulso ────────────────────
            if (hit.attachedRigidbody != null)
                ApplyKnockback(hit.attachedRigidbody, hit.transform.position);
        }
    }

    private void ApplyKnockback(Rigidbody2D rb, Vector3 hitPosition)
    {
        if (rb == null) return;
        Vector2 dir = ((Vector2)hitPosition - (Vector2)transform.position).normalized;
        if (dir.sqrMagnitude < 0.001f) dir = Vector2.right;
        rb.AddForce(dir * auraKnockbackForce, ForceMode2D.Impulse);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Visual — Fallback LineRenderer

    private GameObject SpawnAuraVisual()
    {
        // Prefab personalizado
        if (auraVisualPrefab != null)
        {
            var go = Instantiate(auraVisualPrefab, transform.position, Quaternion.identity);
            go.transform.SetParent(null); // Não filho do jogador — expande independentemente
            return go;
        }

        // Fallback: LineRenderer em anel
        if (!useFallbackVisual) return null;

        var fallbackGO = new GameObject("ParryAura_Visual");
        fallbackGO.transform.position = transform.position;

        var lr = fallbackGO.AddComponent<LineRenderer>();
        lr.loop = true;
        lr.positionCount = fallbackSegments + 1;
        lr.startWidth = fallbackLineWidth;
        lr.endWidth = fallbackLineWidth;
        lr.startColor = auraColorInner;
        lr.endColor = auraColorOuter;
        lr.useWorldSpace = true;
        lr.sortingOrder = 20;

        var mat = new Material(Shader.Find("Sprites/Default"));
        lr.material = mat;

        UpdateFallbackCircle(lr, 0f);
        return fallbackGO;
    }

    private void UpdateFallbackCircle(LineRenderer lr, float radius)
    {
        if (lr == null) return;

        // Interp de cor: innerColor → outerColor conforme o raio cresce
        float t = auraMaxRadius > 0f ? radius / auraMaxRadius : 1f;
        Color currentColor = Color.Lerp(auraColorInner, auraColorOuter, t);
        lr.startColor = currentColor;
        lr.endColor = new Color(currentColor.r, currentColor.g, currentColor.b, 0f);

        int count = lr.positionCount;
        for (int i = 0; i < count; i++)
        {
            float angle = (2f * Mathf.PI / (count - 1)) * i;
            float x = Mathf.Cos(angle) * radius + transform.position.x;
            float y = Mathf.Sin(angle) * radius + transform.position.y;
            lr.SetPosition(i, new Vector3(x, y, 0f));
        }
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Feedback — Freeze Frame e Flash

    private void DoFreezeFrame()
    {
        if (freezeFrameDuration <= 0f) return;
        if (freezeCoroutine != null) StopCoroutine(freezeCoroutine);
        freezeCoroutine = StartCoroutine(FreezeFrameCoroutine());
    }

    private IEnumerator FreezeFrameCoroutine()
    {
        float previous = Time.timeScale;
        Time.timeScale = Mathf.Clamp(freezeTimeScale, 0.001f, 1f);
        // Usamos unscaledTime para não ficar preso num timeScale baixo
        yield return new WaitForSecondsRealtime(freezeFrameDuration);
        // Só restaura se nenhum outro sistema (SlowMotion) o alterou entretanto
        if (Mathf.Approximately(Time.timeScale, freezeTimeScale))
            Time.timeScale = previous;
        freezeCoroutine = null;
    }

    private void DoSpriteFlash()
    {
        if (!flashSpriteOnParry) return;
        if (spriteRenderer == null) return;
        if (flashCoroutine != null) StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(FlashCoroutine());
    }

    private IEnumerator FlashCoroutine()
    {
        spriteRenderer.color = parryFlashColor;
        yield return new WaitForSecondsRealtime(parryFlashDuration);
        if (spriteRenderer != null)
            spriteRenderer.color = originalSpriteColor;
        flashCoroutine = null;
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Áudio

    private void PlayParrySound()
    {
        if (parryActivateClip == null) return;
        if (audioSource == null) return;
        if (parryVolume <= 0f) return;
        audioSource.PlayOneShot(parryActivateClip, parryVolume);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Gizmos

    private void OnDrawGizmosSelected()
    {
        // Janela de parry
        Gizmos.color = new Color(1f, 0.9f, 0.1f, 0.25f);
        Gizmos.DrawWireSphere(transform.position, parryWindow);

        // Raio máximo da aura
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.15f);
        Gizmos.DrawWireSphere(transform.position, auraMaxRadius);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════════
    #region Debug API

    /// <summary>Activa a aura manualmente (para testes no Inspector).</summary>
    public void Debug_TriggerAuraNow()
    {
        if (!Application.isPlaying) return;
        TriggerParryAura();
    }

    #endregion
}
