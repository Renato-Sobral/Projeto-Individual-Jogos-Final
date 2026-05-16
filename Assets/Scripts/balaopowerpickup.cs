using System.Collections;
using UnityEngine;

/// <summary>
/// Coloca este script num prefab de pickup.
/// Quando o balão colide, adiciona o power ao inventário.
/// </summary>
public class BalaoPowerPickup : MonoBehaviour
{
    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector
    [Header("Power")]
    [SerializeField] private PowerType powerType = PowerType.Shield;

    [Tooltip("Se true, ativa o power imediatamente ao apanhar (em vez de só ir para o inventário).")]
    [SerializeField] private bool autoActivateOnPickup = false;

    [Header("Pickup")]
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Som ao ser apanhado.")]
    [SerializeField] private AudioClip pickupClip;
    [Tooltip("Efeito visual ao ser apanhado (instanciado na posição e destruído).")]
    [SerializeField] private GameObject pickupEffect;
    [Tooltip("Se true, o pickup desaparece ao ser apanhado. False = infinito.")]
    [SerializeField] private bool destroyOnPickup = true;

    [Header("Animação Idle")]
    [Tooltip("Bob vertical do pickup (amplitude em unidades de mundo).")]
    [SerializeField] private float bobAmplitude = 0.15f;
    [SerializeField] private float bobSpeed = 2f;
    [Tooltip("Rotação contínua em graus/segundo (0 = sem rotação).")]
    [SerializeField] private float spinSpeed = 45f;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Privados
    private Vector3 startPosition;
    private bool collected;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Lifecycle
    private void Start()
    {
        startPosition = transform.position;
    }

    private void Update()
    {
        if (collected) return;

        // Bob
        float yOffset = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        transform.position = startPosition + Vector3.up * yOffset;

        // Spin
        if (spinSpeed != 0f)
            transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Colisão
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected) return;

        var inventory = other.GetComponentInParent<BalaoInventory>();
        if (inventory == null) return;

        if (!inventory.gameObject.CompareTag(playerTag)) return;

        bool added = inventory.TryAddPower(powerType);
        if (!added && !autoActivateOnPickup) return; // sem espaço/duplicado e não é para ativar já

        if (autoActivateOnPickup)
            inventory.ActivatePowerDirect(powerType);

        collected = true;

        if (pickupClip != null)
            AudioSource.PlayClipAtPoint(pickupClip, transform.position);

        if (pickupEffect != null)
        {
            var fx = Instantiate(pickupEffect, transform.position, Quaternion.identity);
            Destroy(fx, 3f);
        }

        if (destroyOnPickup)
            Destroy(gameObject);
        else
        {
            // Reaparece após um tempo (opcional — coloca o tempo que quiseres)
            StartCoroutine(Respawn(10f));
        }
    }

    private IEnumerator Respawn(float delay)
    {
        GetComponent<SpriteRenderer>().enabled = false;
        GetComponent<Collider2D>().enabled = false;

        yield return new WaitForSeconds(delay);

        collected = false;
        GetComponent<SpriteRenderer>().enabled = true;
        GetComponent<Collider2D>().enabled = true;
    }
    #endregion
}