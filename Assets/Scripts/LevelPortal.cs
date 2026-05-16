using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Portal de fim de nível: ao jogador (BalaoGamePlayer) entrar num Trigger 2D,
/// carrega outra cena.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider2D))]
public class LevelPortal : MonoBehaviour
{
    [Header("Deteção do Jogador")]
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Se true, só ativa se o objeto do jogador tiver a tag configurada.")]
    [SerializeField] private bool requirePlayerTag = true;

    [Header("Destino")]
    [Tooltip("Se true, carrega a próxima cena no Build Settings (buildIndex + 1).")]
    [SerializeField] private bool loadNextSceneInBuild = true;

    [Tooltip("Nome da cena a carregar (alternativa a 'próxima cena').")]
    [SerializeField] private string sceneName;

    [Tooltip("Build Index da cena a carregar (alternativa a 'próxima cena' / nome). -1 = ignorar.")]
    [SerializeField] private int sceneBuildIndex = -1;

    [Header("Comportamento")]
    [SerializeField] private bool disableAfterUse = true;

    [Header("Visual — Rotação")]
    [Tooltip("Se definido, só este transform roda (útil se o collider não deve rodar). Se vazio, roda o próprio GameObject.")]
    [SerializeField] private Transform visualToRotate;

    [Tooltip("Velocidade de rotação em graus/segundo.")]
    [SerializeField] private float rotationSpeed = 90f;

    [Header("Eventos")]
    public UnityEvent onEnterPortal;

    private bool used;
    private Collider2D cachedCollider;

    private void Awake()
    {
        cachedCollider = GetComponent<Collider2D>();

        if (cachedCollider != null && !cachedCollider.isTrigger)
            cachedCollider.isTrigger = true;
    }

    private void Update()
    {
        if (rotationSpeed == 0f) return;
        if (used && disableAfterUse) return;

        Transform t = visualToRotate != null ? visualToRotate : transform;
        t.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // Ajuda a evitar setup incorreto no editor.
        var col = GetComponent<Collider2D>();
        if (col != null && !col.isTrigger)
            col.isTrigger = true;
    }
#endif

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (used) return;
        if (other == null) return;

        var player = other.GetComponentInParent<BalaoGamePlayer>();
        if (player == null) return;

        if (requirePlayerTag && !player.gameObject.CompareTag(playerTag))
            return;

        used = true;

        if (disableAfterUse && cachedCollider != null)
            cachedCollider.enabled = false;

        onEnterPortal?.Invoke();

        LoadDestinationScene();
    }

    private void LoadDestinationScene()
    {
        if (loadNextSceneInBuild)
        {
            int next = SceneManager.GetActiveScene().buildIndex + 1;
            if (next >= 0 && next < SceneManager.sceneCountInBuildSettings)
            {
                SceneManager.LoadScene(next);
            }
            else
            {
                Debug.LogWarning($"[{nameof(LevelPortal)}] Próxima cena (index {next}) não existe no Build Settings.", this);
            }
            return;
        }

        if (!string.IsNullOrWhiteSpace(sceneName))
        {
            SceneManager.LoadScene(sceneName);
            return;
        }

        if (sceneBuildIndex >= 0)
        {
            if (sceneBuildIndex < SceneManager.sceneCountInBuildSettings)
                SceneManager.LoadScene(sceneBuildIndex);
            else
                Debug.LogWarning($"[{nameof(LevelPortal)}] Cena buildIndex {sceneBuildIndex} não existe no Build Settings.", this);

            return;
        }

        // Fallback: tenta próxima cena.
        int fallbackNext = SceneManager.GetActiveScene().buildIndex + 1;
        if (fallbackNext >= 0 && fallbackNext < SceneManager.sceneCountInBuildSettings)
            SceneManager.LoadScene(fallbackNext);
        else
            Debug.LogWarning($"[{nameof(LevelPortal)}] Nenhum destino configurado e a próxima cena não existe.", this);
    }
}
