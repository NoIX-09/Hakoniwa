using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 可交互物体。挂在有 Collider 的物体上，PlayerInteractor 用射线找到并调用 Interact。
/// OnInteract 是 UnityEvent，Inspector 里可以自由绑动画、音效、灯光等。
/// </summary>
public class Interactable : MonoBehaviour
{
    [Header("提示")]
    [Tooltip("鼠标悬停时显示的文字。")]
    [SerializeField] private string prompt = "交互";

    [Header("交互")]
    [Tooltip("交互时播放的音效，可留空。")]
    [SerializeField] private AudioClip interactSound;

    [Tooltip("是否只能交互一次。")]
    [SerializeField] private bool interactOnce = false;

    [Tooltip("点击时触发的事件。可在 Inspector 里添加任意方法。")]
    [SerializeField] private UnityEvent onInteract = new UnityEvent();

    private bool used;

    public string Prompt => prompt;
    public bool CanInteract => !interactOnce || !used;
    public UnityEvent OnInteract => onInteract;

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(string newPrompt, AudioClip sound = null, bool once = false)
    {
        prompt = newPrompt;
        interactSound = sound;
        interactOnce = once;
    }

    public void Interact()
    {
        if (!CanInteract)
        {
            return;
        }

        used = true;

        if (interactSound != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySfx(interactSound);
        }

        onInteract?.Invoke();
    }
}
