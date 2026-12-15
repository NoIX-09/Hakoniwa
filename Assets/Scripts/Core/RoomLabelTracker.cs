using UnityEngine;
using UnityEngine.UI;

/// <summary>房间区域：用于根据玩家位置更新房间名。用世界坐标的 XZ 范围。</summary>
[System.Serializable]
public class RoomZone
{
    public string displayName;
    public float xMin;
    public float xMax;
    public float zMin;
    public float zMax;
}

/// <summary>
/// 单场景箱庭里根据玩家位置显示当前区域名，不做场景切换。
/// </summary>
public class RoomLabelTracker : MonoBehaviour
{
    [Header("区域")]
    [SerializeField] private RoomZone[] zones;

    [Header("引用")]
    [SerializeField] private Text label;
    [SerializeField] private Transform player;

    private int currentIndex = -1;

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(RoomZone[] roomZones, Text roomLabel, Transform playerTransform)
    {
        zones = roomZones;
        label = roomLabel;
        player = playerTransform;
    }

    private void Update()
    {
        if (zones == null || player == null || label == null)
        {
            return;
        }

        Vector3 p = player.position;

        for (int i = 0; i < zones.Length; i++)
        {
            RoomZone zone = zones[i];
            if (p.x >= zone.xMin && p.x <= zone.xMax && p.z >= zone.zMin && p.z <= zone.zMax)
            {
                if (i != currentIndex)
                {
                    currentIndex = i;
                    label.text = zone.displayName;
                }
                return;
            }
        }
    }
}
