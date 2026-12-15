using UnityEngine;

/// <summary>角色待机时的轻微上下浮动，让站桩不那么僵。</summary>
public class IdleBobbing : MonoBehaviour
{
    [Header("浮动")]
    [Tooltip("上下浮动幅度（米）。")]
    [SerializeField] private float amplitude = 0.018f;

    [Tooltip("浮动频率。")]
    [SerializeField] private float speed = 1.7f;

    private Vector3 basePosition;
    private float phase;

    private void Awake()
    {
        basePosition = transform.localPosition;
        phase = Random.value * Mathf.PI * 2f;
    }

    private void Update()
    {
        float offset = Mathf.Sin(Time.time * speed + phase) * amplitude;
        transform.localPosition = basePosition + Vector3.up * offset;
    }
}
