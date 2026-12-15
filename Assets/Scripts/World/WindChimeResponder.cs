using UnityEngine;

/// <summary>
/// 风铃反馈：根据风力/雨雪/夜晚调整摆动速度，偶尔自动发声；
/// 角色靠近时摆动更明显并更容易触发清脆声，点击可主动拨响。
/// </summary>
public class WindChimeResponder : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private AudioSource chimeSource;
    [SerializeField] private float baseSpeed = 1f;

    private RainController rain;
    private DayNightController dayNight;
    private Transform player;
    private float ringBoost;
    private float nextChimeTime;
    private float nextLookupTime;

    public void Setup(Animator target)
    {
        animator = target;
    }

    private void Start()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        FindRefs();
        chimeSource = gameObject.AddComponent<AudioSource>();
        chimeSource.playOnAwake = false;
        chimeSource.loop = false;
        chimeSource.spatialBlend = 1f;
        chimeSource.rolloffMode = AudioRolloffMode.Linear;
        chimeSource.minDistance = 1.6f;
        chimeSource.maxDistance = 10f;
        chimeSource.dopplerLevel = 0f;
        nextChimeTime = Time.time + Random.Range(4f, 8f);
    }

    private void FindRefs()
    {
        if (rain == null) rain = FindFirstObjectByType<RainController>();
        if (dayNight == null) dayNight = FindFirstObjectByType<DayNightController>();
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        nextLookupTime -= dt;
        if (nextLookupTime <= 0f)
        {
            nextLookupTime = 2f;
            FindRefs();
        }

        float weather = rain != null ? rain.CurrentAmount : 0f;
        float night = dayNight != null ? dayNight.NightAmount : 0f;
        float wind = 0.78f + weather * 0.9f + night * 0.08f;
        float near = 0f;
        if (player != null)
        {
            float d = Vector3.Distance(player.position, transform.position);
            near = Mathf.Clamp01(1f - d / 3.2f);
            wind += near * 0.28f;
        }

        ringBoost = Mathf.MoveTowards(ringBoost, 0f, dt * 0.75f);
        if (animator != null)
        {
            animator.speed = Mathf.Clamp(baseSpeed * wind + ringBoost * 2.4f, 0.55f, 3.2f);
        }

        if (Time.time >= nextChimeTime)
        {
            float interval = Mathf.Lerp(13f, 4.5f, Mathf.Clamp01(weather)) / Mathf.Max(0.6f, 0.8f + near * 0.7f);
            interval *= Random.Range(0.75f, 1.25f);
            PlayChime(Mathf.Lerp(0.18f, 0.48f, Mathf.Clamp01(weather + near * 0.5f)));
            nextChimeTime = Time.time + Mathf.Max(1.5f, interval);
        }
    }

    public void Ring()
    {
        ringBoost = 1f;
        PlayChime(0.62f);
        nextChimeTime = Time.time + Random.Range(1.4f, 3.2f);
    }

    private void PlayChime(float volume)
    {
        if (chimeSource == null || CozyAudio.Instance == null) return;
        AudioClip clip = CozyAudio.Instance.GetRandomChimeClip();
        if (clip == null) return;
        chimeSource.pitch = Random.Range(0.96f, 1.06f);
        chimeSource.volume = CozyAudio.Instance.AmbientGain;
        chimeSource.PlayOneShot(clip, volume);
    }
}
