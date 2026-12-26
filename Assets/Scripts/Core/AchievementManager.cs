using System;
using System.Collections.Generic;
using UnityEngine;

public enum CardBackStyle
{
    ClassicCrimson = 0, // 經典暗紅（預設解鎖，0%）
    SilverVeil = 1,     // 銀紋暗卡（需解鎖 >= 5 項，25%）
    InkArcana = 2,      // 染墨秘紋（需解鎖 >= 10 項，50%）
    RoyalDecree = 3     // 皇家敕令（需解鎖 >= 20 項，100%）
}

public readonly struct CardBackPalette
{
    public Color BaseColor { get; }
    public Color BorderColor { get; }
    public Color AccentColor { get; }
    public string EmblemText { get; }

    public CardBackPalette(Color baseColor, Color borderColor, Color accentColor, string emblemText)
    {
        BaseColor = baseColor;
        BorderColor = borderColor;
        AccentColor = accentColor;
        EmblemText = emblemText;
    }
}

public readonly struct AchievementDefinition
{
    public string Id { get; }
    public string Title { get; }
    public string Description { get; }
    public bool IsHidden { get; }

    public AchievementDefinition(string id, string title, string description, bool isHidden)
    {
        Id = id;
        Title = title;
        Description = description;
        IsHidden = isHidden;
    }
}

/// <summary>
/// 《開牌之前》20 項成就核心存取系統（15 公開 ＋ 5 隱藏，使用 PlayerPrefs，鍵名前綴 BTS_Ach_）。
/// 隱藏成就未解鎖前於 UI 顯示「？？？」與「隱藏成就：等待發掘」。
/// </summary>
public static class AchievementManager
{
    private const string KeyPrefix = "BTS_Ach_";
    private const string KeySelectedCardBack = "BTS_SelectedCardBack";

    public const string HiddenLockedTitle = "？？？";
    public const string HiddenLockedDescription = "隱藏成就：等待發掘";

    public static event Action<AchievementDefinition> OnAchievementUnlocked;
    public static event Action<CardBackStyle> OnCardBackChanged;
    public static event Action OnAchievementsStateChanged;

    private static readonly List<AchievementDefinition> Definitions = new List<AchievementDefinition>(20)
    {
        // 15 項公開成就
        new AchievementDefinition("clear_area1",     "破墨而出",   "首次擊敗第 10 步完全體「墨」，通關染墨前廳。", false),
        new AchievementDefinition("royal_quads",     "天選牌型",   "在開牌對決中打出「四條」或「同花順」並獲勝。", false),
        new AchievementDefinition("raise_finisher",  "豪賭收官",   "在「加注」狀態下打出致勝一擊，擊倒任一階段的「墨」。", false),
        new AchievementDefinition("one_hp_clutch",   "一息尚存",   "在自身命火僅剩 1 HP 的狀態下贏得一場戰鬥。", false),
        new AchievementDefinition("master_cheater",  "老千本色",   "單場戰鬥內使用至少 3 次道具並贏得該場對決。", false),
        new AchievementDefinition("full_hp_clear",   "滿火離席",   "在自身命火維持滿血的狀態下，擊敗第 10 步完全體「墨」通關。", false),
        new AchievementDefinition("heavy_hitter",    "一擊摧火",   "單手開牌對敵方造成 6 HP 以上傷害。", false),
        new AchievementDefinition("blind_gamble",    "盲目豪賭",   "在玩家手牌與公牌中仍有至少 2 張沾墨牌未擦拭時直接開牌並獲勝。", false),
        new AchievementDefinition("flawless_bout",   "滴墨不沾",   "單場戰鬥全程未損失任何命火並贏得勝利。", false),
        new AchievementDefinition("win_streak_3",    "連戰皆捷",   "單場戰鬥內連續 3 手開牌獲勝（中途未落敗、平手或棄牌）。", false),
        new AchievementDefinition("tactical_fold",   "留火待燃",   "單場戰鬥中曾「棄牌」止損，但最終仍贏得該場對決。", false),
        new AchievementDefinition("short_wheel",     "短牌捷徑",   "在開牌對決中以短牌專屬最小順子 A-6-7-8-9 獲勝。", false),
        new AchievementDefinition("slim_deck",       "極簡千術",   "將個人手牌堆精簡至 24 張以下並贏得一場戰鬥。", false),
        new AchievementDefinition("stamp_collector", "秘紋加身",   "單局內使個人手牌堆累積至少 8 張附帶烙印的牌。", false),
        new AchievementDefinition("high_roller_shop","黑市金主",   "在單次地點停留中，於同一設施連續花錢續用至少 2 次（合計使用 3 次以上）。", false),

        // 5 項隱藏成就
        new AchievementDefinition("keep_ink_cloth",    "殘墨不棄",   "攜帶「墨的擦拭布」一路未曾丟棄，並擊敗第 10 步完全體「墨」。", true),
        new AchievementDefinition("royal_flush",       "皇家敕令",   "在開牌對決中湊出同花色的 10、J、Q、K、A（皇家同花順）。", true),
        new AchievementDefinition("barehanded_ink",    "素手破墨",   "單場 Boss 戰完全不使用任何道具，正面擊敗任一階段的「墨」。", true),
        new AchievementDefinition("high_card_win",     "空手入白刃", "僅憑「高牌」在開牌對決中正面擊敗對手。", true),
        new AchievementDefinition("untouchable_clear", "燈火長明",   "整局從第 1 步到第 10 步全程未承受任何戰鬥扣血，通關染墨前廳。", true)
    };

    private static readonly Dictionary<string, AchievementDefinition> Lookup;

    static AchievementManager()
    {
        Lookup = new Dictionary<string, AchievementDefinition>(Definitions.Count);
        for (int i = 0; i < Definitions.Count; i++)
        {
            Lookup[Definitions[i].Id] = Definitions[i];
        }
    }

    public static int TotalCount => Definitions.Count;
    public static int GetTotalCount() => Definitions.Count;
    public static bool IsAllUnlocked() => GetUnlockedCount() >= GetTotalCount();

    public static int GetAchievementTier()
    {
        int count = GetUnlockedCount();
        if (count >= GetTotalCount()) return 3;
        if (count >= 10) return 2;
        if (count >= 5) return 1;
        return 0;
    }

    public static string GetTierTitle()
    {
        return GetAchievementTier() switch
        {
            3 => "莊家之上",
            2 => "改則老千",
            1 => "前廳常客",
            _ => "初入前廳"
        };
    }

    public static Color GetTierBorderColor()
    {
        return GetAchievementTier() switch
        {
            3 => new Color(0.961f, 0.824f, 0.463f, 1f), // #F5D276 高光皇家金
            2 => new Color(0.831f, 0.659f, 0.341f, 1f), // #D4A857 鎏金色
            1 => new Color(0.722f, 0.769f, 0.831f, 1f), // #B8C4D4 冷暗銀
            _ => new Color(0.46f, 0.52f, 0.64f, 0.78f)  // 原暗金灰
        };
    }

    public static int GetCardBackRequiredCount(CardBackStyle style)
    {
        return style switch
        {
            CardBackStyle.SilverVeil => 5,
            CardBackStyle.InkArcana => 10,
            CardBackStyle.RoyalDecree => 20,
            _ => 0
        };
    }

    public static string GetCardBackName(CardBackStyle style)
    {
        return style switch
        {
            CardBackStyle.SilverVeil => "銀紋暗卡",
            CardBackStyle.InkArcana => "染墨秘紋",
            CardBackStyle.RoyalDecree => "皇家敕令",
            _ => "經典暗紅"
        };
    }

    public static bool IsCardBackUnlocked(CardBackStyle style)
    {
        return GetUnlockedCount() >= GetCardBackRequiredCount(style);
    }

    public static CardBackStyle GetSelectedCardBack()
    {
        int raw = PlayerPrefs.GetInt(KeySelectedCardBack, (int)CardBackStyle.ClassicCrimson);
        CardBackStyle style = Enum.IsDefined(typeof(CardBackStyle), raw)
            ? (CardBackStyle)raw
            : CardBackStyle.ClassicCrimson;

        // 防呆：若存檔主題目前未解鎖，自動回退為經典暗紅
        if (!IsCardBackUnlocked(style))
        {
            return CardBackStyle.ClassicCrimson;
        }

        return style;
    }

    public static bool SetSelectedCardBack(CardBackStyle style)
    {
        if (!IsCardBackUnlocked(style))
        {
            return false;
        }

        PlayerPrefs.SetInt(KeySelectedCardBack, (int)style);
        PlayerPrefs.Save();
        OnCardBackChanged?.Invoke(style);
        return true;
    }

    public static void ResetSelectedCardBack()
    {
        PlayerPrefs.SetInt(KeySelectedCardBack, (int)CardBackStyle.ClassicCrimson);
        PlayerPrefs.Save();
        OnCardBackChanged?.Invoke(CardBackStyle.ClassicCrimson);
    }

    public static CardBackPalette GetCardBackVisualPalette(CardBackStyle style)
    {
        return style switch
        {
            CardBackStyle.SilverVeil => new CardBackPalette(
                baseColor: new Color(0.102f, 0.118f, 0.141f, 1f),   // #1A1E24 冷冽炭黑
                borderColor: new Color(0.722f, 0.769f, 0.831f, 1f), // #B8C4D4 冷銀細框
                accentColor: new Color(0.722f, 0.769f, 0.831f, 0.42f),
                emblemText: "◆"),

            CardBackStyle.InkArcana => new CardBackPalette(
                baseColor: new Color(0.078f, 0.055f, 0.102f, 1f),   // #140E1A 深墨黑
                borderColor: new Color(0.769f, 0.286f, 0.329f, 1f), // #C44954 暗紅金框
                accentColor: new Color(0.831f, 0.659f, 0.341f, 0.46f),
                emblemText: "墨"),

            CardBackStyle.RoyalDecree => new CardBackPalette(
                baseColor: new Color(0.051f, 0.043f, 0.059f, 1f),   // #0D0B0F 皇家純黑
                borderColor: new Color(0.961f, 0.824f, 0.463f, 1f), // #F5D276 皇家鎏金框
                accentColor: new Color(0.961f, 0.824f, 0.463f, 0.56f),
                emblemText: "敕"),

            _ => new CardBackPalette(
                baseColor: new Color(0.227f, 0.078f, 0.098f, 1f),   // #3A1419 深暗酒紅
                borderColor: new Color(0.549f, 0.427f, 0.275f, 1f), // #8C6D46 暗銅金框
                accentColor: new Color(0.549f, 0.427f, 0.275f, 0.30f),
                emblemText: string.Empty)
        };
    }

    /// <summary>
    /// 供開發測試與報告展示使用（含獨立打包執行期 F10 熱鍵）：
    /// 先靜默清空全部成就解鎖紀錄（不觸發連續 Toast 轟炸），再寫入前 targetCount 項成就；
    /// 若 targetCount == 0 或原牌背已不符解鎖條件，同步將牌背重置回經典暗紅，最後廣播 UI 刷新事件。
    /// </summary>
    public static void DebugSetUnlockedCountForDemo(int targetCount)
    {
        int clamped = Mathf.Clamp(targetCount, 0, Definitions.Count);

        for (int i = 0; i < Definitions.Count; i++)
        {
            if (i < clamped)
                PlayerPrefs.SetInt(KeyPrefix + Definitions[i].Id, 1);
            else
                PlayerPrefs.DeleteKey(KeyPrefix + Definitions[i].Id);
        }

        if (clamped == 0 || !IsCardBackUnlocked(GetSelectedCardBack()))
        {
            PlayerPrefs.SetInt(KeySelectedCardBack, (int)CardBackStyle.ClassicCrimson);
        }

        PlayerPrefs.Save();
        OnCardBackChanged?.Invoke(GetSelectedCardBack());
        OnAchievementsStateChanged?.Invoke();
    }

    /// <summary>
    /// Editor Debug 選單相容入口（委派至 DebugSetUnlockedCountForDemo）。
    /// </summary>
    public static void DebugSetUnlockedFirstN(int count)
    {
        DebugSetUnlockedCountForDemo(count);
    }

    public static int PublicCount
    {
        get
        {
            int c = 0;
            for (int i = 0; i < Definitions.Count; i++)
                if (!Definitions[i].IsHidden) c++;
            return c;
        }
    }

    public static int HiddenCount => TotalCount - PublicCount;

    public static IReadOnlyList<AchievementDefinition> GetAllDefinitions() => Definitions;

    public static bool IsUnlocked(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        return PlayerPrefs.GetInt(KeyPrefix + id, 0) == 1;
    }

    public static int GetUnlockedCount()
    {
        int count = 0;
        for (int i = 0; i < Definitions.Count; i++)
        {
            if (IsUnlocked(Definitions[i].Id)) count++;
        }
        return count;
    }

    /// <summary>
    /// 嘗試解鎖指定成就；若為首次解鎖則寫入 PlayerPrefs 並廣播事件供右上角 Toast 佇列顯示。
    /// </summary>
    public static bool Unlock(string id)
    {
        if (string.IsNullOrEmpty(id) || !Lookup.TryGetValue(id, out AchievementDefinition def))
        {
            return false;
        }

        if (IsUnlocked(id))
        {
            return false;
        }

        PlayerPrefs.SetInt(KeyPrefix + id, 1);
        PlayerPrefs.Save();
        Debug.Log($"[Achievement] 解鎖成就：【{def.Title}】（{def.Id}）— {def.Description}");
        AudioManager.Instance?.PlayBellChime();
        OnAchievementUnlocked?.Invoke(def);
        return true;
    }

    public static void ResetAll()
    {
        for (int i = 0; i < Definitions.Count; i++)
        {
            PlayerPrefs.DeleteKey(KeyPrefix + Definitions[i].Id);
        }
        PlayerPrefs.DeleteKey(KeySelectedCardBack);
        PlayerPrefs.Save();
        OnCardBackChanged?.Invoke(CardBackStyle.ClassicCrimson);
    }
}
