using System;

public enum Suit
{
    Clubs,    // 梅花 ♣
    Diamonds, // 方塊 ♦
    Hearts,   // 愛心 ♥
    Spades    // 黑桃 ♠
}

public enum Rank
{
    Two = 2, Three = 3, Four = 4, Five = 5, Six = 6,
    Seven = 7, Eight = 8, Nine = 9, Ten = 10,
    Jack = 11, Queen = 12, King = 13, Ace = 14
}

public enum CardEnchantment
{
    None = 0,
    BloodPact = 1, // 血契：開牌時手牌持有即回 1 HP、贏牌改回 2 HP（單手最多觸發 1 次；棄牌不觸發）
    Gilded = 2,    // 鍍金：開牌時手牌每張不論勝負 +2 金、贏牌改 +4 金（棄牌不觸發）
    Heavy = 3,     // 重擊：開牌且贏牌時手牌每張額外 +2 HP 傷害（累加於暴擊倍率後；棄牌不觸發）
    DarkEye = 4    // 暗眼：發牌或新抽入／換入手牌時立即翻開偷看對手 1 張未公開手牌（最多 2 張）
}

[Serializable]
public class Card
{
    public Suit Suit;
    public Rank Rank;
    public CardEnchantment enchantment;
    public bool isWildcard;
    public bool isCurseBlank;
    public bool isSealed;

    public Card(Suit suit, Rank rank, CardEnchantment enchantment = CardEnchantment.None)
    {
        Suit = suit;
        Rank = rank;
        this.enchantment = enchantment;
    }

    /// <summary>
    /// 深拷貝單張卡牌，確保單手內改動（換花色、調點數、臨時萬能牌、移牌夾交換）絕不污染永久牌庫。
    /// </summary>
    public Card Clone()
    {
        return new Card(Suit, Rank, enchantment)
        {
            isWildcard = isWildcard,
            isCurseBlank = isCurseBlank,
            isSealed = isSealed
        };
    }

    // 給 UI (TextMeshPro) 顯示點數用
    public string GetRankString()
    {
        if (isWildcard) return "★";
        if (isCurseBlank) return "✕";

        return Rank switch
        {
            Rank.Ace => "A",
            Rank.King => "K",
            Rank.Queen => "Q",
            Rank.Jack => "J",
            _ => ((int)Rank).ToString()
        };
    }

    // 給 UI 或 Debug 顯示花色用
    public string GetSuitSymbol()
    {
        if (isWildcard) return "鬼";
        if (isCurseBlank) return "廢";

        return Suit switch
        {
            Suit.Spades => "♠",
            Suit.Hearts => "♥",
            Suit.Diamonds => "♦",
            Suit.Clubs => "♣",
            _ => ""
        };
    }

    public bool IsRed => !isWildcard && !isCurseBlank && (Suit == Suit.Hearts || Suit == Suit.Diamonds);

    public static string GetEnchantmentShortName(CardEnchantment ench)
    {
        return ench switch
        {
            CardEnchantment.BloodPact => "血契",
            CardEnchantment.Gilded => "鍍金",
            CardEnchantment.Heavy => "重擊",
            CardEnchantment.DarkEye => "暗眼",
            _ => string.Empty
        };
    }

    public static string GetEnchantmentDescription(CardEnchantment ench)
    {
        return ench switch
        {
            CardEnchantment.BloodPact => "血契：開牌時手牌持有即回 1 HP、獲勝改回 2 HP（單手上限 1 次；棄牌不觸發）。",
            CardEnchantment.Gilded => "鍍金：開牌時手牌每張不論勝負 +2 金、獲勝改 +4 金（棄牌不觸發）。",
            CardEnchantment.Heavy => "重擊：開牌且獲勝時，手牌每張額外造成 +2 HP 傷害（倍率後另計；棄牌不觸發）。",
            CardEnchantment.DarkEye => "暗眼：發牌或透過道具新抽入／換入手牌時立即觸發，每張偷看對手 1 張未公開手牌（最多 2 張）。",
            _ => string.Empty
        };
    }

    public override string ToString()
    {
        if (isWildcard) return "★鬼牌";
        if (isCurseBlank) return "✕廢牌";
        string enchTag = enchantment != CardEnchantment.None ? $"[{GetEnchantmentShortName(enchantment)}]" : string.Empty;
        return $"{GetSuitSymbol()}{GetRankString()}{enchTag}";
    }
}