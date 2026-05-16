using System.Collections;
using UnityEngine;

/// <summary>
/// Projétil disparado pelo <see cref="BalaoCannon"/>.
/// Segue o jogador em linha reta quando fora do range;
/// roda gradualmente em direção ao jogador quando dentro do range.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class BalaoProjectile : MonoBehaviour
{
    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector
    [Header("Movimento")]
    [Tooltip("Velocidade de deslocamento da bala.")]
    [SerializeField] private float bulletSpeed = 8f;
    [Tooltip("Distância máxima à qual a bala persegue o jogador.")]
    [SerializeField] private float detectionRange = 10f;
    [Tooltip("Velocidade de rotação em direção ao jogador (graus/segundo).")]
    [SerializeField] private float rotationSpeed = 120f;

    [Header("Tempo de Vida")]
    [Tooltip("Segundos até a bala ser destruída automaticamente.")]
    [SerializeField] private float lifetime = 6f;
    [Tooltip("Se true, destrói a bala quando sai do ecrã da câmara.")]
    [SerializeField] private bool destroyOffscreen = true;
    [Tooltip("Margem extra além dos limites do ecrã (unidades de mundo).")]
    [SerializeField] private float offscreenMargin = 1f;

    [Header("Impacto")]
    [Tooltip("Tag do jogador para detetar colisão.")]
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Efeito de impacto opcional (partículas, etc.).")]
    [SerializeField] private GameObject impactEffect;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Privados
    private Rigidbody2D rb;
    private Transform playerTransform;
    private Vector2 travelDirection;
    private Camera mainCamera;
    private bool initialized;
    private bool repelled;

    private Collider2D[] cachedBulletColliders;
    #endregion

    /// <summary>
    /// True quando o projétil já foi repelido pelo jogador (parry/repel).
    /// </summary>
    public bool IsRepelled => repelled;

    // ──────────────────────────────────────────────────────────────────────────
    #region Inicialização
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        mainCamera = Camera.main;

        rb.gravityScale = 0f;

        cachedBulletColliders = GetComponentsInChildren<Collider2D>();
    }

    /// <summary>
    /// Chamado pelo canhão após instanciar o projétil.
    /// </summary>
    /// <param name="target">Transform do jogador (pode ser null).</param>
    /// <param name="initialDirection">Direção inicial normalizada.</param>
    public void Initialize(Transform target, Vector2 initialDirection, float speed = -1f)
    {
        playerTransform = target;
        travelDirection = initialDirection.normalized;
        initialized = true;

        if (speed > 0f)
            bulletSpeed = speed;

        // Alinhar rotação visual com a direção
        float angle = Mathf.Atan2(travelDirection.y, travelDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);

        // Aplica já a velocidade inicial
        rb.linearVelocity = travelDirection * bulletSpeed;

        Destroy(gameObject, lifetime);
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Lifecycle
    private void FixedUpdate()
    {
        if (!initialized) return;

        UpdateDirection();
        MoveProjectile();

        if (destroyOffscreen && IsOffscreen())
            Destroy(gameObject);
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Lógica de Movimento
    private void UpdateDirection()
    {
        if (repelled) return;
        if (playerTransform == null) return;

        float distance = Vector2.Distance(transform.position, playerTransform.position);

        if (distance <= detectionRange)
        {
            // Homing: rodar gradualmente em direção ao jogador
            Vector2 toPlayer = ((Vector2)playerTransform.position - (Vector2)transform.position).normalized;
            float maxDelta = rotationSpeed * Time.fixedDeltaTime;

            travelDirection = Vector2.MoveTowards(
                travelDirection,
                toPlayer,
                maxDelta * Time.fixedDeltaTime
            ).normalized;

            // Versão alternativa mais suave usando RotateTowards por ângulo:
            // float targetAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
            // float currentAngle = Mathf.Atan2(travelDirection.y, travelDirection.x) * Mathf.Rad2Deg;
            // float newAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, rotationSpeed * Time.fixedDeltaTime);
            // travelDirection = new Vector2(Mathf.Cos(newAngle * Mathf.Deg2Rad), Mathf.Sin(newAngle * Mathf.Deg2Rad));
        }

        // Atualizar rotação visual
        float angle = Mathf.Atan2(travelDirection.y, travelDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
    }

    private void MoveProjectile()
    {
        rb.linearVelocity = travelDirection * bulletSpeed;
    }

    /// <summary>
    /// Repele o projétil, fazendo-o voltar na direção oposta mantendo a mesma velocidade.
    /// Ao ser repelido, o projétil deixa de fazer homing ao jogador.
    /// </summary>
    public void Repel(Transform repellerRoot = null)
    {
        if (!initialized || rb == null) return;
        if (repelled) return;

        Vector2 currentVel = rb.linearVelocity;
        float speed = currentVel.magnitude;
        if (speed <= 0.001f) speed = bulletSpeed;

        // Inverte a direção atual (volta por onde veio)
        Vector2 dir = currentVel.sqrMagnitude > 0.0001f
            ? -currentVel.normalized
            : -travelDirection.normalized;

        travelDirection = dir;
        bulletSpeed = speed;

        // Desliga homing e aplica já a velocidade
        repelled = true;
        playerTransform = null;
        rb.linearVelocity = travelDirection * bulletSpeed;

        // Depois de repelida, a bala não deve voltar a magoar o jogador.
        // Ignora colisões (inclui triggers) com todos os colliders do repeller.
        if (repellerRoot != null && cachedBulletColliders != null && cachedBulletColliders.Length > 0)
        {
            var repellerColliders = repellerRoot.GetComponentsInChildren<Collider2D>();
            if (repellerColliders != null && repellerColliders.Length > 0)
            {
                foreach (var bulletCol in cachedBulletColliders)
                {
                    if (bulletCol == null) continue;
                    foreach (var repellerCol in repellerColliders)
                    {
                        if (repellerCol == null) continue;
                        Physics2D.IgnoreCollision(bulletCol, repellerCol, true);
                    }
                }
            }
        }

        // Atualizar rotação visual
        float angle = Mathf.Atan2(travelDirection.y, travelDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
    }

    private bool IsOffscreen()
    {
        if (mainCamera == null) return false;

        Vector3 vp = mainCamera.WorldToViewportPoint(transform.position);
        float m = offscreenMargin / 10f; // escala aproximada
        return vp.x < -m || vp.x > 1f + m || vp.y < -m || vp.y > 1f + m;
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Colisões
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null) return;

        // Spread shots podem nascer próximos e colidir entre si.
        // Nunca destruir a bala por trigger com outra bala/projétil.
        if (other.CompareTag("Bullet"))
            return;

        var otherProjectile = other.GetComponentInParent<BalaoProjectile>();
        if (otherProjectile != null && otherProjectile != this)
            return;

        // Turrets: só destroem se a bala já tiver sido repelida.
        // Se não foi repelida, ignora para evitar a bala colidir com a própria turret ao nascer.
        var cannon = other.GetComponentInParent<BalaoCannon>();
        if (cannon != null)
        {
            if (repelled)
            {
                SpawnImpactEffect();
                cannon.Die();
                Destroy(gameObject);
            }
            return;
        }

        // Boss cannon: enquanto não foi repelida, ignora (evita auto-colisão ao nascer).
        // Quando repelida, deixa passar para o boss processar o hit.
        var bossCannon = other.GetComponentInParent<BalaoBossCannon>();
        if (bossCannon != null && !repelled)
            return;

        // Se bater em qualquer collider do jogador (inclui shield visual), aplica dano
        var player = other.GetComponentInParent<BalaoGamePlayer>();
        if (player != null && player.gameObject.CompareTag(playerTag))
        {
            if (repelled) return;

            var inventory = player.GetComponent<BalaoInventory>();
            if (inventory != null && !inventory.IsDamageCollider(other))
                return;

            player.TryTakeDamage();

            SpawnImpactEffect();
            Destroy(gameObject);
            return;
        }

        if (!other.isTrigger && !other.CompareTag("Bullet"))
        {
            SpawnImpactEffect();
            Destroy(gameObject);
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.collider == null) return;

        // Nunca destruir por colisão com outra bala/projétil (evita sumir no spread).
        if (collision.collider.CompareTag("Bullet"))
            return;

        var otherProjectile = collision.collider.GetComponentInParent<BalaoProjectile>();
        if (otherProjectile != null && otherProjectile != this)
            return;

        // Turrets: só destroem se a bala já tiver sido repelida.
        var cannon = collision.collider.GetComponentInParent<BalaoCannon>();
        if (cannon != null)
        {
            if (repelled)
            {
                SpawnImpactEffect();
                cannon.Die();
                Destroy(gameObject);
            }
            return;
        }

        // Boss cannon: enquanto não foi repelida, ignora (evita auto-colisão ao nascer).
        var bossCannon = collision.collider.GetComponentInParent<BalaoBossCannon>();
        if (bossCannon != null && !repelled)
            return;

        // Se bater em qualquer collider do jogador (inclui shield visual), aplica dano
        var player = collision.collider.GetComponentInParent<BalaoGamePlayer>();
        if (player != null && player.gameObject.CompareTag(playerTag))
        {
            if (repelled) return;

            var inventory = player.GetComponent<BalaoInventory>();
            if (inventory != null && !inventory.IsDamageCollider(collision.collider))
                return;
            player.TryTakeDamage();
        }

        SpawnImpactEffect();
        Destroy(gameObject);
    }

    private void SpawnImpactEffect()
    {
        if (impactEffect != null)
            Instantiate(impactEffect, transform.position, Quaternion.identity);
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Gizmos
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
    #endregion
}