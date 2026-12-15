using UnityEngine;

/// <summary>
/// 唱片机联动：点击唱片机播放/暂停 BGM，转盘转速和音乐播放状态保持同步。
/// </summary>
public class TurntableMusic : MonoBehaviour
{
    [SerializeField] private SpinToggle spin;
    [SerializeField] private AudioManager audioManager;

    public void Setup(SpinToggle spinToggle, AudioManager manager)
    {
        spin = spinToggle;
        audioManager = manager;
    }

    public void ToggleMusic()
    {
        if (audioManager == null)
        {
            audioManager = AudioManager.Instance;
        }

        if (audioManager != null)
        {
            audioManager.TogglePlay();
        }
        else if (spin != null)
        {
            spin.Toggle();
        }
    }

    private void Update()
    {
        if (spin == null)
        {
            return;
        }

        if (audioManager == null)
        {
            audioManager = AudioManager.Instance;
        }

        if (audioManager != null)
        {
            spin.SetSpinning(audioManager.IsPlaying);
        }
    }
}
