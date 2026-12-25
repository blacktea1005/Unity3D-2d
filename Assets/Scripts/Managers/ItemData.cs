using System;
using System.Collections.Generic;
using UnityEngine;

public enum ItemTier
{
    T1_Common = 0, // 4 金
    T2_Rare = 1,   // 6 金
    T3_Epic = 2,   // 8 金
    BossDrop = 3   // 3 金（不可上架商店）
}

public enum ItemType
{
    // T1 (4 金)
    SleeveCard,       // 袖中備牌
    UnderTableMirror, // 桌底鏡
    LoadedDie,        // 灌鉛骰
    WaxSeal,          // 封蠟印章（方案 B 降為 T1）

    // T2 (6 金)
    DealersBell,      // 莊家的鈴
    CardShifterClip,  // 移牌夾
    Scissors,         // 碎牌剪
    BloodChalk,       // 血粉筆（方案 B 升為 T2）

    // T3 (8 金)
    RubbingPaper,     // 拓印紙
    PhantomHand,      // 鬼手千術
    SoulPactChip,     // 噬魂籌碼
    JokerWildcard,    // 畸形鬼牌

    // Boss 專屬掉落
    InkCloth          // 墨的擦拭布（Boss「墨」掉落）
}

[Serializable]
public class ItemInstance
{
    public ItemType Type;
    public bool IsUpgraded;

    public ItemInstance(ItemType type, bool isUpgraded = false)
    {
        Type = type;
        IsUpgraded = isUpgraded;
    }

    public string GetDisplayName()
    {
        string baseName = ItemData.GetName(Type);
        return IsUpgraded ? $"{baseName}+" : baseName;
    }

    public string GetDescription()
    {
        return ItemData.GetDescription(Type, IsUpgraded);
    }

    public ItemTier GetTier()
    {
        return ItemData.GetTier(Type);
    }

    public int GetPrice()
    {
        return ItemData.GetPrice(Type);
    }

    public int GetSellPrice()
    {
        return Mathf.Max(1, ItemData.GetPrice(Type) / 2) + (IsUpgraded ? 2 : 0);
    }
}

public readonly struct ItemDefinition
{
    public ItemType Type { get; }
    public ItemTier Tier { get; }
    public string Name { get; }
    public string Description { get; }
    public string UpgradedDescription { get; }
    public int price { get; }
    public int ShopPrice => price;
    public bool IsCommonShopItem => Tier != ItemTier.BossDrop;

    public ItemDefinition(
        ItemType type,
        ItemTier tier,
        string name,
        string description,
        string upgradedDescription,
        int price)
    {
        Type = type;
        Tier = tier;
        Name = name;
        Description = description;
        UpgradedDescription = upgradedDescription;
        this.price = price;
    }
}

public class ItemData
{
    public ItemType Type { get; }
    public bool IsUpgraded { get; }
    public string DisplayName => IsUpgraded ? $"{GetName(Type)}+" : GetName(Type);
    public ItemTier Tier => GetTier(Type);

    public ItemData(ItemType type, bool isUpgraded = false)
    {
        Type = type;
        IsUpgraded = isUpgraded;
    }

    public static ItemData FromInstance(ItemInstance instance)
    {
        return instance != null ? new ItemData(instance.Type, instance.IsUpgraded) : null;
    }
    private static readonly Dictionary<ItemType, ItemDefinition> Database = new Dictionary<ItemType, ItemDefinition>
    {
        // ================= T1（4 金）=================
        {
            ItemType.SleeveCard,
            new ItemDefinition(
                ItemType.SleeveCard,
                ItemTier.T1_Common,
                "袖中備牌",
                "丟棄 1 張手牌，從專屬手牌庫抽 1 張新牌替換。",
                "【強化】丟棄 1 張手牌，連抽 2 張自動保留點數較高者（花色能湊同花優先）。",
                4)
        },
        {
            ItemType.UnderTableMirror,
            new ItemDefinition(
                ItemType.UnderTableMirror,
                ItemTier.T1_Common,
                "桌底鏡",
                "翻開偷看對手 1 張未公開的手牌（持續至本手結束）。",
                "【強化】一次偷看對手 2 張手牌，且本手玩家喊「加注」獲勝時額外造成 +1 HP 傷害。",
                4)
        },
        {
            ItemType.LoadedDie,
            new ItemDefinition(
                ItemType.LoadedDie,
                ItemTier.T1_Common,
                "灌鉛骰",
                "點選 1 張可見未鎖定牌，點數隨機 +1 或 -1（6 必 +1、A 必 -1）；觸發 +1 時額外獲得 2 金幣。",
                "【強化】自選點數 +1 或 -1（6～A），且必定獲得 2 金幣。",
                4)
        },
        {
            ItemType.WaxSeal,
            new ItemDefinition(
                ItemType.WaxSeal,
                ItemTier.T1_Common,
                "封蠟印章",
                "點選 1 張可見未鎖定公開牌蓋上封蠟，免疫敵方能力干擾且不受「莊家的鈴」重洗影響。",
                "【強化】單次可依序封蠟最多 2 張公開牌；本手以順子、同花或同花順獲勝且封蠟牌進入最強 5 張時額外 +1 傷。",
                4)
        },

        // ================= T2（6 金）=================
        {
            ItemType.DealersBell,
            new ItemDefinition(
                ItemType.DealersBell,
                ItemTier.T2_Rare,
                "莊家的鈴",
                "保留被追視鎖定與封蠟的公開牌，其餘從莊家牌堆重發並清除墨汁與臨時標記。",
                "【強化】重發公開牌時保底 2 張與自己任一手牌同花色的牌。",
                6)
        },
        {
            ItemType.CardShifterClip,
            new ItemDefinition(
                ItemType.CardShifterClip,
                ItemTier.T2_Rare,
                "移牌夾",
                "互換自己 1 張手牌與場上 1 張可見且未鎖定的公開牌（僅影響本手複本）。",
                "【強化】可指定沾墨牌（洗去墨汁後互換），且換回手上的該張牌點數 +1（上限 A）。",
                6)
        },
        {
            ItemType.Scissors,
            new ItemDefinition(
                ItemType.Scissors,
                ItemTier.T2_Rare,
                "碎牌剪",
                "丟棄場上 1 張可見且未鎖定的公開牌（公開牌最少保留 4 張）。",
                "【強化】可剪除沾墨牌，公開牌最少保留降至 3 張。",
                6)
        },
        {
            ItemType.BloodChalk,
            new ItemDefinition(
                ItemType.BloodChalk,
                ItemTier.T2_Rare,
                "血粉筆",
                "點選 1 張可見且未鎖定的牌（手牌或公開牌），指定修改為任意花色（點數不變）。",
                "【強化】可依序點選最多 2 張牌（可直接指定沾墨牌並清除墨汁），全部改為指定花色。",
                6)
        },

        // ================= T3（8 金）=================
        {
            ItemType.RubbingPaper,
            new ItemDefinition(
                ItemType.RubbingPaper,
                ItemTier.T3_Epic,
                "拓印紙",
                "複製來源牌（手牌或可見公開牌）覆蓋至未鎖定公開牌位（臨時牌，結算後消失）。",
                "【強化】可覆蓋沾墨牌位（清除墨汁），並將來源牌的乾淨複本永久加入你的專屬手牌庫。",
                8)
        },
        {
            ItemType.PhantomHand,
            new ItemDefinition(
                ItemType.PhantomHand,
                ItemTier.T3_Epic,
                "鬼手千術",
                "點選自己 1 張手牌，與對手 1 張手牌強制交換（若對手皆未公開則隨機挑 1 張交換）。",
                "【強化】先偷看對手全部 2 張手牌，再依序點選要搶走的對手手牌與要交出的自己手牌。",
                8)
        },
        {
            ItemType.SoulPactChip,
            new ItemDefinition(
                ItemType.SoulPactChip,
                ItemTier.T3_Epic,
                "噬魂籌碼",
                "立即消耗自身 1 HP（HP≤1 不可用），本手最終勝方傷害額外 +2 HP，並封鎖敵方開牌前能力（如偽相）。",
                "【強化】不再消耗自身 HP，直接令本手最終勝方傷害 +2 HP 並封鎖敵方開牌前能力。",
                8)
        },
        {
            ItemType.JokerWildcard,
            new ItemDefinition(
                ItemType.JokerWildcard,
                ItemTier.T3_Epic,
                "畸形鬼牌",
                "單手限用 1 次：點選自己 1 張手牌轉化為臨時萬能牌（結算消失，自動視為最強短牌）。",
                "【強化】轉化萬能牌同時從專屬牌庫看 2 選 1 替換另一張手牌（可保留原牌）；含萬能牌獲勝時回 1 HP。",
                8)
        },

        // ================= Boss 專屬掉落（3 金，不進商店）=================
        {
            ItemType.InkCloth,
            new ItemDefinition(
                ItemType.InkCloth,
                ItemTier.BossDrop,
                "墨的擦拭布",
                "【優先】擦除場上 1 張沾墨公開牌；【場上無墨汁時】將 1 張可見未鎖定牌點數 +1 或 -1（6～A）。",
                "【強化】一次擦除場上所有墨汁；場上無墨汁時改為調整點數最多 2 格（6～A）。",
                3)
        }
    };

    private static readonly ItemType[] T1Types =
    {
        ItemType.SleeveCard,
        ItemType.UnderTableMirror,
        ItemType.LoadedDie,
        ItemType.WaxSeal
    };

    private static readonly ItemType[] T2Types =
    {
        ItemType.DealersBell,
        ItemType.CardShifterClip,
        ItemType.Scissors,
        ItemType.BloodChalk
    };

    private static readonly ItemType[] T3Types =
    {
        ItemType.RubbingPaper,
        ItemType.PhantomHand,
        ItemType.SoulPactChip,
        ItemType.JokerWildcard
    };

    private static readonly ItemType[] CommonShopTypes =
    {
        ItemType.SleeveCard,
        ItemType.UnderTableMirror,
        ItemType.LoadedDie,
        ItemType.WaxSeal,
        ItemType.DealersBell,
        ItemType.CardShifterClip,
        ItemType.Scissors,
        ItemType.BloodChalk,
        ItemType.RubbingPaper,
        ItemType.PhantomHand,
        ItemType.SoulPactChip,
        ItemType.JokerWildcard
    };

    public static ItemDefinition GetDefinition(ItemType type)
    {
        return Database.TryGetValue(type, out ItemDefinition def)
            ? def
            : new ItemDefinition(type, ItemTier.T1_Common, type.ToString(), string.Empty, string.Empty, 4);
    }

    public static string GetName(ItemType type) => GetDefinition(type).Name;

    public static ItemTier GetTier(ItemType type) => GetDefinition(type).Tier;

    public static string GetTierLabel(ItemTier tier)
    {
        return tier switch
        {
            ItemTier.T1_Common => "T1 普通",
            ItemTier.T2_Rare => "T2 稀有",
            ItemTier.T3_Epic => "T3 史詩",
            ItemTier.BossDrop => "Boss 專屬掉落",
            _ => tier.ToString()
        };
    }

    public static string GetDescription(ItemType type, bool isUpgraded = false)
    {
        ItemDefinition def = GetDefinition(type);
        return isUpgraded ? def.UpgradedDescription : def.Description;
    }

    public static int GetPrice(ItemType type) => GetDefinition(type).price;

    public static List<ItemType> GetCommonShopItemTypes()
    {
        return new List<ItemType>(CommonShopTypes);
    }

    public static List<ItemType> GetItemsByTier(ItemTier tier)
    {
        return tier switch
        {
            ItemTier.T1_Common => new List<ItemType>(T1Types),
            ItemTier.T2_Rare => new List<ItemType>(T2Types),
            ItemTier.T3_Epic => new List<ItemType>(T3Types),
            ItemTier.BossDrop => new List<ItemType> { ItemType.InkCloth },
            _ => new List<ItemType>(CommonShopTypes)
        };
    }

    public static ItemType GetRandomItemByTier(ItemTier tier, HashSet<ItemType> exclude = null)
    {
        List<ItemType> pool = GetItemsByTier(tier);
        if (exclude != null && exclude.Count > 0)
        {
            pool.RemoveAll(t => exclude.Contains(t));
        }

        if (pool.Count == 0)
        {
            pool = GetItemsByTier(tier);
        }

        return pool[UnityEngine.Random.Range(0, pool.Count)];
    }

    /// <summary>
    /// 取得目前所有已註冊的道具定義，依 T1 → T2 → T3 → Boss 專屬掉落 排序（供道具圖鑑自動同步）。
    /// </summary>
    public static List<ItemDefinition> GetAllDefinitions()
    {
        List<ItemDefinition> list = new List<ItemDefinition>(Database.Values);
        list.Sort((a, b) => a.Tier.CompareTo(b.Tier));
        return list;
    }

    public static ItemType GetRandomCommonItem()
    {
        int index = UnityEngine.Random.Range(0, CommonShopTypes.Length);
        return CommonShopTypes[index];
    }
}
