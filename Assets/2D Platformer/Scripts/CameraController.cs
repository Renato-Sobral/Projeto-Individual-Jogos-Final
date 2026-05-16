using UnityEngine;
using UnityEngine.Serialization;

namespace Platformer
{
    public class CameraController : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("Alvo que a câmara deve seguir (ex: Player). Se estiver vazio e 'Find Target On Start' estiver ativo, procura pelo Tag.")]
        [SerializeField] private Transform target;
        [Tooltip("Se verdadeiro, tenta encontrar o alvo no Start usando 'Target Tag'.")]
        [SerializeField] private bool findTargetOnStart = true;
        [SerializeField] private string targetTag = "Player";

        [Header("Follow")]
        [Tooltip("Quanto maior, mais rápido a câmara segue o alvo. (Antigo: damping)")]
        [FormerlySerializedAs("damping")]
        [SerializeField, Min(0f)] private float followSpeed = 1.5f;

        [Tooltip("Offset do alvo no ecrã. X é invertido automaticamente quando o alvo muda direção se 'Flip Offset By Movement X' estiver ativo.")]
        [SerializeField] private Vector2 offset = Vector2.zero;
        [Tooltip("Se verdadeiro, força offset.x a ser positivo (mantém o comportamento antigo do script).")]
        [SerializeField] private bool forcePositiveOffsetX = true;

        [Tooltip("Inverte o offset no eixo X com base no movimento do alvo.")]
        [SerializeField] private bool flipOffsetByMovementX = true;
        [Tooltip("Se verdadeiro, a câmara aplica o offset para a esquerda. Se 'Flip Offset By Movement X' estiver ativo, isto é atualizado automaticamente.")]
        [SerializeField] private bool faceLeft;
        [Tooltip("Deadzone em X para decidir se virou (evita tremores quando o alvo está quase parado).")]
        [SerializeField, Min(0f)] private float facingFlipDeadzone = 0.01f;

        private float lastTargetX;

        [Header("Zoom (Boss)")]
        [Tooltip("Ativa zoom dinâmico durante luta contra boss (baseado na distância Player<->Boss).")]
        [SerializeField] private bool enableBossZoom = true;
        [Tooltip("Multiplicador aplicado à distância para aumentar o zoom quando afastado.")]
        [SerializeField] private float zoomOutMultiplier = 0.5f;
        [SerializeField] private float minOrthographicSize = 3f;
        [SerializeField] private float maxOrthographicSize = 10f;
        [SerializeField, Min(0f)] private float zoomSmooth = 4f;

        private Camera cam;
        private float baseOrthographicSize = 5f;
        private float targetOrthoSize;

        private void Start()
        {
            if (forcePositiveOffsetX)
                offset = new Vector2(Mathf.Abs(offset.x), offset.y);

            if (target == null && findTargetOnStart)
                TryFindTargetByTag();

            if (target != null)
                SnapToTarget();

            cam = GetComponent<Camera>();
            if (cam == null)
                cam = Camera.main;

            if (cam != null)
            {
                baseOrthographicSize = cam.orthographicSize;
                targetOrthoSize = baseOrthographicSize;
            }
        }

        public void FindPlayer(bool playerFaceLeft)
        {
            faceLeft = playerFaceLeft;
            if (target == null)
                TryFindTargetByTag();

            if (target != null)
                SnapToTarget();
        }

        private void Update()
        {
            if (target)
            {
                if (flipOffsetByMovementX)
                {
                    float dx = target.position.x - lastTargetX;
                    if (dx > facingFlipDeadzone) faceLeft = false;
                    else if (dx < -facingFlipDeadzone) faceLeft = true;
                }
                lastTargetX = target.position.x;
                float signedOffsetX = faceLeft ? -offset.x : offset.x;
                Vector3 desiredPosition = new Vector3(target.position.x + signedOffsetX, target.position.y + offset.y, transform.position.z);
                transform.position = Vector3.Lerp(transform.position, desiredPosition, followSpeed * Time.deltaTime);

                if (enableBossZoom && cam != null && cam.orthographic)
                {
                    // Procura pelo boss usando FindObjectOfType
                    var bossScript = FindObjectOfType<BalaoBossCannon>();
                    if (bossScript != null)
                    {
                        float distance = Vector2.Distance(target.position, bossScript.transform.position);
                        float desired = baseOrthographicSize + distance * zoomOutMultiplier;
                        desired = Mathf.Clamp(desired, minOrthographicSize, maxOrthographicSize);
                        targetOrthoSize = Mathf.Lerp(targetOrthoSize, desired, zoomSmooth * Time.deltaTime);
                    }
                    else
                    {
                        targetOrthoSize = Mathf.Lerp(targetOrthoSize, baseOrthographicSize, zoomSmooth * Time.deltaTime);
                    }

                    cam.orthographicSize = targetOrthoSize;
                }
            }
        }

        private void TryFindTargetByTag()
        {
            if (string.IsNullOrWhiteSpace(targetTag)) return;

            var found = GameObject.FindGameObjectWithTag(targetTag);
            if (found == null) return;

            target = found.transform;
        }

        private void SnapToTarget()
        {
            lastTargetX = target.position.x;

            float signedOffsetX = faceLeft ? -offset.x : offset.x;
            transform.position = new Vector3(target.position.x + signedOffsetX, target.position.y + offset.y, transform.position.z);
        }
    }
}

