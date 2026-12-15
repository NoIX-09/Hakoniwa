using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 单面墙/门窗组的淡出。遮挡判断由 WallFadeManager 统一完成：
/// 相机到角色的射线穿过的墙会被标记为遮挡，脚本负责平滑改 alpha。
/// 材质必须是 URP Lit + Transparent。
/// </summary>
public class WallFade : MonoBehaviour
{
    [Header("淡出")]
    [Tooltip("被遮挡时的 alpha。设 0 表示完全隐去，只保留其他三面墙。")]
    [Range(0f, 0.6f)]
    [SerializeField] private float fadedAlpha = 0.15f;

    [Tooltip("淡入淡出的速度，越大越干脆。")]
    [Range(0.5f, 20f)]
    [SerializeField] private float fadeSpeed = 6f;

    [Header("渲染")]
    [Tooltip("参与淡出的 Renderer。留空会自动收集自身和子物体。")]
    [SerializeField] private Renderer[] renderers;

    [Tooltip("墙淡出时关闭阴影投射，避免透明墙投出怪影子。")]
    [SerializeField] private bool disableShadowsWhenFaded = true;

    [Tooltip("即使完全不透明也不投射阴影（屋顶用，避免遮暗室内）。")]
    [SerializeField] private bool neverCastShadows = false;

    [Tooltip("相机高于物体且朝向它时淡出（平屋顶用）。")]
    [SerializeField] private bool fadeWhenAbove = false;

    [Header("遮挡判断")]
    [Tooltip("勾选后按相机在墙的哪一侧判断遮挡（连续公寓的墙用）。不勾选时由 WallFadeManager 的射线判断。")]
    [SerializeField] private bool useCameraSide = false;

    [Tooltip("墙朝房间内部的法线（局部坐标）。")]
    [SerializeField] private Vector3 inwardNormal = Vector3.forward;

    private MaterialPropertyBlock propertyBlock;
    private Bounds cachedBounds;
    private bool hasCachedBounds;
    private int baseColorId;
    private Color[] baseColors;
    private float currentAlpha = 1f;
    private bool occluding;

    public bool IsOccluding => occluding;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        if (propertyBlock == null)
        {
            propertyBlock = new MaterialPropertyBlock();
        }
        baseColorId = Shader.PropertyToID("_BaseColor");

        if (renderers == null || renderers.Length == 0)
        {
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        if (baseColors != null && baseColors.Length == renderers.Length)
        {
            return;
        }

        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            Material material = r.sharedMaterial;
            if (material != null && material.HasProperty(baseColorId))
            {
                baseColors[i] = material.GetColor(baseColorId);
            }
            else if (material != null && material.HasProperty("_Color"))
            {
                baseColors[i] = material.GetColor("_Color");
            }
            else
            {
                baseColors[i] = Color.white;
            }
        }
    }

    /// <summary>由 WallFadeManager 每帧调用。</summary>
    public void SetOccluding(bool value)
    {
        occluding = value;
    }

    /// <summary>编辑器构建脚本用：设置遮挡时的 alpha。房间盒子设 0 表示只显示三面墙。</summary>
    public void SetFadedAlpha(float alpha)
    {
        fadedAlpha = Mathf.Clamp01(alpha);
    }

    /// <summary>编辑器构建脚本用：始终不投射阴影。</summary>
    public void SetNeverCastShadows(bool value)
    {
        neverCastShadows = value;
    }

    /// <summary>编辑器构建脚本用：相机在上方并朝向物体时自动虚化。</summary>
    public void SetFadeWhenAbove(bool value)
    {
        fadeWhenAbove = value;
    }

    /// <summary>编辑器构建脚本用：只让指定 Renderer 参与淡出，护墙板等保持不透明。</summary>
    public void SetRenderers(Renderer[] value)
    {
        renderers = value;
    }

    /// <summary>编辑器构建脚本用：按相机在墙的哪一侧判断遮挡。</summary>
    public void SetupSide(Vector3 localInwardNormal)
    {
        useCameraSide = true;
        inwardNormal = localInwardNormal.sqrMagnitude > 0.0001f
            ? localInwardNormal.normalized
            : Vector3.forward;
    }

    /// <summary>兼容旧构建脚本，遮挡改由管理器统一判断。</summary>
    public void Setup(Vector3 _)
    {
    }

    /// <summary>兼容旧构建脚本。</summary>
    public void Setup(Vector3 _, Vector3 __)
    {
    }

    private void Update()
    {
        if (propertyBlock == null || baseColors == null)
        {
            EnsureInitialized();
        }

        if (renderers == null || renderers.Length == 0)
        {
            return;
        }

        bool occludingNow = occluding;

        if (fadeWhenAbove)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                if (!hasCachedBounds)
                {
                    bool has = false;
                    Bounds union = new Bounds();
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        Renderer r = renderers[i];
                        if (r == null) continue;
                        if (!has) { union = r.bounds; has = true; }
                        else union.Encapsulate(r.bounds);
                    }
                    if (has)
                    {
                        cachedBounds = union;
                        hasCachedBounds = true;
                    }
                }

                if (hasCachedBounds)
                {
                    Vector3 camPos = cam.transform.position;
                    Vector3 toCenter = cachedBounds.center - camPos;
                    bool above = camPos.y > cachedBounds.max.y + 0.02f;
                    bool looking = toCenter.sqrMagnitude > 0.001f &&
                        Vector3.Dot(cam.transform.forward, toCenter.normalized) > 0.05f;
                    if (above && looking)
                    {
                        occludingNow = true;
                    }
                }
            }
        }

        if (useCameraSide)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 worldNormal = transform.TransformDirection(inwardNormal);
                Vector3 toCamera = cam.transform.position - transform.position;
                occludingNow = Vector3.Dot(toCamera, worldNormal) < 0f;
            }
        }

        float targetAlpha = occludingNow ? fadedAlpha : 1f;
        currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, fadeSpeed * Time.deltaTime);

        bool faded = currentAlpha < 0.99f;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            Color color = baseColors[i];
            color.a = currentAlpha;

            r.GetPropertyBlock(propertyBlock);
            if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(baseColorId))
            {
                propertyBlock.SetColor(baseColorId, color);
            }
            else
            {
                propertyBlock.SetColor("_Color", color);
            }
            r.SetPropertyBlock(propertyBlock);

            if (neverCastShadows)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            else if (disableShadowsWhenFaded)
            {
                r.shadowCastingMode = faded ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
        }
    }
}
