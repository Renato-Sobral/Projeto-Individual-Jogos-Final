using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// HUD de powers — mostra até 3 slots com ícones e overlay de cooldown.
/// Lê os powers a partir do <see cref="BalaoInventory"/> no jogador.
/// </summary>
public class BalaoPowersHUD : MonoBehaviour
{
    // ──────────────────────────────────────────────────────────────────────────
    #region Inspector
    [Header("Referências")]
    [Tooltip("Inventário do jogador. Se vazio, tenta encontrar automaticamente na cena.")]
    [SerializeField] private BalaoInventory inventory;

    [Header("Slots (até 4)")]
    [Tooltip("Imagens de ícone de cada slot. Tamanho recomendado: 4.")]
    [SerializeField] private Image[] slotIcons;

    [Header("Opacidade")]
    [Tooltip("Opacidade do ícone quando o power está em cooldown (0.5 = 50%).")]
    [SerializeField, Range(0f, 1f)] private float cooldownIconOpacity = 0.5f;

    [Tooltip("Opcional: Slider (0..1) para ajustar a opacidade do ícone durante cooldown em runtime.")]
    [SerializeField] private Slider cooldownOpacitySlider;

    [Tooltip("Opcional: imagens de cooldown (Image Type = Filled). Tamanho recomendado: 4.")]
    [SerializeField] private Image[] slotCooldownFills;

    [Tooltip("Opcional: textos de cooldown (ex: 5→4→3→2→1). Tamanho recomendado: 4.")]
    [SerializeField] private TMP_Text[] slotCooldownLabels;

    [Header("Ícones")]
    [SerializeField] private Sprite invisibleIcon;
    [SerializeField] private Sprite repelIcon;
    [SerializeField] private Sprite shieldIcon;
    [SerializeField] private Sprite slowMotionIcon;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Privados
    private Color[] originalIconColors;
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region Lifecycle
    private void Awake()
    {
        ResolveInventory();
        CacheOriginalIconColors();
        SetupOpacitySlider();
        RefreshSlots();
    }

    private void OnEnable()
    {
        ResolveInventory();
        if (inventory != null)
            inventory.onInventoryChanged.AddListener(RefreshSlots);

        if (cooldownOpacitySlider != null)
            cooldownOpacitySlider.onValueChanged.AddListener(SetCooldownIconOpacity);
    }

    private void OnDisable()
    {
        if (inventory != null)
            inventory.onInventoryChanged.RemoveListener(RefreshSlots);

        if (cooldownOpacitySlider != null)
            cooldownOpacitySlider.onValueChanged.RemoveListener(SetCooldownIconOpacity);
    }

    private void Update()
    {
        UpdateCooldowns();
    }
    #endregion

    // ──────────────────────────────────────────────────────────────────────────
    #region UI
    private void ResolveInventory()
    {
        if (inventory != null) return;

        var player = FindFirstObjectByType<BalaoGamePlayer>();
        if (player == null) return;

        inventory = player.GetComponent<BalaoInventory>();
    }

    private void RefreshSlots()
    {
        if (slotIcons == null || slotIcons.Length == 0) return;

        var list = inventory != null ? inventory.Inventory : null;

        for (int i = 0; i < slotIcons.Length; i++)
        {
            var img = slotIcons[i];
            if (img == null) continue;

            if (list != null && i < list.Count)
            {
                var type = list[i];
                img.enabled = true;
                img.sprite = GetIcon(type);
                RestoreIconOpacity(i);
            }
            else
            {
                img.enabled = false;
                img.sprite = null;
                RestoreIconOpacity(i);
            }
        }

        // Também limpa cooldowns quando não há item
        if (slotCooldownFills != null && slotCooldownFills.Length > 0)
        {
            for (int i = 0; i < slotCooldownFills.Length; i++)
            {
                var fill = slotCooldownFills[i];
                if (fill == null) continue;
                if (list == null || i >= list.Count)
                {
                    fill.enabled = false;
                    fill.fillAmount = 0f;
                }
            }
        }

        if (slotCooldownLabels != null && slotCooldownLabels.Length > 0)
        {
            for (int i = 0; i < slotCooldownLabels.Length; i++)
            {
                var label = slotCooldownLabels[i];
                if (label == null) continue;

                if (list == null || i >= list.Count)
                {
                    label.enabled = false;
                    label.text = string.Empty;
                }
            }
        }
    }

    private void SetupOpacitySlider()
    {
        if (cooldownOpacitySlider == null) return;

        cooldownOpacitySlider.minValue = 0f;
        cooldownOpacitySlider.maxValue = 1f;
        cooldownOpacitySlider.wholeNumbers = false;
        cooldownOpacitySlider.value = cooldownIconOpacity;
    }

    /// <summary>
    /// Pode ser ligado diretamente no OnValueChanged do Slider.
    /// </summary>
    public void SetCooldownIconOpacity(float value)
    {
        cooldownIconOpacity = Mathf.Clamp01(value);

        if (inventory != null)
            UpdateIconOpacity(inventory.Inventory);
        else
            UpdateIconOpacity(null);
    }

    private void UpdateCooldowns()
    {
        if (inventory == null) return;
        var list = inventory.Inventory;

        UpdateIconOpacity(list);

        // Fills (opcional)
        if (slotCooldownFills != null && slotCooldownFills.Length > 0)
        {
            for (int i = 0; i < slotCooldownFills.Length; i++)
            {
                var fill = slotCooldownFills[i];
                if (fill == null) continue;

                if (i >= list.Count)
                {
                    fill.enabled = false;
                    fill.fillAmount = 0f;
                    continue;
                }

                var type = list[i];
                float duration = inventory.GetCooldownDuration(type);
                float remaining = inventory.GetCooldownRemaining(type);

                if (duration > 0f && remaining > 0.001f)
                {
                    fill.enabled = true;
                    fill.fillAmount = Mathf.Clamp01(remaining / duration);
                }
                else
                {
                    fill.enabled = false;
                    fill.fillAmount = 0f;
                }
            }
        }

        // Labels (opcional) — 5→4→3→2→1
        if (slotCooldownLabels != null && slotCooldownLabels.Length > 0)
        {
            for (int i = 0; i < slotCooldownLabels.Length; i++)
            {
                var label = slotCooldownLabels[i];
                if (label == null) continue;

                if (i >= list.Count)
                {
                    label.enabled = false;
                    label.text = string.Empty;
                    continue;
                }

                var type = list[i];
                float remaining = inventory.GetCooldownRemaining(type);

                if (remaining > 0.001f)
                {
                    int seconds = Mathf.CeilToInt(remaining);
                    label.enabled = true;
                    label.text = seconds.ToString();
                }
                else
                {
                    label.enabled = false;
                    label.text = string.Empty;
                }
            }
        }
    }

    private void CacheOriginalIconColors()
    {
        if (slotIcons == null) return;
        originalIconColors = new Color[slotIcons.Length];

        for (int i = 0; i < slotIcons.Length; i++)
        {
            var img = slotIcons[i];
            originalIconColors[i] = img != null ? img.color : Color.white;
        }
    }

    private void RestoreIconOpacity(int index)
    {
        if (slotIcons == null || index < 0 || index >= slotIcons.Length) return;
        var img = slotIcons[index];
        if (img == null) return;

        if (originalIconColors == null || index >= originalIconColors.Length)
            CacheOriginalIconColors();

        img.color = originalIconColors != null && index < originalIconColors.Length
            ? originalIconColors[index]
            : Color.white;
    }

    private void UpdateIconOpacity(System.Collections.Generic.IReadOnlyList<PowerType> list)
    {
        if (slotIcons == null || slotIcons.Length == 0) return;
        if (originalIconColors == null || originalIconColors.Length != slotIcons.Length)
            CacheOriginalIconColors();

        for (int i = 0; i < slotIcons.Length; i++)
        {
            var img = slotIcons[i];
            if (img == null) continue;

            if (list == null || i >= list.Count)
            {
                RestoreIconOpacity(i);
                continue;
            }

            var type = list[i];
            float remaining = inventory.GetCooldownRemaining(type);

            Color baseColor = originalIconColors != null && i < originalIconColors.Length
                ? originalIconColors[i]
                : img.color;

            float targetAlpha = remaining > 0.001f ? cooldownIconOpacity : baseColor.a;
            baseColor.a = targetAlpha;
            img.color = baseColor;
        }
    }

    private Sprite GetIcon(PowerType type)
    {
        return type switch
        {
            PowerType.Invisible => invisibleIcon,
            PowerType.BulletRepel => repelIcon,
            PowerType.Shield => shieldIcon,
            PowerType.SlowMotion => slowMotionIcon,
            _ => null
        };
    }
    #endregion
}
