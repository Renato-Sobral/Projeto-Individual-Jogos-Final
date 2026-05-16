using System.Collections;
using UnityEngine;

/// <summary>
/// Minion do boss (fase 2+): persegue o jogador e dá dano por contacto.
/// Só leva dano por balas repelidas (parry) por defeito.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class BalaoBossMinion : MonoBehaviour
{
    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Alvo
    [Header("Alvo")]
    [SerializeField] private string playerTag = "Player";

    [Tooltip("Se true, o minion não persegue enquanto o jogador estiver invisível.")]
    [SerializeField] private bool respectInvisibility = true;

    [Tooltip("Range dentro do qual o minion começa a perseguir o jogador.")]
    [SerializeField] private float detectionRange = 10f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Movimento
    [Header("Movimento")]
    [SerializeField] private float maxSpeed = 3.5f;
    [SerializeField] private float acceleration = 10f;
    [SerializeField] private float stopDistanceToPlayer = 1f;

    [Tooltip("(Opcional) Se tiver owner, o minion tenta voltar ao owner quando não está a perseguir.")]
    [SerializeField] private float returnToOwnerDistance = 6f;
    [SerializeField] private float stopDistanceToOwner = 1.1f;

    [Header("Movimento — Visual")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private bool flipSpriteByVelocityX = true;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Vida
    [Header("Vida")]
    [SerializeField, Min(1)] private int maxHealth = 1;
    [SerializeField, Min(0f)] private float hitImmunityTime = 0.05f;
    [SerializeField] private Color hitFlashColor = Color.white;
    [SerializeField, Min(0f)] private float hitFlashDuration = 0.06f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Dano no Jogador
    [Header("Dano no Jogador")]
    [SerializeField] private bool dealContactDamage = true;
    [SerializeField, Min(0f)] private float contactDamageCooldown = 1.2f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Projéteis
    [Header("Interação com Projéteis")]
    [Tooltip("Se true, só leva dano quando um BalaoProjectile estiver repelido.")]
    [SerializeField] private bool onlyTakeDamageFromRepelledBullets = true;
    [SerializeField, Min(1)] private int damagePerRepelledBullet = 2;
    [SerializeField] private bool destroyProjectileOnHit = false;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector — Morte
    [Header("Morte")]
    [SerializeField] private bool destroyOnDeath = true;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Privados
    private Rigidbody2D rb;
    private Transform playerTransform;
    private Transform ownerTransform;

    private int currentHealth;
    private bool isDead;

    private float lastHitTime = -999f;
    private float lastContactDamageTime = -999f;

    private bool hasOriginalColor;
    private Color originalColor;
    private Coroutine flashCoroutine;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region API
    /// <summary>
    /// (Opcional) Chamado pelo boss logo após instanciar para passar referências.
    /// </summary>
    public void Initialize(Transform owner, Transform player)
    {
        ownerTransform = owner;
        if (player != null) playerTransform = player;
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Lifecycle
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        currentHealth = Mathf.Max(1, maxHealth);

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
            hasOriginalColor = true;
        }
    }

    private void Start()
    {
        if (playerTransform == null)
        {
            var playerObj = GameObject.FindGameObjectWithTag(playerTag);
            if (playerObj != null) playerTransform = playerObj.transform;
        }
    }

    private void FixedUpdate()
    {
        if (isDead) return;

        Transform target = ChooseTarget();
        if (target == null)
        {
            DampVelocity();
            return;
        }

        float stopDistance = target == playerTransform
            ? Mathf.Max(0.01f, stopDistanceToPlayer)
            : Mathf.Max(0.01f, stopDistanceToOwner);

        Vector2 toTarget = (Vector2)target.position - rb.position;
        float distance = toTarget.magnitude;

        if (distance <= stopDistance)
        {
            DampVelocity();
            return;
        }

        Vector2 dir = distance > 0.0001f ? (toTarget / distance) : Vector2.zero;
        Vector2 desiredVel = dir * maxSpeed;

        rb.linearVelocity = Vector2.MoveTowards(
            rb.linearVelocity,
            desiredVel,
            acceleration * Time.fixedDeltaTime
        );

        UpdateVisualFlip();
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Targeting / Movimento
    private Transform ChooseTarget()
    {
        if (playerTransform != null)
        {
            if (!respectInvisibility || !PlayerIsInvisible())
            {
                float distToPlayer = Vector2.Distance(transform.position, playerTransform.position);
                if (distToPlayer <= detectionRange)
                    return playerTransform;
            }
        }

        if (ownerTransform != null)
        {
            float distToOwner = Vector2.Distance(transform.position, ownerTransform.position);
            if (distToOwner >= returnToOwnerDistance)
                return ownerTransform;
        }

        return null;
    }

    private void DampVelocity()
    {
        rb.linearVelocity = Vector2.MoveTowards(
            rb.linearVelocity,
            Vector2.zero,
            acceleration * Time.fixedDeltaTime
        );

        UpdateVisualFlip();
    }

    private bool PlayerIsInvisible()
    {
        if (playerTransform == null) return false;
        var inv = playerTransform.GetComponent<BalaoInventory>();
        return inv != null && inv.IsInvisible;
    }

    private void UpdateVisualFlip()
    {
        if (!flipSpriteByVelocityX) return;
        if (spriteRenderer == null) return;

        float vx = rb.linearVelocity.x;
        if (vx > 0.05f) spriteRenderer.flipX = false;
        else if (vx < -0.05f) spriteRenderer.flipX = true;
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Dano / Vida
    public void TakeDamage(int amount)
    {
        if (isDead) return;
        if (amount <= 0) return;

        if (hitImmunityTime > 0f && Time.time - lastHitTime < hitImmunityTime)
            return;

        lastHitTime = Time.time;
        currentHealth = Mathf.Max(0, currentHealth - amount);

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        FlashHit();
    }

    private void FlashHit()
    {
        if (!hasOriginalColor) return;
        if (spriteRenderer == null) return;

        if (flashCoroutine != null) StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(FlashCoroutine());
    }

    private IEnumerator FlashCoroutine()
    {
        spriteRenderer.color = hitFlashColor;
        yield return new WaitForSeconds(Mathf.Max(0.01f, hitFlashDuration));
        if (spriteRenderer != null)
            spriteRenderer.color = originalColor;
        flashCoroutine = null;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        rb.linearVelocity = Vector2.zero;

        var cols = GetComponentsInChildren<Collider2D>();
        if (cols != null)
        {
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null) cols[i].enabled = false;
        }

        if (destroyOnDeath)
            Destroy(gameObject);
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Colisões
    private void OnTriggerEnter2D(Collider2D other) => HandleCollider(other);

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision == null) return;
        HandleCollider(collision.collider);
    }

    private void HandleCollider(Collider2D other)
    {
        if (isDead) return;
        if (other == null) return;

        // Jogador: dano por contacto
        var player = other.GetComponentInParent<BalaoGamePlayer>();
        if (dealContactDamage && player != null && player.gameObject.CompareTag(playerTag))
        {
            var inventory = player.GetComponent<BalaoInventory>();
            if (inventory != null && inventory.IsRepelling && inventory.IsDamageCollider(other))
            {
                Die();
                return;
            }

            if (contactDamageCooldown > 0f && Time.time - lastContactDamageTime < contactDamageCooldown)
                return;

            if (inventory != null && !inventory.IsDamageCollider(other))
                return;

            lastContactDamageTime = Time.time;
            player.TryTakeDamage();
            return;
        }

        // Projétil: só conta se repelido (por defeito)
        var projectile = other.GetComponentInParent<BalaoProjectile>();
        if (projectile != null)
        {
            if (onlyTakeDamageFromRepelledBullets && !projectile.IsRepelled)
                return;

            if (projectile.IsRepelled)
            {
                TakeDamage(damagePerRepelledBullet);
            }
        }
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Gizmos
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.9f, 0.2f, 0.9f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
    #endregion
}
