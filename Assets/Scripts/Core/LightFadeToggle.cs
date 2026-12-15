using System.Collections;
using UnityEngine;

/// <summary>
/// 点击开关的灯光渐变，用于落地灯和电视背光。
/// </summary>
public class LightFadeToggle : MonoBehaviour
{
    [SerializeField] private Light target;
    [SerializeField] private float onIntensity = 0.55f;
    [SerializeField] private float offIntensity = 0f;
    [SerializeField] private float duration = 0.3f;
    [SerializeField] private bool startOn = true;

    private bool on;
    private Coroutine routine;

    public void Setup(Light newTarget, float newOnIntensity, float newOffIntensity,
                      float newDuration, bool initiallyOn)
    {
        target = newTarget;
        onIntensity = newOnIntensity;
        offIntensity = newOffIntensity;
        duration = newDuration;
        startOn = initiallyOn;
    }

    private void Awake()
    {
        if (target == null)
        {
            target = GetComponent<Light>();
        }

        on = startOn;
        if (target != null)
        {
            target.intensity = on ? onIntensity : offIntensity;
        }
    }

    public void Toggle()
    {
        on = !on;
        if (routine != null)
        {
            StopCoroutine(routine);
        }

        routine = StartCoroutine(FadeTo(on ? onIntensity : offIntensity));
    }

    private IEnumerator FadeTo(float destination)
    {
        float start = target != null ? target.intensity : 0f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (target != null)
            {
                target.intensity = Mathf.Lerp(start, destination, t);
            }
            yield return null;
        }

        if (target != null)
        {
            target.intensity = destination;
        }
    }
}
