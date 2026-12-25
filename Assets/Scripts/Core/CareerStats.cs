using UnityEngine;

/// <summary>
/// 輕量跨局生涯戰績存取模組（使用 PlayerPrefs，統一前綴 BTS_Career_）。
/// 紀錄總場次、通關數、最高步數、單手最高傷害與歷史最強成牌。
/// </summary>
public static class CareerStats
{
    private const string KeyTotalRuns = "BTS_Career_TotalRuns";
    private const string KeyTotalClears = "BTS_Career_TotalClears";
    private const string KeyBestStepReached = "BTS_Career_BestStepReached";
    private const string KeyMaxSingleHandDamage = "BTS_Career_MaxSingleHandDamage";
    private const string KeyBestHandRankValue = "BTS_Career_BestHandRankValue";

    public static int TotalRuns => PlayerPrefs.GetInt(KeyTotalRuns, 0);
    public static int TotalClears => PlayerPrefs.GetInt(KeyTotalClears, 0);
    public static int BestStepReached => PlayerPrefs.GetInt(KeyBestStepReached, 0);
    public static int MaxSingleHandDamage => PlayerPrefs.GetInt(KeyMaxSingleHandDamage, 0);
    public static int BestHandRankValue => PlayerPrefs.GetInt(KeyBestHandRankValue, -1);

    public static void RecordRunStart()
    {
        PlayerPrefs.SetInt(KeyTotalRuns, TotalRuns + 1);
        PlayerPrefs.Save();
    }

    public static void RecordClear()
    {
        PlayerPrefs.SetInt(KeyTotalClears, TotalClears + 1);
        PlayerPrefs.SetInt(KeyBestStepReached, Mathf.Max(BestStepReached, 10));
        PlayerPrefs.Save();
    }

    public static void RecordStepReached(int step)
    {
        int clamped = Mathf.Clamp(step, 1, 10);
        if (clamped > BestStepReached)
        {
            PlayerPrefs.SetInt(KeyBestStepReached, clamped);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// 紀錄玩家對敵方造成的單手傷害；若刷新歷史最高紀錄回傳 true。
    /// </summary>
    public static bool RecordSingleHandDamage(int damage)
    {
        if (damage <= 0)
        {
            return false;
        }

        if (damage > MaxSingleHandDamage)
        {
            PlayerPrefs.SetInt(KeyMaxSingleHandDamage, damage);
            PlayerPrefs.Save();
            return true;
        }

        return false;
    }

    /// <summary>
    /// 紀錄玩家於開牌結算達成的最高牌型（對應短牌順序：高牌 &lt; 一對 &lt; 兩對 &lt; 三條 &lt; 順子 &lt; 葫蘆 &lt; 同花 &lt; 四條 &lt; 同花順 &lt; 皇家同花順）。
    /// </summary>
    public static bool RecordBestHandRank(HandRank rank)
    {
        int val = (int)rank;
        if (val > BestHandRankValue)
        {
            PlayerPrefs.SetInt(KeyBestHandRankValue, val);
            PlayerPrefs.Save();
            return true;
        }

        return false;
    }

    public static string GetHandRankNameTW(int rankValue)
    {
        if (rankValue < 0)
        {
            return "—";
        }

        return (HandRank)rankValue switch
        {
            HandRank.RoyalFlush => "皇家同花順",
            HandRank.StraightFlush => "同花順",
            HandRank.FourOfAKind => "四條",
            HandRank.Flush => "同花",
            HandRank.FullHouse => "葫蘆",
            HandRank.Straight => "順子",
            HandRank.ThreeOfAKind => "三條",
            HandRank.TwoPair => "兩對",
            HandRank.OnePair => "一對",
            HandRank.HighCard => "高牌",
            _ => "—"
        };
    }

    public static string GetBestHandRankNameTW()
    {
        return GetHandRankNameTW(BestHandRankValue);
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(KeyTotalRuns);
        PlayerPrefs.DeleteKey(KeyTotalClears);
        PlayerPrefs.DeleteKey(KeyBestStepReached);
        PlayerPrefs.DeleteKey(KeyMaxSingleHandDamage);
        PlayerPrefs.DeleteKey(KeyBestHandRankValue);
        PlayerPrefs.Save();
    }
}
