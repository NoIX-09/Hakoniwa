using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 运行时给所有 uGUI Text 换成系统中文字体，避免依赖外部字体文件。
/// macOS 用苹方，Windows 用微软雅黑，Linux 用 Noto。
/// </summary>
public class UIFontBinder : MonoBehaviour
{
    [Header("系统字体")]
    [Tooltip("按顺序尝试，找到哪个用哪个。")]
    [SerializeField] private string[] fontNames =
    {
        "PingFang SC",
        "Hiragino Sans GB",
        "Microsoft YaHei",
        "Noto Sans CJK SC",
        "Source Han Sans SC",
        "SimHei",
        "Arial Unicode MS"
    };

    [Header("字号")]
    [Tooltip("创建动态字体时的默认字号，Text 自己的 fontSize 仍然生效。")]
    [SerializeField] private int defaultFontSize = 24;

    private void Start()
    {
        Font font = Font.CreateDynamicFontFromOSFont(fontNames, defaultFontSize);
        if (font == null)
        {
            return;
        }

        Text[] texts = FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] == null)
            {
                continue;
            }

            // 图标字体（Material Icons）不能被系统中文字体替换。
            if (texts[i].GetComponent<IconGlyph>() != null)
            {
                continue;
            }

            texts[i].font = font;
        }
    }
}
