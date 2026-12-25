using System;
using System.Collections.Generic;
using UnityEngine;

public enum EnemyCategory
{
    Mob = 0,
    Elite = 1,
    Boss = 2
}

/// <summary>
/// 敵人／Boss 戰鬥設定資料（支援普通賭徒 Mob、菁英 Elite、區域 Boss 與 Boss 登場過場台詞）。
/// </summary>
[Serializable]
public class EnemyProfile
{
    public const string DefaultArea1Id = "area1_ink_foyer";

    public string areaId = DefaultArea1Id;
    public string enemyId;
    public string displayName;
    public EnemyCategory category;
    public int maxHP = 6;
    public int goldReward = 8;

    [Header("Ink / Boss Abilities")]
    public bool hasInkErosion;
    public int inkErosionCount;
    public bool hasTrackingGaze;
    public bool hasFalseVisage;

    [Header("Passives & Drops")]
    public bool immuneToHighCardAndOnePair;
    public bool dropStoryInkClothOnFirstLoss;
    public bool dropRandomHighTierItemOnWin;
    public bool isFinalAreaBoss;

    [Header("Boss Subtitle Intro (3D-Ready, No 2D Portrait)")]
    public string introSubtitle;
    public Color introAccentColor = new Color(0.28f, 0.42f, 0.48f, 1f);
    public string[] introLines;
    public string[] repeatIntroLines;

    public bool HasIntroDialogue =>
        (introLines != null && introLines.Length > 0) ||
        (repeatIntroLines != null && repeatIntroLines.Length > 0);

    public string GetAbilitySummary()
    {
        List<string> parts = new List<string>();
        if (hasInkErosion && inkErosionCount > 0)
            parts.Add($"【墨蝕】發牌蓋住 {inkErosionCount} 張公牌");
        if (hasTrackingGaze)
            parts.Add("【追視】鎖定 1 張可見公牌");
        if (hasFalseVisage)
            parts.Add("【偽相】開牌前替換沾墨牌");
        if (immuneToHighCardAndOnePair)
            parts.Add("【被動】無視高牌與一對傷害（須兩對以上）");

        return parts.Count > 0
            ? $"{displayName} 能力：{string.Join(" ＋ ", parts)}"
            : $"{displayName}：無特殊牌桌干擾。";
    }

    /// <summary>
    /// 若已序列化的 Boss Profile 尚未填入過場文案，補齊對應階段的預設繁體中文定稿文案。
    /// </summary>
    public static void PopulateDefaultBossIntroIfEmpty(EnemyProfile profile, int encounter)
    {
        if (profile == null) return;

        EnemyProfile template = CreateInkBossEncounter(encounter);
        if (string.IsNullOrEmpty(profile.areaId))
            profile.areaId = template.areaId;
        if (string.IsNullOrEmpty(profile.introSubtitle))
            profile.introSubtitle = template.introSubtitle;
        if (profile.introAccentColor.a <= 0.01f)
            profile.introAccentColor = template.introAccentColor;
        if (profile.introLines == null || profile.introLines.Length == 0)
            profile.introLines = template.introLines;
        if (profile.repeatIntroLines == null || profile.repeatIntroLines.Length == 0)
            profile.repeatIntroLines = template.repeatIntroLines;
    }

    public static EnemyProfile CreateInkedApprentice() => new EnemyProfile
    {
        areaId = DefaultArea1Id,
        enemyId = "mob_inked_apprentice",
        displayName = "沾墨學徒",
        category = EnemyCategory.Mob,
        maxHP = 4,
        goldReward = 6,
        hasInkErosion = true,
        inkErosionCount = 1,
        hasTrackingGaze = false,
        hasFalseVisage = false,
        immuneToHighCardAndOnePair = false,
        dropStoryInkClothOnFirstLoss = false,
        dropRandomHighTierItemOnWin = false,
        isFinalAreaBoss = false
    };

    public static EnemyProfile CreateInkEyeOverseer() => new EnemyProfile
    {
        areaId = DefaultArea1Id,
        enemyId = "elite_inkeye_overseer",
        displayName = "墨眼監場",
        category = EnemyCategory.Elite,
        maxHP = 6,
        goldReward = 10,
        hasInkErosion = false,
        inkErosionCount = 0,
        hasTrackingGaze = true,
        hasFalseVisage = false,
        immuneToHighCardAndOnePair = true,
        dropStoryInkClothOnFirstLoss = false,
        dropRandomHighTierItemOnWin = true,
        isFinalAreaBoss = false
    };

    public static EnemyProfile CreateInkBossEncounter(int encounter)
    {
        return encounter switch
        {
            1 => new EnemyProfile
            {
                areaId = DefaultArea1Id,
                enemyId = "boss_ink_1",
                displayName = "墨（第 1 次相遇）",
                category = EnemyCategory.Boss,
                maxHP = 6,
                goldReward = 8,
                hasInkErosion = true,
                inkErosionCount = 2,
                hasTrackingGaze = false,
                hasFalseVisage = false,
                immuneToHighCardAndOnePair = false,
                dropStoryInkClothOnFirstLoss = true,
                dropRandomHighTierItemOnWin = false,
                isFinalAreaBoss = false,
                introSubtitle = "染墨前廳・莊家｜第一階段：墨蝕",
                introAccentColor = new Color(0.28f, 0.42f, 0.48f, 1f),
                introLines = new[]
                {
                    "坐吧。這張桌不發 2 到 5，也不講規矩。",
                    "你有 {playerHP} 條命，我有 {bossHP} 條——有什麼想動的手腳，就在開牌以前動完。",
                    "翻牌之前，別讓我看到你在發抖。"
                },
                repeatIntroLines = new[]
                {
                    "又上桌了？你有 {playerHP} 條命，我有 {bossHP} 條——老規矩，開牌前動手腳。"
                }
            },
            2 => new EnemyProfile
            {
                areaId = DefaultArea1Id,
                enemyId = "boss_ink_2",
                displayName = "墨（第 2 次相遇）",
                category = EnemyCategory.Boss,
                maxHP = 8,
                goldReward = 10,
                hasInkErosion = true,
                inkErosionCount = 2,
                hasTrackingGaze = true,
                hasFalseVisage = false,
                immuneToHighCardAndOnePair = false,
                dropStoryInkClothOnFirstLoss = false,
                dropRandomHighTierItemOnWin = false,
                isFinalAreaBoss = false,
                introSubtitle = "染墨前廳・莊家｜第二階段：追視",
                introAccentColor = new Color(0.46f, 0.30f, 0.62f, 1f),
                introLines = new[]
                {
                    "帶著我的擦拭布活到這裡……看來你手腳挺俐落。",
                    "這回我會盯死桌上的牌。敢在我眼皮底下動哪張，我就鎖死哪張。",
                    "{playerHP} 對 {bossHP}，別把命火燒得太快。"
                },
                repeatIntroLines = new[]
                {
                    "擦拭布用得還順手嗎？這回我會盯死牌面，別在我眼皮底下露餡。"
                }
            },
            _ => new EnemyProfile
            {
                areaId = DefaultArea1Id,
                enemyId = "boss_ink_3",
                displayName = "墨（第 3 次相遇）",
                category = EnemyCategory.Boss,
                maxHP = 10,
                goldReward = 12,
                hasInkErosion = true,
                inkErosionCount = 2,
                hasTrackingGaze = true,
                hasFalseVisage = true,
                immuneToHighCardAndOnePair = false,
                dropStoryInkClothOnFirstLoss = false,
                dropRandomHighTierItemOnWin = false,
                isFinalAreaBoss = true,
                introSubtitle = "染墨前廳・終局莊家｜完全體：偽相",
                introAccentColor = new Color(0.68f, 0.20f, 0.28f, 1f),
                introLines = new[]
                {
                    "終於走到最後一張桌了。前面的小把戲，就當是熱身吧。",
                    "記住了——這裡會出老千的，可不只你一個。開牌之前，沾了墨的牌隨時會變成我想要的樣子。",
                    "押上你剩下的 {playerHP} 條命，讓我看看你藏了什麼底牌。"
                },
                repeatIntroLines = new[]
                {
                    "最後一局，會出老千的可不只你一個。押上剩下的 {playerHP} 條命吧。"
                }
            }
        };
    }
}
