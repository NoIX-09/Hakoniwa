using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 第一人称：鼠标即视线，WASD 移动。相机是玩家的子物体，X 轴俯仰，玩家 Y 轴转身。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("相机")]
    [Tooltip("第一人称相机，挂成玩家的子物体。")]
    [SerializeField] private Transform cameraTransform;

    [Tooltip("眼睛高度（米）。")]
    [SerializeField] private float eyeHeight = 1.1f;

    [Header("移动")]
    [Tooltip("移动速度（米/秒）。")]
    [SerializeField] private float moveSpeed = 2.2f;

    [Tooltip("加速度。")]
    [SerializeField] private float acceleration = 12f;

    [Tooltip("重力。")]
    [SerializeField] private float gravity = -20f;

    [Tooltip("贴地速度。")]
    [SerializeField] private float groundedStick = -2f;

    [Header("视角")]
    [Tooltip("鼠标灵敏度：每像素转多少度。")]
    [Range(0.02f, 1f)]
    [SerializeField] private float mouseSensitivity = 0.15f;

    [Header("缩放")]
    [Tooltip("每次滚轮/按钮缩放改变视野的比例。")]
    [SerializeField] private float zoomStep = 0.12f;
    [SerializeField] private float minFieldOfView = 35f;
    [SerializeField] private float maxFieldOfView = 80f;
    [SerializeField] private float pinchZoomSensitivity = 0.008f;

    [Tooltip("低头极限。")]
    [Range(-89f, 0f)]
    [SerializeField] private float minPitch = -70f;

    [Tooltip("抬头极限。")]
    [Range(0f, 89f)]
    [SerializeField] private float maxPitch = 70f;

    private CharacterController controller;
    private Camera viewCamera;
    private Vector3 planarVelocity;
    private float verticalVelocity;
    private float pitch;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (cameraTransform != null)
        {
            viewCamera = cameraTransform.GetComponent<Camera>();
        }
    }

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(Transform cam)
    {
        cameraTransform = cam;
    }

    /// <summary>整体缩放场景时同步缩放移动速度。</summary>
    public void ScaleMotion(float factor)
    {
        moveSpeed *= factor;
        acceleration *= factor;
        gravity *= factor;
        groundedStick *= factor;
    }

    /// <summary>编辑器构建脚本用：同时设置眼睛高度。</summary>
    public void Setup(Transform cam, float eyeHeightValue)
    {
        cameraTransform = cam;
        eyeHeight = Mathf.Max(0.2f, eyeHeightValue);

        if (cameraTransform != null)
        {
            cameraTransform.localPosition = new Vector3(0f, eyeHeight, 0f);
        }
    }

    private void Start()
    {
        if (viewCamera == null && cameraTransform != null)
        {
            viewCamera = cameraTransform.GetComponent<Camera>();
        }

        if (cameraTransform != null)
        {
            cameraTransform.localPosition = new Vector3(0f, eyeHeight, 0f);
            cameraTransform.localEulerAngles = Vector3.zero;
        }
    }

    private void Update()
    {
        if (controller == null || GameInput.ModalUiOpen)
        {
            return;
        }

        Vector2 look = GameInput.LookDelta;
        transform.Rotate(0f, look.x * mouseSensitivity, 0f, Space.Self);

        pitch = Mathf.Clamp(pitch - look.y * mouseSensitivity, minPitch, maxPitch);
        if (cameraTransform != null)
        {
            cameraTransform.localEulerAngles = new Vector3(pitch, 0f, 0f);
        }

        HandleZoom();

        Vector2 input = GameInput.Move;
        Vector3 move = transform.right * input.x + transform.forward * input.y;
        if (move.sqrMagnitude > 1f)
        {
            move.Normalize();
        }

        Vector3 targetVelocity = move * moveSpeed;
        planarVelocity = Vector3.MoveTowards(planarVelocity, targetVelocity, acceleration * Time.deltaTime);

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = groundedStick;
        }
        verticalVelocity += gravity * Time.deltaTime;

        controller.Move((planarVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    /// <summary>缩放（正数拉近，负数拉远），第一人称用视野 FOV 实现。</summary>
    public void ZoomBy(float amount)
    {
        if (viewCamera == null && cameraTransform != null)
        {
            viewCamera = cameraTransform.GetComponent<Camera>();
        }

        if (viewCamera == null || Mathf.Abs(amount) < 0.0001f)
        {
            return;
        }

        float step = Mathf.Clamp(amount, -1f, 1f) * zoomStep;
        viewCamera.fieldOfView = Mathf.Clamp(
            viewCamera.fieldOfView * (1f - step), minFieldOfView, maxFieldOfView);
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
        bool overUI = GameInput.IsPointerOverUI();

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

    /// <summary>切换视角后调用，重置俯仰。</summary>
    public void Snap()
    {
        pitch = 0f;

        if (cameraTransform != null)
        {
            cameraTransform.localPosition = new Vector3(0f, eyeHeight, 0f);
            cameraTransform.localEulerAngles = Vector3.zero;
        }
    }
}
