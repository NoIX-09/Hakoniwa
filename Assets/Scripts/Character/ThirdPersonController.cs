using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 第三人称：WASD 移动，按住鼠标拖动旋转视角，左键只负责交互。
/// 相机围绕角色旋转，挡视线的墙由 WallFadeManager 淡出。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class ThirdPersonController : MonoBehaviour
{
    [Header("相机")]
    [Tooltip("第三人称相机。")]
    [SerializeField] private Transform cameraTransform;

    [Tooltip("围绕点相对玩家的偏移。")]
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1f, 0f);

    [Header("环绕角度")]
    [SerializeField] private float yaw = 35f;
    [SerializeField] private float pitch = 30f;

    [Tooltip("水平旋转下限，避免相机绕到背墙后面。")]
    [SerializeField] private float minYaw = 5f;

    [Tooltip("水平旋转上限。")]
    [SerializeField] private float maxYaw = 85f;

    [Range(0f, 80f)]
    [SerializeField] private float minPitch = 5f;

    [Range(10f, 89f)]
    [SerializeField] private float maxPitch = 70f;

    [Header("距离")]
    [SerializeField] private float distance = 6.5f;
    [SerializeField] private float minDistance = 4f;
    [SerializeField] private float maxDistance = 9f;

    [Header("移动")]
    [Tooltip("移动速度（米/秒）。")]
    [SerializeField] private float moveSpeed = 2.2f;

    [Tooltip("加速度。")]
    [SerializeField] private float acceleration = 12f;

    [Tooltip("转身速度。")]
    [SerializeField] private float turnSpeed = 12f;

    [Tooltip("重力。")]
    [SerializeField] private float gravity = -20f;

    [Tooltip("贴地速度。")]
    [SerializeField] private float groundedStick = -2f;

    [Header("视角操作")]
    [Tooltip("鼠标拖动灵敏度。")]
    [Range(0.02f, 1f)]
    [SerializeField] private float dragSensitivity = 0.2f;

    [Tooltip("鼠标停在 UI 上时禁止旋转。")]
    [SerializeField] private bool blockWhenPointerOverUI = true;

    [Header("箱庭模式")]
    [Tooltip("第三人称箱庭模式：锁定视角，点击地面移动，点击可交互物体交互。")]
    [SerializeField] private bool hakoniwaMode = true;

    [Tooltip("点击移动的最大射线距离。")]
    [SerializeField] private float clickMaxDistance = 100f;

    [Header("摄像机活动空间")]
    [Tooltip("摄像机允许的最大 X（东墙内侧）。")]
    [SerializeField] private float maxCameraX = 2.05f;

    [Tooltip("摄像机允许的最大 Z（北墙内侧）。")]
    [SerializeField] private float maxCameraZ = 2.05f;

    [Tooltip("摄像机允许的最小 Y（地基平面以上）。")]
    [SerializeField] private float minCameraY = 0.18f;

    [Header("缩放")]
    [Tooltip("每次滚轮/按钮缩放的相对步长。")]
    [SerializeField] private float zoomStep = 0.15f;

    [Tooltip("双指捏合像素到缩放量的系数。")]
    [SerializeField] private float pinchZoomSensitivity = 0.008f;

    private CharacterController controller;
    private Vector3 planarVelocity;
    private float verticalVelocity;
    private float currentYaw;
    private float currentPitch;
    private float currentDistance;
    private float yawVelocity;
    private float pitchVelocity;
    private float distanceVelocity;
    private bool viewLocked;
    private bool hasMoveTarget;
    private Vector3 moveTarget;
    private readonly List<Vector3> pathPoints = new List<Vector3>();
    private int pathIndex;
    private Vector2 clickDownPosition;
    private float defaultYaw;
    private float defaultPitch;
    private float defaultDistance;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (cameraTransform == null)
        {
            Camera main = Camera.main;
            if (main != null)
            {
                cameraTransform = main.transform;
            }
        }

        currentYaw = yaw;
        currentPitch = pitch;
        currentDistance = distance;
        defaultYaw = yaw;
        defaultPitch = pitch;
        defaultDistance = distance;
    }

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(Transform camTransform)
    {
        cameraTransform = camTransform;
        Snap();
    }

    /// <summary>编辑器构建脚本用：设置相机围绕点的高度。</summary>
    public void SetPivotHeight(float height)
    {
        targetOffset = new Vector3(targetOffset.x, height, targetOffset.z);
        Snap();
    }

    /// <summary>编辑器构建脚本用：设置相机围绕点相对玩家的偏移。</summary>
    public void SetPivotOffset(Vector3 offset)
    {
        targetOffset = offset;
        Snap();
    }

    /// <summary>编辑器构建脚本用：设置初始角度和距离。</summary>
    public void Configure(float newYaw, float newPitch, float newDistance,
                          float newMinDistance, float newMaxDistance)
    {
        yaw = newYaw;
        pitch = newPitch;
        distance = newDistance;
        minDistance = newMinDistance;
        maxDistance = newMaxDistance;
        defaultYaw = newYaw;
        defaultPitch = newPitch;
        defaultDistance = newDistance;
        Snap();
    }

    /// <summary>整体缩放场景时同步缩放移动速度。</summary>
    public void ScaleMotion(float factor)
    {
        moveSpeed *= factor;
        acceleration *= factor;
        gravity *= factor;
        groundedStick *= factor;
    }

    /// <summary>编辑器构建脚本用：设置摄像机的三个活动平面（东墙 x、北墙 z、地基 y）。</summary>
    public void SetCameraBounds(float maxX, float maxZ, float minY)
    {
        maxCameraX = maxX;
        maxCameraZ = maxZ;
        minCameraY = minY;
        Snap();
    }

    /// <summary>缩放（正数拉近，负数拉远）。</summary>
    public void ZoomBy(float amount)
    {
        if (Mathf.Abs(amount) < 0.0001f)
        {
            return;
        }

        float step = Mathf.Clamp(amount, -1f, 1f) * zoomStep;
        distance = Mathf.Clamp(distance * (1f - step), minDistance, maxDistance);
    }

    public void ZoomIn()
    {
        ZoomBy(1f);
    }

    public void ZoomOut()
    {
        ZoomBy(-1f);
    }

    private void HandleZoom()
    {
        bool overUI = blockWhenPointerOverUI && GameInput.IsPointerOverUI();

        if (!overUI)
        {
            float scroll = GameInput.Scroll;
            if (Mathf.Abs(scroll) > 0.0001f)
            {
                ZoomBy(scroll * 1.35f);
            }
        }

        float pinch = GameInput.PinchDelta;
        if (Mathf.Abs(pinch) > 0.01f)
        {
            ZoomBy(pinch * pinchZoomSensitivity);
        }
    }

    /// <summary>第一/第三人称切换：箱庭模式锁定视角并启用点击移动。</summary>
    /// <summary>限制相机水平/俯仰/距离范围，防止绕到背墙后面穿帮。</summary>
    public void SetViewLimits(float minYawValue, float maxYawValue,
                              float minPitchValue, float maxPitchValue,
                              float minDistanceValue, float maxDistanceValue)
    {
        minYaw = minYawValue;
        maxYaw = maxYawValue;
        minPitch = Mathf.Clamp(minPitchValue, 0f, 80f);
        maxPitch = Mathf.Clamp(maxPitchValue, minPitch + 1f, 89f);
        minDistance = Mathf.Max(0.5f, minDistanceValue);
        maxDistance = Mathf.Max(minDistance + 0.1f, maxDistanceValue);

        yaw = Mathf.Clamp(yaw, minYaw, maxYaw);
        pitch = Mathf.Clamp(pitch, this.minPitch, this.maxPitch);
        distance = Mathf.Clamp(distance, minDistance, maxDistance);
        Snap();
    }

    public void SetHakoniwaMode(bool value)
    {
        hakoniwaMode = value;
        viewLocked = false;

        if (!value)
        {
            hasMoveTarget = false;
        }
        else
        {
            yaw = defaultYaw;
            pitch = defaultPitch;
            distance = defaultDistance;
            Snap();
        }
    }

    private void OnEnable()
    {
        currentYaw = yaw;
        currentPitch = pitch;
        currentDistance = distance;
        planarVelocity = Vector3.zero;
        Snap();
    }

    private void Update()
    {
        if (GameInput.ModalUiOpen)
        {
            return;
        }

        if (hakoniwaMode)
        {
            HandleClickToMove();
        }

        if (!viewLocked)
        {
            HandleDrag();
        }

        HandleZoom();
        MovePlayer();
    }

    private void HandleClickToMove()
    {
        if (GameInput.IsPointerOverUI())
        {
            return;
        }

        if (GameInput.ClickDown)
        {
            clickDownPosition = GameInput.PointerPosition;
        }

        if (!GameInput.ClickUp)
        {
            return;
        }

        if ((GameInput.PointerPosition - clickDownPosition).magnitude > 8f)
        {
            return;
        }

        Camera cam = cameraTransform != null ? cameraTransform.GetComponent<Camera>() : Camera.main;
        if (cam == null)
        {
            return;
        }

        Ray ray = cam.ScreenPointToRay(GameInput.PointerPosition);

        // 点在交互热区上时不要顺带触发点击移动（热区是 Trigger，普通射线会穿过它）。
        int interactLayer = LayerMask.NameToLayer("Interactable");
        if (interactLayer >= 0 &&
            Physics.Raycast(ray, out RaycastHit interactHit, clickMaxDistance,
                1 << interactLayer, QueryTriggerInteraction.Collide) &&
            interactHit.collider.GetComponentInParent<Interactable>() != null)
        {
            return;
        }

        if (!Physics.Raycast(ray, out RaycastHit hit, clickMaxDistance, ~0,
                QueryTriggerInteraction.Ignore))
        {
            return;
        }

        if (hit.collider.transform == transform ||
            hit.collider.transform.IsChildOf(transform) ||
            hit.collider.GetComponentInParent<Interactable>() != null)
        {
            return;
        }

        MoveTo(hit.point);
    }

    private void LateUpdate()
    {
        UpdateCamera();
    }

    private void HandleDrag()
    {
        if (viewLocked)
        {
            return;
        }

        bool overUI = blockWhenPointerOverUI && GameInput.IsPointerOverUI();

        if (overUI || !GameInput.LeftHeld)
        {
            return;
        }

        Vector2 delta = GameInput.LookDelta;
        yaw = Mathf.Repeat(yaw + delta.x * dragSensitivity, 360f);
        pitch = Mathf.Repeat(pitch - delta.y * dragSensitivity, 360f);
    }

    private void MovePlayer()
    {
        Vector2 input = GameInput.Move;
        Vector3 direction = Vector3.zero;

        if (input.sqrMagnitude > 0.0001f)
        {
            // 键盘优先，按下 WASD 时取消点击移动目标。
            hasMoveTarget = false;
            pathPoints.Clear();
            pathIndex = 0;

            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;

            if (cameraTransform != null)
            {
                forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
                right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up);
            }

            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            right = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;

            direction = forward * input.y + right * input.x;
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }
        }
        else if (hakoniwaMode && hasMoveTarget)
        {
            if (pathPoints.Count > 0 && pathIndex < pathPoints.Count)
            {
                moveTarget = pathPoints[pathIndex];
            }

            Vector3 toTarget = moveTarget - transform.position;
            toTarget.y = 0f;

            if (toTarget.sqrMagnitude < 0.04f)
            {
                pathIndex++;
                if (pathPoints.Count == 0 || pathIndex >= pathPoints.Count)
                {
                    hasMoveTarget = false;
                    pathPoints.Clear();
                    pathIndex = 0;
                }
                else
                {
                    moveTarget = pathPoints[pathIndex];
                }
            }
            else
            {
                direction = toTarget.normalized;
            }
        }

        Vector3 desiredVelocity = direction * moveSpeed;
        planarVelocity = Vector3.MoveTowards(planarVelocity, desiredVelocity, acceleration * Time.deltaTime);

        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion desiredRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, turnSpeed * Time.deltaTime);
        }

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = groundedStick;
        }
        verticalVelocity += gravity * Time.deltaTime;

        controller.Move((planarVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    private void UpdateCamera()
    {
        if (cameraTransform == null)
        {
            return;
        }

        currentYaw = Mathf.SmoothDampAngle(currentYaw, yaw, ref yawVelocity, 0.1f);
        currentPitch = Mathf.SmoothDampAngle(currentPitch, pitch, ref pitchVelocity, 0.1f);
        currentDistance = Mathf.SmoothDamp(currentDistance, distance, ref distanceVelocity, 0.1f);

        Vector3 pivot = transform.position + targetOffset;
        // 围绕点也限制在三个平面以内，避免玩家贴墙时目标点跑到墙后
        pivot.x = Mathf.Min(pivot.x, maxCameraX - 0.05f);
        pivot.z = Mathf.Min(pivot.z, maxCameraZ - 0.05f);
        pivot.y = Mathf.Max(pivot.y, minCameraY + 0.05f);

        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
        Vector3 back = rotation * Vector3.back;

        // 只能待在东墙(x<=maxCameraX)、北墙(z<=maxCameraZ)这两面和地基(y>=minCameraY)
        // 夹出的空间内：沿视线方向提前把距离截断到平面交点。
        float allowed = currentDistance;
        if (back.x > 0.0001f)
        {
            allowed = Mathf.Min(allowed, (maxCameraX - pivot.x) / back.x);
        }
        if (back.z > 0.0001f)
        {
            allowed = Mathf.Min(allowed, (maxCameraZ - pivot.z) / back.z);
        }
        if (back.y < -0.0001f)
        {
            allowed = Mathf.Min(allowed, (minCameraY - pivot.y) / back.y);
        }
        allowed = Mathf.Max(0.02f, allowed);

        cameraTransform.position = pivot + back * allowed;
        cameraTransform.rotation = rotation;
    }

    /// <summary>切换视角或重置镜头后立即到位。</summary>
    public void Snap()
    {
        currentYaw = yaw;
        currentPitch = pitch;
        currentDistance = distance;
        UpdateCamera();
    }

    /// <summary>点击移动/外部调用：走向世界坐标点。</summary>
    public bool HasMoveTarget => hasMoveTarget;

    public void MoveTo(Vector3 worldPoint)
    {
        pathPoints.Clear();
        pathIndex = 0;

        if (NavGrid.FindPath(transform.position, worldPoint, pathPoints) && pathPoints.Count > 0)
        {
            for (int i = 0; i < pathPoints.Count; i++)
            {
                Vector3 point = pathPoints[i];
                point.y = transform.position.y;
                pathPoints[i] = point;
            }

            moveTarget = pathPoints[0];
            hasMoveTarget = true;
            return;
        }

        // 网格没有可用路径时退回直线移动。
        pathPoints.Clear();
        moveTarget = worldPoint;
        moveTarget.y = transform.position.y;
        hasMoveTarget = true;
    }

    /// <summary>兼容旧调用。</summary>
    public void StopMoving()
    {
        planarVelocity = Vector3.zero;
        hasMoveTarget = false;
        pathPoints.Clear();
        pathIndex = 0;
    }
}
