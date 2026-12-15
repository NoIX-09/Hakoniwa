using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 触发器：玩家进入 BoxCollider 范围时播放动画和音效。
/// 建议在触发器物体上挂一个 Is Kinematic 的 Rigidbody，确保触发事件稳定。
/// </summary>
public class TriggerPlayAnimation : MonoBehaviour
{
    [Header("动画")]
    [Tooltip("带 Animation 组件的目标物体。")]
    [SerializeField] private Animation target;

    [Tooltip("要播放的 Animation Clip 名称。")]
    [SerializeField] private string clipName = "";

    [Header("音效")]
    [Tooltip("播放音效的 AudioSource，可留空。")]
    [SerializeField] private AudioSource audioSource;

    [Tooltip("进入触发器时播放的音效，可留空。")]
    [SerializeField] private AudioClip sound;

    [Header("触发规则")]
    [Tooltip("只触发一次。")]
    [SerializeField] private bool playOnce = true;

    [Tooltip("玩家对象的 Tag。")]
    [SerializeField] private string playerTag = "Player";

    [Tooltip("触发时额外调用的事件。")]
    [SerializeField] private UnityEvent onTriggered = new UnityEvent();

    private bool played;

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(Animation animationTarget, string animationClipName,
                      AudioSource source = null, AudioClip clip = null, bool once = true)
    {
        target = animationTarget;
        clipName = animationClipName;
        audioSource = source;
        sound = clip;
        playOnce = once;
    }

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (playOnce && played)
        {
            return;
        }

        Transform root = other.transform.root;
        if (!other.CompareTag(playerTag) && !root.CompareTag(playerTag))
        {
            return;
        }

        played = true;

        if (target != null && !string.IsNullOrEmpty(clipName) && target[clipName] != null)
        {
            target.Play(clipName);
        }

        if (audioSource != null && sound != null)
        {
            audioSource.PlayOneShot(sound);
        }
        else if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySfx(null);
        }

        onTriggered?.Invoke();
    }
}
