using System.Collections;
using UnityEngine;

/// <summary>
/// 场景触发点：点击坐垫/唱片机等物体时，角色先走到该点的位置，再播放配置的动作。
/// 找不到目的地或不在第三人称时，直接在原地播放，保证降级可用。
/// </summary>
public class ActionTrigger : MonoBehaviour
{
    [SerializeField] private CharacterAnimationDriver driver;
    [SerializeField] private ThirdPersonController mover;
    [SerializeField] private string triggerId;
    [SerializeField] private string defaultAction = "Sit";
    [SerializeField] private Vector3 destination;
    [SerializeField] private float destinationYaw;
    [SerializeField] private bool hasDestination;
    [SerializeField] private Vector3 approach;
    [SerializeField] private bool hasApproach;
    [SerializeField] private bool moveSucceeded;

    private Coroutine routine;

    public string TriggerId => triggerId;

    public void Setup(CharacterAnimationDriver animationDriver, string id, string fallbackAction)
    {
        driver = animationDriver;
        triggerId = id;
        defaultAction = fallbackAction;
        hasDestination = false;
    }

    public void Setup(CharacterAnimationDriver animationDriver, ThirdPersonController characterMover,
                      string id, string fallbackAction, Vector3 targetPosition, float targetYaw,
                      Vector3 approachPosition = default, bool useApproach = false)
    {
        driver = animationDriver;
        mover = characterMover;
        triggerId = id;
        defaultAction = fallbackAction;
        destination = targetPosition;
        destinationYaw = targetYaw;
        hasDestination = true;
        approach = approachPosition;
        hasApproach = useApproach;
    }

    public void Trigger()
    {
        if (driver == null)
        {
            return;
        }

        string action = ActionSettings.GetTriggerAction(triggerId, defaultAction);
        if (string.IsNullOrEmpty(action))
        {
            return;
        }

        if (routine != null)
        {
            StopCoroutine(routine);
        }

        routine = StartCoroutine(GoThenAct(action));
    }

    private IEnumerator MoveToPoint(Vector3 target, float timeout)
    {
        moveSucceeded = false;
        mover.MoveTo(target);
        float remaining = timeout;

        while (remaining > 0f)
        {
            Vector3 current = mover.transform.position;
            float distance = Vector3.Distance(
                new Vector3(current.x, 0f, current.z),
                new Vector3(target.x, 0f, target.z));

            if (distance < 0.18f)
            {
                moveSucceeded = true;
                yield break;
            }

            if (!mover.HasMoveTarget && distance > 0.45f)
            {
                yield break;
            }

            remaining -= Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator GoThenAct(string action)
    {
        if (hasDestination && mover != null && mover.isActiveAndEnabled)
        {
            yield return MoveToPoint(destination, 15f);
            if (!moveSucceeded)
            {
                routine = null;
                yield break;
            }

            mover.StopMoving();
            mover.transform.rotation = Quaternion.Euler(0f, destinationYaw, 0f);
            // 等一帧让 CharacterController 的速度归零，避免 Walk 把刚播放的动作顶掉。
            yield return null;
        }

        if (string.Equals(action, "Sit", System.StringComparison.OrdinalIgnoreCase))
        {
            driver.SitDown(ResolveSeatSurface(driver));
        }
        else
        {
            driver.StandUp();
            driver.PlayAction(action);
        }

        routine = null;
    }

    private float ResolveSeatSurface(CharacterAnimationDriver animationDriver)
    {
        string cushionName = triggerId != null &&
            triggerId.IndexOf("bowl", System.StringComparison.OrdinalIgnoreCase) >= 0
                ? "BowlCushion"
                : "CloudCushion";
        GameObject cushion = GameObject.Find(cushionName);
        if (cushion != null)
        {
            Renderer[] renderers = cushion.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds bounds = new Bounds(cushion.transform.position, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (hasBounds) return bounds.max.y;
        }

        return animationDriver.transform.position.y + 0.17f;
    }
}
