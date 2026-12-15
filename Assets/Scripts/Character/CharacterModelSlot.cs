using System;
using UnityEngine;

/// <summary>
/// 角色模型槽：默认不显示占位模型（空气），运行时载入玩家自备的模型。
/// 自备模型会被自动缩放到目标身高、脚底贴地、水平居中。
/// 模型来源可以是 Resources/Models 下的 prefab，也可以是 .glb / .gltf / .vrm 文件。
/// </summary>
public class CharacterModelSlot : MonoBehaviour
{
    [Header("默认模型")]
    [Tooltip("没有自备模型时显示的模型，留空则什么都不显示。")]
    [SerializeField] private GameObject defaultVisual;

    [Header("归一化")]
    [Tooltip("自备模型统一缩放到的身高（米）。")]
    [SerializeField] private float targetHeight = 1.15f;

    [Tooltip("模型朝向修正。有些模型默认背对镜头，可以旋转 180 度。")]
    [SerializeField] private float yawOffset = 0f;

    private Transform holder;
    private GameObject userModel;
    private IDisposable userModelOwner;
    private float heightScale = 1f;

    private const string YawPrefKey = "Hakoniwa.Model.Yaw";
    private const string ScalePrefKey = "Hakoniwa.Model.Scale";
    private bool transformPrefsLoaded;

    public bool HasUserModel => userModel != null;

    public GameObject UserModel => userModel;

    public string CurrentName => userModel != null ? userModel.name : "无模型";

    public float CurrentHeight => targetHeight * heightScale;

    /// <summary>模型替换或清空时触发，参数为新的模型根节点（无模型时为 null）。</summary>
    public event Action<GameObject> ModelChanged;

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(GameObject defaultModel)
    {
        defaultVisual = defaultModel;
        LoadTransformPrefs();
    }

    private void Awake()
    {
        LoadTransformPrefs();
    }

    private void LoadTransformPrefs()
    {
        if (transformPrefsLoaded) return;
        transformPrefsLoaded = true;
        if (PlayerPrefs.HasKey(YawPrefKey))
        {
            yawOffset = Mathf.Repeat(PlayerPrefs.GetFloat(YawPrefKey, 0f), 360f);
        }
        if (PlayerPrefs.HasKey(ScalePrefKey))
        {
            heightScale = Mathf.Clamp(PlayerPrefs.GetFloat(ScalePrefKey, 1f), 0.5f, 2f);
        }
    }

    private void SaveTransformPrefs()
    {
        PlayerPrefs.SetFloat(YawPrefKey, yawOffset);
        PlayerPrefs.SetFloat(ScalePrefKey, heightScale);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// 装入自备模型。owner 一般是 glTFast 的 GltfImport，换模型时负责释放。
    /// </summary>
    public void SetUserModel(GameObject instance, IDisposable owner = null)
    {
        if (instance == null)
        {
            return;
        }

        ClearUserModel(false);

        userModel = instance;
        userModelOwner = owner;

        if (holder == null)
        {
            holder = new GameObject("UserModelHolder").transform;
            holder.SetParent(transform, false);
        }

        instance.transform.SetParent(holder, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.Euler(0f, yawOffset, 0f);
        instance.transform.localScale = Vector3.one;

        if (defaultVisual != null)
        {
            defaultVisual.SetActive(false);
        }

        Normalize();
        ModelChanged?.Invoke(userModel);
    }

    /// <summary>恢复默认模型，并释放 glTF 资源。</summary>
    public void ClearUserModel(bool showDefault = true)
    {
        if (userModel != null)
        {
            Destroy(userModel);
            userModel = null;
        }

        if (userModelOwner != null)
        {
            userModelOwner.Dispose();
            userModelOwner = null;
        }

        heightScale = 1f;

        if (showDefault && defaultVisual != null)
        {
            defaultVisual.SetActive(true);
        }

        ModelChanged?.Invoke(null);
    }

    /// <summary>每次旋转 90 度。</summary>
    public void RotateBy(float degrees)
    {
        yawOffset = Mathf.Repeat(yawOffset + degrees, 360f);

        if (userModel != null)
        {
            userModel.transform.localRotation = Quaternion.Euler(0f, yawOffset, 0f);
            Normalize();
        }
        SaveTransformPrefs();
    }

    /// <summary>按倍率调整身高。</summary>
    public void ScaleBy(float factor)
    {
        heightScale = Mathf.Clamp(heightScale * factor, 0.5f, 2f);

        if (userModel != null)
        {
            Normalize();
        }
        SaveTransformPrefs();
    }

    public void ResetModel()
    {
        yawOffset = 0f;
        heightScale = 1f;
        PlayerPrefs.DeleteKey(YawPrefKey);
        PlayerPrefs.DeleteKey(ScalePrefKey);
        PlayerPrefs.Save();
        ClearUserModel(true);
    }

    /// <summary>把模型缩放到目标身高，脚底对齐到本地原点，XZ 居中。</summary>
    private void Normalize()
    {
        if (holder == null || userModel == null)
        {
            return;
        }

        holder.localPosition = Vector3.zero;
        holder.localScale = Vector3.one;

        Bounds bounds = BoundsInLocalSpace();
        if (bounds.size.y < 0.01f)
        {
            Debug.LogWarning($"[CharacterModelSlot] 模型 {userModel.name} 的包围盒高度太小，跳过归一化。");
            return;
        }

        float scale = targetHeight * heightScale / bounds.size.y;
        holder.localScale = Vector3.one * scale;

        bounds = BoundsInLocalSpace();
        holder.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
    }

    /// <summary>计算模型在槽本地空间里的包围盒（考虑 Y 轴旋转和缩放）。</summary>
    private Bounds BoundsInLocalSpace()
    {
        Renderer[] renderers = userModel.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        Bounds result = new Bounds(Vector3.zero, Vector3.one);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
            {
                continue;
            }

            Vector3 worldMin = r.bounds.min;
            Vector3 worldMax = r.bounds.max;

            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = new Vector3(
                    (c & 1) == 0 ? worldMin.x : worldMax.x,
                    (c & 2) == 0 ? worldMin.y : worldMax.y,
                    (c & 4) == 0 ? worldMin.z : worldMax.z);

                Vector3 local = transform.InverseTransformPoint(corner);
                min = Vector3.Min(min, local);
                max = Vector3.Max(max, local);
            }

            Bounds localBounds = new Bounds((min + max) * 0.5f, max - min);

            if (!hasBounds)
            {
                result = localBounds;
                hasBounds = true;
            }
            else
            {
                result.Encapsulate(localBounds);
            }
        }

        if (!hasBounds)
        {
            result = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, 1f, 0.5f));
        }

        return result;
    }
}
