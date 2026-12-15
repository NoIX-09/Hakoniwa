using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 第一/第三人称切换：V 键或右上角按钮。
/// 第一人称：隐藏角色、锁定鼠标、屏幕中心交互。
/// 第三人称：显示角色、解锁鼠标、鼠标位置交互。
/// </summary>
public class ViewModeController : MonoBehaviour
{
    [Header("相机")]
    [SerializeField] private Camera firstPersonCamera;
    [SerializeField] private Camera thirdPersonCamera;

    [Header("控制器")]
    [SerializeField] private FirstPersonController firstPersonController;
    [SerializeField] private ThirdPersonController thirdPersonController;

    [Header("角色")]
    [Tooltip("第一人称时隐藏的角色模型根节点。")]
    [SerializeField] private GameObject playerVisual;

    [Header("交互")]
    [SerializeField] private PlayerInteractor interactor;

    [Header("UI")]
    [SerializeField] private GameObject crosshair;
    [SerializeField] private Text modeLabel;
    [SerializeField] private Button modeButton;

    [Header("初始")]
    [SerializeField] private bool startInFirstPerson = false;

    private bool firstPerson;

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(Camera fpCamera, Camera tpCamera,
                      FirstPersonController fpController, ThirdPersonController tpController,
                      GameObject visual, PlayerInteractor playerInteractor,
                      GameObject crosshairObject, Text label, Button button)
    {
        firstPersonCamera = fpCamera;
        thirdPersonCamera = tpCamera;
        firstPersonController = fpController;
        thirdPersonController = tpController;
        playerVisual = visual;
        interactor = playerInteractor;
        crosshair = crosshairObject;
        modeLabel = label;
        modeButton = button;
    }

    private void Start()
    {
        if (modeButton != null)
        {
            modeButton.onClick.AddListener(Toggle);
        }

        SetMode(startInFirstPerson);
    }

    private void Update()
    {
        if (!GameInput.ModalUiOpen && GameInput.ViewTogglePressed)
        {
            Toggle();
        }
    }

    public void Toggle()
    {
        SetMode(!firstPerson);
    }

    public void ZoomIn()
    {
        if (firstPerson)
        {
            if (firstPersonController != null) firstPersonController.ZoomIn();
        }
        else if (thirdPersonController != null)
        {
            thirdPersonController.ZoomIn();
        }
    }

    public void ZoomOut()
    {
        if (firstPerson)
        {
            if (firstPersonController != null) firstPersonController.ZoomOut();
        }
        else if (thirdPersonController != null)
        {
            thirdPersonController.ZoomOut();
        }
    }

    public void SetMode(bool useFirstPerson)
    {
        firstPerson = useFirstPerson;

        if (firstPersonCamera != null)
        {
            firstPersonCamera.gameObject.SetActive(firstPerson);
            firstPersonCamera.tag = firstPerson ? "MainCamera" : "Untagged";
        }

        if (thirdPersonCamera != null)
        {
            thirdPersonCamera.gameObject.SetActive(!firstPerson);
            thirdPersonCamera.tag = firstPerson ? "Untagged" : "MainCamera";
        }

        if (firstPersonController != null)
        {
            firstPersonController.enabled = firstPerson;
        }

        if (thirdPersonController != null)
        {
            thirdPersonController.enabled = !firstPerson;
        }

        if (playerVisual != null)
        {
            playerVisual.SetActive(!firstPerson);
        }

        if (thirdPersonController != null)
        {
            thirdPersonController.SetHakoniwaMode(!firstPerson);
        }

        if (interactor != null)
        {
            interactor.SetRayCamera(firstPerson ? firstPersonCamera : thirdPersonCamera);
            interactor.SetScreenCenter(firstPerson);
        }

        if (crosshair != null)
        {
            crosshair.SetActive(firstPerson);
        }

        if (modeLabel != null)
        {
            modeLabel.text = firstPerson ? "第一人称" : "第三人称";
        }

        Cursor.lockState = firstPerson ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !firstPerson;

        SnapCameras();
    }

    public void SnapCameras()
    {
        if (firstPersonController != null && firstPersonController.enabled)
        {
            firstPersonController.Snap();
        }

        if (thirdPersonController != null && thirdPersonController.enabled)
        {
            thirdPersonController.Snap();
        }
    }
}
