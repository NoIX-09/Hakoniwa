using UnityEngine;

/// <summary>桌上的小笼包 / 热茶交互：播放动作、生活音效和轻提示。</summary>
public class CozyTableInteraction : MonoBehaviour
{
    public enum PropKind
    {
        Bao = 0,
        Tea = 1
    }

    [SerializeField] private PropKind kind = PropKind.Bao;
    private float cooldownUntil;

    public void Setup(PropKind propKind)
    {
        kind = propKind;
    }

    public void InteractProp()
    {
        if (Time.time < cooldownUntil) return;
        cooldownUntil = Time.time + 0.8f;

        string message;
        string action;
        if (kind == PropKind.Bao)
        {
            if (CozyAudio.Instance != null) CozyAudio.Instance.PlaySteam();
            message = "掀开蒸笼，小笼包还冒着热气";
            action = "Eat";
        }
        else
        {
            if (CozyAudio.Instance != null) CozyAudio.Instance.PlaySip();
            message = "抿一口热茶，暖乎乎的";
            action = "Drink";
        }

        CharacterAnimationDriver driver = FindFirstObjectByType<CharacterAnimationDriver>();
        if (driver != null)
        {
            if (!driver.PlayAction(action))
            {
                driver.PlayAction("Wave");
            }
        }

        TVTerminal terminal = FindFirstObjectByType<TVTerminal>();
        if (terminal != null) terminal.ShowToast(message);
    }
}
