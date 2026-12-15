using UnityEngine;

/// <summary>
/// 点击开关的匀速自转，用于唱片机转盘。
/// </summary>
public class SpinToggle : MonoBehaviour
{
    [SerializeField] private Vector3 degreesPerSecond = new Vector3(0f, 180f, 0f);
    [SerializeField] private bool startSpinning = false;

    private bool spinning;

    public bool IsSpinning => spinning;

    public void Setup(Vector3 speed, bool initiallySpinning = false)
    {
        degreesPerSecond = speed;
        startSpinning = initiallySpinning;
        spinning = initiallySpinning;
    }

    private void Start()
    {
        spinning = startSpinning;
    }

    private void Update()
    {
        if (spinning)
        {
            transform.Rotate(degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }

    public void Toggle()
    {
        spinning = !spinning;
    }

    public void SetSpinning(bool value)
    {
        spinning = value;
    }
}
