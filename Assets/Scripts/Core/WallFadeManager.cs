using UnityEngine;

/// <summary>
/// 从相机向角色发射一条射线，把射线穿过的所有墙/门窗标记为遮挡。
/// 相比按墙法线判断，多房间户型也能正确看穿。
/// 墙和门窗放在 Ignore Raycast 层（Layer 2），管理器只检测这一层。
/// </summary>
public class WallFadeManager : MonoBehaviour
{
    [Header("目标")]
    [Tooltip("射线终点，一般拖入 Player。留空会自动找 Tag 为 Player 的对象。")]
    [SerializeField] private Transform viewTarget;

    [Tooltip("射线终点相对角色的高度偏移。")]
    [SerializeField] private float targetHeight = 0.7f;

    [Header("检测")]
    [Tooltip("参与遮挡检测的层，默认 Ignore Raycast（墙和门窗都在这一层）。")]
    [SerializeField] private LayerMask wallMask;

    [Tooltip("最远检测距离（米）。")]
    [SerializeField] private float maxDistance = 60f;

    private Camera cam;
    private WallFade[] walls;

    private void Start()
    {
        cam = Camera.main;

        if (viewTarget == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
            {
                viewTarget = playerObject.transform;
            }
        }

        if (wallMask.value == 0)
        {
            int layer = LayerMask.NameToLayer("Ignore Raycast");
            wallMask = 1 << layer;
        }

        // 房间一次只激活一个，但墙列表要包含未激活房间，切换后才能正常淡出。
        walls = FindObjectsByType<WallFade>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(Transform target)
    {
        viewTarget = target;

        int wallLayer = LayerMask.NameToLayer("Ignore Raycast");
        int doorLayer = LayerMask.NameToLayer("Interactable");

        int mask = 0;
        if (wallLayer >= 0) mask |= 1 << wallLayer;
        if (doorLayer >= 0) mask |= 1 << doorLayer;

        // 构建脚本固定把门窗放在 Layer 8；即使 TagManager 还没刷新也包含它。
        mask |= 1 << 8;
        wallMask = mask;
    }

    private void LateUpdate()
    {
        // 每帧取当前主相机：第一/第三人称切换后不能继续用旧相机的位置。
        cam = Camera.main;

        if (cam == null || viewTarget == null || walls == null)
        {
            return;
        }

        for (int i = 0; i < walls.Length; i++)
        {
            if (walls[i] != null)
            {
                walls[i].SetOccluding(false);
            }
        }

        Vector3 origin = cam.transform.position;
        Vector3 target = viewTarget.position + Vector3.up * targetHeight;
        Vector3 direction = target - origin;
        float distance = direction.magnitude;

        // 第一人称相机就在角色身上，不需要也没法用射线判断墙体遮挡。
        if (distance < 0.5f)
        {
            return;
        }

        direction /= distance;
        distance = Mathf.Min(distance, maxDistance);

        RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, wallMask,
                                               QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits.Length; i++)
        {
            WallFade wall = hits[i].collider.GetComponentInParent<WallFade>();
            if (wall != null)
            {
                wall.SetOccluding(true);
            }
        }
    }
}
