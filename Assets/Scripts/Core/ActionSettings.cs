using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 动作/触发点配置，存 PlayerPrefs，用户可以在动作面板里自己改。
/// </summary>
public static class ActionSettings
{
    public static readonly string[] ActionKeys =
    {
        "Wave", "Sit", "Dance", "Game", "Drink", "Eat", "Sing"
    };

    public static readonly string[] ActionLabels =
    {
        "挥手", "坐下", "跳舞", "游戏", "喝水", "吃东西", "唱歌"
    };

    public static readonly string[] RandomKeys =
    {
        "Wave", "Dance", "Game", "Drink", "Eat", "Sing"
    };

    public static readonly string[] TriggerIds =
    {
        "cushion_cloud", "cushion_bowl", "turntable", "tv", "lamp"
    };

    public static readonly string[] TriggerLabels =
    {
        "云朵坐垫", "碗形坐垫", "唱片机", "电视", "落地灯"
    };

    private const string TriggerPrefix = "Hakoniwa.Action.Trigger.";
    private const string RandomPrefix = "Hakoniwa.Action.Random.";

    public static string DefaultTriggerAction(string triggerId)
    {
        switch (triggerId)
        {
            case "cushion_cloud":
            case "cushion_bowl":
                return "Sit";
            case "turntable":
                return "Dance";
            case "tv":
                return "Sing";
            case "lamp":
                return "Wave";
            default:
                return string.Empty;
        }
    }

    public static string GetTriggerAction(string triggerId, string fallback)
    {
        string defaultValue = string.IsNullOrEmpty(fallback)
            ? DefaultTriggerAction(triggerId)
            : fallback;
        return PlayerPrefs.GetString(TriggerPrefix + triggerId, defaultValue);
    }

    public static void SetTriggerAction(string triggerId, string actionKey)
    {
        PlayerPrefs.SetString(TriggerPrefix + triggerId, actionKey ?? string.Empty);
        PlayerPrefs.Save();
    }

    public static bool IsRandomEnabled(string actionKey, bool fallback = false)
    {
        bool defaultValue = fallback || actionKey == "Wave" || actionKey == "Drink"
                            || actionKey == "Eat" || actionKey == "Sing";
        return PlayerPrefs.GetInt(RandomPrefix + actionKey, defaultValue ? 1 : 0) != 0;
    }

    public static void SetRandomEnabled(string actionKey, bool enabled)
    {
        PlayerPrefs.SetInt(RandomPrefix + actionKey, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static List<string> GetRandomPool()
    {
        List<string> pool = new List<string>();

        foreach (string key in ActionKeys)
        {
            if (key != "Sit" && IsRandomEnabled(key))
            {
                pool.Add(key);
            }
        }

        return pool;
    }

    public static int IndexOfAction(string actionKey)
    {
        for (int i = 0; i < ActionKeys.Length; i++)
        {
            if (ActionKeys[i] == actionKey)
            {
                return i;
            }
        }

        return -1;
    }

    public static string ActionLabel(string actionKey)
    {
        int index = IndexOfAction(actionKey);
        return index >= 0 ? ActionLabels[index] : "无";
    }
}
