using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 角色动画驱动：
/// - 自动识别 Idle / Walk，并支持 Wave / Sit / Dance / Game / Drink / Eat / Sing。
/// - 模型缺少某个 clip 时自动降级：能用的动作照常播放，没有的动作直接跳过。
/// - 长时间无操作会随机播放一个可用动作。
/// - 兼容没有动画的模型：退回 IdleBobbing。
/// </summary>
public class CharacterAnimationDriver : MonoBehaviour
{
    [Header("引用")]
    [SerializeField] private CharacterModelSlot slot;
    [SerializeField] private CharacterController controller;
    [SerializeField] private IdleBobbing idleBobbing;

    [Header("移动动画")]
    [Tooltip("Walk 动画对应的移动速度（米/秒），用来同步脚步。")]
    [SerializeField] private float walkReferenceSpeed = 1.7f;

    [Tooltip("超过这个速度就算在走路。")]
    [SerializeField] private float walkThreshold = 0.12f;

    [Tooltip("动作切换的淡入时间。")]
    [SerializeField] private float fadeTime = 0.16f;

    // 坐下时模型底部相对角色根节点的偏移（米）：负值表示让角色稍微陷进松软的坐垫，
    // 使裙摆 / 臀部贴合坐垫表面，而不是悬在坐垫上方。
    private const float SitLegDepth = -0.09f;

    [Header("待机随机动作")]
    [Tooltip("无操作多久后开始随机动作。")]
    [SerializeField] private float idleActionDelay = 18f;

    [Tooltip("随机动作之间的间隔范围（秒）。")]
    [SerializeField] private Vector2 idleActionInterval = new Vector2(12f, 24f);

    private readonly Dictionary<string, AnimationState> states =
        new Dictionary<string, AnimationState>(StringComparer.OrdinalIgnoreCase);

    private Animation animationTarget;
    private AnimationState idleState;
    private AnimationState walkState;
    private AnimationState sitState;
    private AnimationState holdingState;
    private Coroutine actionRoutine;
    private string heldActionName = string.Empty;

    private bool walking;
    private bool sitting;
    private bool playingAction;
    private bool resumeSittingAfterAction;
    [Tooltip("进场时若无自备模型则等待模型载入后直接坐到坐垫上（本场景默认开启）。")]
    [SerializeField] private bool startSitting = true;
    private bool spawnSitApplied;

    private float idleTime;
    private float nextIdleActionTime;
    private float scriptedHoldUntil;

    private Transform visualRoot;
    private Vector3 visualBasePosition;
    private float seatSurfaceY = float.NaN;
    private float currentSitLift;

    public event Action ActionsChanged;

    public bool HasAnimation => animationTarget != null;
    public bool HasAction(string action) => GetState(action) != null;

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(CharacterModelSlot modelSlot, CharacterController characterController,
                      IdleBobbing bobbing, bool spawnSitting = false)
    {
        slot = modelSlot;
        controller = characterController;
        idleBobbing = bobbing;
        startSitting = spawnSitting;
        sitting = spawnSitting;
        CacheVisualRoot();
    }

    private void CacheVisualRoot()
    {
        if (visualRoot == null && idleBobbing != null)
        {
            visualRoot = idleBobbing.transform.parent;
            if (visualRoot != null)
            {
                visualBasePosition = visualRoot.localPosition;
            }
        }
    }

    /// <summary>角色外观根节点的世界缩放，用于把世界高度换算到本地坐标。</summary>
    private float VisualScale
    {
        get
        {
            if (visualRoot == null) return 1f;
            float s = Mathf.Abs(visualRoot.localScale.y);
            return s > 0.0001f ? s : 1f;
        }
    }

    /// <summary>根据坐垫表面世界高度计算角色需要抬起的高度。</summary>
    public float ComputeSeatLift(float surfaceWorldY)
    {
        float lift = surfaceWorldY - transform.position.y + SitLegDepth * VisualScale;
        return Mathf.Clamp(lift, 0f, 0.6f * VisualScale);
    }

    /// <summary>角色当前是否站在坐垫范围内，返回对应坐垫表面高度。</summary>
    private float ResolveSpawnSeatSurface()
    {
        string[] names = { "CloudCushion", "BowlCushion" };
        Vector3 p = transform.position;
        for (int i = 0; i < names.Length; i++)
        {
            GameObject cushion = GameObject.Find(names[i]);
            if (cushion == null) continue;
            Renderer[] renderers = cushion.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds bounds = new Bounds(cushion.transform.position, Vector3.zero);
            for (int r = 0; r < renderers.Length; r++)
            {
                if (renderers[r] == null || renderers[r] is ParticleSystemRenderer) continue;
                if (!hasBounds) { bounds = renderers[r].bounds; hasBounds = true; }
                else bounds.Encapsulate(renderers[r].bounds);
            }
            if (!hasBounds) continue;
            if (p.x >= bounds.min.x - 0.15f && p.x <= bounds.max.x + 0.15f &&
                p.z >= bounds.min.z - 0.15f && p.z <= bounds.max.z + 0.15f)
            {
                return bounds.max.y;
            }
        }

        return p.y + 0.17f * VisualScale;
    }

    /// <summary>编辑器构建脚本用：整体缩放场景时同步行走动画参考速度。</summary>
    public void SetWalkReferenceSpeed(float speed)
    {
        walkReferenceSpeed = Mathf.Max(0.1f, speed);
    }

    private void OnEnable()
    {
        if (slot != null)
        {
            slot.ModelChanged += OnModelChanged;
        }

        Bind(slot != null ? slot.UserModel : null);
    }

    private void OnDisable()
    {
        if (slot != null)
        {
            slot.ModelChanged -= OnModelChanged;
        }

        StopAction();
    }

    private void OnModelChanged(GameObject model)
    {
        Bind(model);
    }

    private void Bind(GameObject model)
    {
        StopAction();
        CacheVisualRoot();
        animationTarget = null;
        idleState = null;
        walkState = null;
        sitState = null;
        states.Clear();
        walking = false;
        playingAction = false;
        holdingState = null;
        heldActionName = string.Empty;
        idleTime = 0f;
        nextIdleActionTime = 0f;

        if (model == null)
        {
            sitting = false;
            SetBobbing(true);
            ActionsChanged?.Invoke();
            return;
        }

        Animation best = null;
        int bestScore = 0;

        foreach (Animation candidate in model.GetComponentsInChildren<Animation>(true))
        {
            int score = CountRecognizedClips(candidate);
            if (score > bestScore)
            {
                best = candidate;
                bestScore = score;
            }
        }

        if (best == null)
        {
            sitting = false;
            SetBobbing(true);
            ActionsChanged?.Invoke();
            return;
        }

        animationTarget = best;
        Register(best, "Idle", "idle", "stand", "wait");
        Register(best, "Walk", "walk", "run", "move");
        Register(best, "Wave", "wave", "hello", "greet");
        Register(best, "Sit", "sit", "seat");
        Register(best, "Dance", "dance");
        Register(best, "Game", "game", "play");
        Register(best, "Drink", "drink");
        Register(best, "Eat", "eat");
        Register(best, "Sing", "sing", "song");

        idleState = GetState("Idle") ?? GetState("Walk") ?? FirstState();
        walkState = GetState("Walk") ?? idleState;
        sitState = GetState("Sit");

        if (idleState == null)
        {
            animationTarget = null;
            sitting = false;
            SetBobbing(true);
            ActionsChanged?.Invoke();
            return;
        }

        // 出生坐下要等到真正带骨骼动画的模型载入后再应用；
        // 之后换模型则保留当前坐/站状态。
        if (!spawnSitApplied)
        {
            sitting = startSitting && sitState != null;
            spawnSitApplied = true;
        }
        else
        {
            sitting = sitting && sitState != null;
        }

        SetBobbing(false);
        animationTarget.playAutomatically = false;
        animationTarget.Stop();

        PrepareLoop(idleState);
        PrepareLoop(walkState);
        PrepareLoop(sitState);

        foreach (AnimationState state in states.Values)
        {
            if (state != idleState && state != walkState && state != sitState)
            {
                state.wrapMode = WrapMode.Once;
            }
        }

        if (sitting && float.IsNaN(seatSurfaceY))
        {
            seatSurfaceY = ResolveSpawnSeatSurface();
        }
        if (!sitting)
        {
            seatSurfaceY = float.NaN;
        }

        PlayIdleOrSit(fadeTime);
        ResetIdleTimer();
        ActionsChanged?.Invoke();
    }

    private int CountRecognizedClips(Animation animation)
    {
        int score = 0;
        foreach (AnimationState state in animation)
        {
            string name = state.name.ToLowerInvariant();
            if (ContainsAny(name, "idle", "stand", "wait", "walk", "run", "move",
                    "wave", "hello", "greet", "sit", "seat", "dance", "game", "play",
                    "drink", "eat", "sing", "song"))
            {
                score++;
            }
        }

        return score;
    }

    private void Register(Animation animation, string key, params string[] aliases)
    {
        if (states.ContainsKey(key))
        {
            return;
        }

        AnimationState state = FindClip(animation, aliases);
        if (state != null)
        {
            states[key] = state;
        }
    }

    private AnimationState GetState(string key)
    {
        return key != null && states.TryGetValue(key, out AnimationState state) ? state : null;
    }

    private AnimationState FirstState()
    {
        foreach (AnimationState state in states.Values)
        {
            return state;
        }

        return null;
    }

    private static AnimationState FindClip(Animation animation, params string[] keys)
    {
        // 先找完全同名，再找包含关系，避免 "idle" 误匹配到奇怪的长名字。
        foreach (AnimationState state in animation)
        {
            string name = state.name.ToLowerInvariant();
            foreach (string key in keys)
            {
                if (name == key)
                {
                    return state;
                }
            }
        }

        foreach (AnimationState state in animation)
        {
            string name = state.name.ToLowerInvariant();
            foreach (string key in keys)
            {
                if (name.Contains(key))
                {
                    return state;
                }
            }
        }

        return null;
    }

    private static bool ContainsAny(string name, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (name.Contains(key))
            {
                return true;
            }
        }

        return false;
    }

    private static void PrepareLoop(AnimationState state)
    {
        if (state == null)
        {
            return;
        }

        state.wrapMode = WrapMode.Loop;
        state.speed = 1f;
        state.weight = 1f;
        state.enabled = true;
    }

    private void SetBobbing(bool enabled)
    {
        if (idleBobbing == null)
        {
            return;
        }

        idleBobbing.enabled = enabled;

        if (!enabled)
        {
            idleBobbing.transform.localPosition = Vector3.zero;
        }
    }

    /// <summary>持续保持类动作：播放后维持循环，直到移动、切换动作或再次点击取消。</summary>
    private static bool IsSustainedAction(string action)
    {
        return string.Equals(action, "Sit", StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "Dance", StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "Game", StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "Sing", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>播放一个动作；缺少该动作时返回 false，不报错。</summary>
    public bool PlayAction(string action)
    {
        return PlayActionInternal(action, false);
    }

    private bool PlayActionInternal(string action, bool forceOneShot)
    {
        bool isSit = string.Equals(action, "Sit", StringComparison.OrdinalIgnoreCase);
        if (isSit && !forceOneShot)
        {
            ToggleSit();
            return true;
        }

        AnimationState state = GetState(action);
        if (state == null || animationTarget == null)
        {
            return false;
        }

        bool sustained = !forceOneShot && IsSustainedAction(action);
        bool wasSameHold = sustained && holdingState != null &&
                           string.Equals(heldActionName, action, StringComparison.OrdinalIgnoreCase);

        StopAction();
        scriptedHoldUntil = Time.time + 0.35f;
        walking = false;

        if (wasSameHold)
        {
            // 再次点击同一个持续动作：收起动作回到站立/待机
            sitting = false;
            PlayIdleOrSit(fadeTime);
            ResetIdleTimer();
            return true;
        }

        if (sustained)
        {
            sitting = false;
            resumeSittingAfterAction = false;
            playingAction = false;
            state.wrapMode = WrapMode.Loop;
            state.speed = 1f;
            state.time = 0f;
            animationTarget.CrossFade(state.name, fadeTime);
            holdingState = state;
            heldActionName = action;
            ResetIdleTimer();
            return true;
        }

        resumeSittingAfterAction = sitting && sitState != null;
        sitting = false;
        playingAction = true;
        state.wrapMode = WrapMode.Once;
        state.speed = 1f;
        state.time = 0f;
        animationTarget.CrossFade(state.name, fadeTime);
        actionRoutine = StartCoroutine(FinishAction(state));
        ResetIdleTimer();
        return true;
    }

    /// <summary>明确坐下（不切换）；没有 Sit 动画时不做任何事。</summary>
    public void SitDown()
    {
        if (sitState == null || animationTarget == null)
        {
            return;
        }

        StopAction();
        scriptedHoldUntil = Time.time + 0.35f;
        walking = false;
        sitting = true;
        seatSurfaceY = float.NaN;
        if (CozyAudio.Instance != null) CozyAudio.Instance.PlayCloth();
        PlayState(sitState, fadeTime);
        ResetIdleTimer();
    }

    /// <summary>坐到指定高度（坐垫表面）的坐姿。surfaceWorldY 为坐垫表面的世界 Y。</summary>
    public void SitDown(float seatSurfaceWorldY)
    {
        SitDown();
        if (sitting)
        {
            seatSurfaceY = seatSurfaceWorldY;
        }
    }

    /// <summary>明确站起。</summary>
    public void StandUp()
    {
        if (animationTarget == null)
        {
            return;
        }

        StopAction();
        scriptedHoldUntil = Time.time + 0.35f;
        sitting = false;
        walking = false;
        seatSurfaceY = float.NaN;
        if (CozyAudio.Instance != null) CozyAudio.Instance.PlayCloth();
        PlayState(idleState, fadeTime);
        ResetIdleTimer();
    }

    public void ToggleSit()
    {
        if (sitState == null || animationTarget == null)
        {
            return;
        }

        StopAction();
        scriptedHoldUntil = Time.time + 0.35f;
        sitting = !sitting;
        walking = false;
        if (CozyAudio.Instance != null) CozyAudio.Instance.PlayCloth();

        if (sitting)
        {
            seatSurfaceY = float.NaN;
            animationTarget.CrossFade(sitState.name, fadeTime);
        }
        else
        {
            seatSurfaceY = float.NaN;
            PlayState(idleState, fadeTime);
        }

        ResetIdleTimer();
    }

    private IEnumerator FinishAction(AnimationState state)
    {
        float duration = Mathf.Max(0.2f, state.length);
        yield return new WaitForSeconds(duration);

        playingAction = false;
        actionRoutine = null;

        if (resumeSittingAfterAction && sitState != null)
        {
            sitting = true;
        }

        resumeSittingAfterAction = false;
        PlayIdleOrSit(fadeTime);
        ResetIdleTimer();
    }

    private void StopAction()
    {
        if (actionRoutine != null)
        {
            StopCoroutine(actionRoutine);
            actionRoutine = null;
        }

        playingAction = false;
        resumeSittingAfterAction = false;
        holdingState = null;
        heldActionName = string.Empty;
    }

    private void PlayIdleOrSit(float fade)
    {
        if (sitting && sitState != null)
        {
            PlayState(sitState, fade);
        }
        else
        {
            PlayState(idleState, fade);
        }
    }

    private void PlayState(AnimationState state, float fade)
    {
        if (animationTarget == null || state == null)
        {
            return;
        }

        animationTarget.CrossFade(state.name, fade);
    }

    private void ResetIdleTimer()
    {
        idleTime = 0f;
        nextIdleActionTime = Time.time + idleActionDelay;
    }

    private void Update()
    {
        UpdateSitLift();

        if (animationTarget == null || idleState == null)
        {
            return;
        }

        float planarSpeed = 0f;

        if (controller != null)
        {
            Vector3 velocity = controller.velocity;
            velocity.y = 0f;
            planarSpeed = velocity.magnitude;
        }

        bool canMoveNow = Time.time >= scriptedHoldUntil;
        bool wantWalk = walkState != null && planarSpeed > walkThreshold && canMoveNow;

        if (playingAction)
        {
            if (wantWalk)
            {
                // 移动可以打断一次性动作
                StopAction();
                sitting = false;
            }
            else
            {
                idleTime = 0f;
                return;
            }
        }

        if (wantWalk && !walking)
        {
            walking = true;
            sitting = false;
            seatSurfaceY = float.NaN;
            StopAction();
            PlayState(walkState, fadeTime);
        }
        else if (!wantWalk && walking)
        {
            walking = false;
            PlayIdleOrSit(fadeTime);
        }

        if (walking && walkState != null)
        {
            walkState.speed = Mathf.Clamp(planarSpeed / Mathf.Max(0.1f, walkReferenceSpeed),
                0.55f, 1.8f);
            idleTime = 0f;
            return;
        }
        else if (idleState != null)
        {
            idleState.speed = 1f;
        }

        // 持续动作 / 坐姿：保持当前动作，不插入随机待机动作
        if (holdingState != null)
        {
            holdingState.speed = 1f;
            idleTime = 0f;
            return;
        }

        if (sitting && sitState != null)
        {
            sitState.speed = 1f;
            idleTime = 0f;
            return;
        }

        idleTime += Time.deltaTime;
        if (idleTime >= idleActionDelay && Time.time >= nextIdleActionTime)
        {
            if (TryRandomIdleAction())
            {
                ResetIdleTimer();
            }
        }
    }

    private void UpdateSitLift()
    {
        if (visualRoot == null)
        {
            CacheVisualRoot();
            if (visualRoot == null) return;
        }

        float target = 0f;
        if (sitting && !walking && sitState != null && !float.IsNaN(seatSurfaceY))
        {
            target = ComputeSeatLift(seatSurfaceY);
        }
        currentSitLift = Mathf.MoveTowards(currentSitLift, target, Time.deltaTime * 1.6f * VisualScale);
        visualRoot.localPosition = visualBasePosition +
            Vector3.up * (currentSitLift / VisualScale);
    }

    private bool TryRandomIdleAction()
    {
        List<string> available = new List<string>();

        foreach (string key in ActionSettings.GetRandomPool())
        {
            if (GetState(key) != null)
            {
                available.Add(key);
            }
        }

        if (available.Count == 0)
        {
            return false;
        }

        string action = available[UnityEngine.Random.Range(0, available.Count)];
        // 随机待机动作只播一次，不进入持续保持状态
        return PlayActionInternal(action, true);
    }
}
