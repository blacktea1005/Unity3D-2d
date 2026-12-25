using System;
using System.Collections.Generic;
using System.Linq;

public enum HandRank
{
    HighCard = 0,       // 高牌
    OnePair = 1,        // 一對
    TwoPair = 2,        // 兩對
    ThreeOfAKind = 3,   // 三條
    Straight = 4,       // 順子
    FullHouse = 5,      // 葫蘆（正統短牌：同花 ＞ 葫蘆）
    Flush = 6,          // 同花（正統短牌：同花 ＞ 葫蘆）
    FourOfAKind = 7,    // 四條
    StraightFlush = 8,  // 同花順
    RoyalFlush = 9      // 皇家同花順
}

public class HandResult : IComparable<HandResult>
{
    public HandRank Rank { get; }
    public List<int> TieBreakers { get; }
    public List<Card> bestFiveCards { get; }

    public HandResult(HandRank rank, List<int> tieBreakers, List<Card> bestFiveCards = null)
    {
        Rank = rank;
        TieBreakers = tieBreakers;
        this.bestFiveCards = bestFiveCards != null ? new List<Card>(bestFiveCards) : new List<Card>();
    }

    public string GetRankNameTW()
    {
        return Rank switch
        {
            HandRank.RoyalFlush => "皇家同花順",
            HandRank.StraightFlush => "同花順",
            HandRank.FourOfAKind => "四條",
            HandRank.FullHouse => "葫蘆",
            HandRank.Flush => "同花",
            HandRank.Straight => "順子",
            HandRank.ThreeOfAKind => "三條",
            HandRank.TwoPair => "兩對",
            HandRank.OnePair => "一對",
            _ => "高牌"
        };
    }

    public int CompareTo(HandResult other)
    {
        if (Rank != other.Rank)
            return Rank.CompareTo(other.Rank);

        int count = Math.Min(TieBreakers.Count, other.TieBreakers.Count);
        for (int i = 0; i < count; i++)
        {
            if (TieBreakers[i] != other.TieBreakers[i])
                return TieBreakers[i].CompareTo(other.TieBreakers[i]);
        }

        return 0;
    }
}

public static class HandEvaluator
{
    /// <summary>
    /// 德州撲克專用：從「手牌 + 公牌」（5～7張，自動忽略 isCurseBlank 廢牌）找出最強的 5 張牌型，
    /// 並在結果中記錄 bestFiveCards（含萬能牌本身）供烙印與封蠟精準判定。
    /// </summary>
    public static HandResult EvaluateHoldEm(List<Card> holeCards, List<Card> communityCards)
    {
        List<Card> allCards = new List<Card>((holeCards?.Count ?? 0) + (communityCards?.Count ?? 0));
        if (holeCards != null)
        {
            for (int i = 0; i < holeCards.Count; i++)
            {
                if (holeCards[i] != null && !holeCards[i].isCurseBlank)
                {
                    allCards.Add(holeCards[i]);
                }
            }
        }

        if (communityCards != null)
        {
            for (int i = 0; i < communityCards.Count; i++)
            {
                if (communityCards[i] != null && !communityCards[i].isCurseBlank)
                {
                    allCards.Add(communityCards[i]);
                }
            }
        }

        if (allCards.Count < 5)
        {
            List<int> fallbackRanks = allCards
                .Select(c => c.isWildcard ? (int)Rank.Ace : (int)c.Rank)
                .OrderByDescending(r => r)
                .ToList();
            return new HandResult(HandRank.HighCard, fallbackRanks, allCards);
        }

        HandResult bestResult = null;
        int bestSpecialCount = -1;
        int n = allCards.Count;

        for (int a = 0; a < n - 4; a++)
        for (int b = a + 1; b < n - 3; b++)
        for (int c = b + 1; c < n - 2; c++)
        for (int d = c + 1; d < n - 1; d++)
        for (int e = d + 1; e < n; e++)
        {
            List<Card> combo = new List<Card>(5)
            {
                allCards[a], allCards[b], allCards[c], allCards[d], allCards[e]
            };

            HandResult current = Evaluate(combo);
            int cmp = bestResult == null ? 1 : current.CompareTo(bestResult);
            int specialCount = CountSpecialCards(combo);

            if (cmp > 0 || (cmp == 0 && specialCount > bestSpecialCount))
            {
                bestResult = current;
                bestSpecialCount = specialCount;
            }
        }

        return bestResult;
    }

    private static int CountSpecialCards(List<Card> cards)
    {
        int count = 0;
        for (int i = 0; i < cards.Count; i++)
        {
            Card c = cards[i];
            if (c.enchantment != CardEnchantment.None || c.isSealed || c.isWildcard)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>
    /// 正統 36 張短牌（6～A）基礎 5 張牌型判定：
    /// - 支援單手最多 1 張臨時萬能牌（isWildcard == true）：遍歷短牌全 36 種組合取最高牌型，並把萬能牌本身保留於 bestFiveCards
    /// - 最小順子為 A-6-7-8-9（最大牌計為 9，小於 6-7-8-9-10），最大順子為 10-J-Q-K-A
    /// - 短牌大小：同花順 ＞ 四條 ＞ 同花 ＞ 葫蘆 ＞ 順子 ＞ 三條 ＞ 兩對 ＞ 一對 ＞ 高牌
    /// - 同點數最多算四條（5 張同點數補 0 踢腳牌，確保 6～7 張選 5 時優先取異點踢腳）
    /// </summary>
    public static HandResult Evaluate(List<Card> hand)
    {
        if (hand == null || hand.Count != 5)
            throw new ArgumentException("手牌必須剛好是 5 張牌。");

        int wildIndex = -1;
        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i] != null && hand[i].isWildcard)
            {
                wildIndex = i;
                break;
            }
        }

        if (wildIndex >= 0)
        {
            HandResult bestWild = null;
            List<Card> substituted = new List<Card>(hand);

            foreach (Suit suit in Enum.GetValues(typeof(Suit)))
            {
                for (int r = (int)Rank.Six; r <= (int)Rank.Ace; r++)
                {
                    substituted[wildIndex] = new Card(suit, (Rank)r);
                    HandResult candidate = EvaluateConcreteFive(substituted, hand);
                    if (bestWild == null || candidate.CompareTo(bestWild) > 0)
                    {
                        bestWild = candidate;
                    }
                }
            }

            return bestWild;
        }

        return EvaluateConcreteFive(hand, hand);
    }

    private static HandResult EvaluateConcreteFive(List<Card> evalCards, List<Card> originalFiveCards)
    {
        List<int> ranksDesc = evalCards
            .Select(c => (int)c.Rank)
            .OrderByDescending(r => r)
            .ToList();

        bool isFlush = evalCards.All(c => c.Suit == evalCards[0].Suit);

        bool isStraight = false;
        int straightHigh = 0;

        bool allDistinct = ranksDesc.Distinct().Count() == 5;
        if (allDistinct)
        {
            if (ranksDesc[0] - ranksDesc[4] == 4)
            {
                isStraight = true;
                straightHigh = ranksDesc[0];
            }
            else if (ranksDesc[0] == 14 && ranksDesc[1] == 9 &&
                     ranksDesc[2] == 8 && ranksDesc[3] == 7 && ranksDesc[4] == 6)
            {
                // 正統短牌最小順子：A-6-7-8-9（最大牌計為 9）
                isStraight = true;
                straightHigh = 9;
            }
        }

        var groups = ranksDesc
            .GroupBy(r => r)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Key)
            .ToList();

        List<int> groupKeys = groups.Select(g => g.Key).ToList();

        if (isStraight && isFlush)
        {
            HandRank rank = (straightHigh == 14) ? HandRank.RoyalFlush : HandRank.StraightFlush;
            return new HandResult(rank, new List<int> { straightHigh }, originalFiveCards);
        }

        if (groups[0].Count() >= 4)
        {
            // 若 5 張皆同點數（如多次拓印），補 0 作為踢腳牌，確保 6～7 張取最強 5 張時會優先選配異點數踢腳牌的四條
            List<int> fourOfAKindTieBreakers = groups.Count >= 2
                ? groupKeys
                : new List<int> { groups[0].Key, 0 };
            return new HandResult(HandRank.FourOfAKind, fourOfAKindTieBreakers, originalFiveCards);
        }

        if (isFlush)
            return new HandResult(HandRank.Flush, ranksDesc, originalFiveCards);

        if (groups[0].Count() == 3 && groups[1].Count() == 2)
            return new HandResult(HandRank.FullHouse, groupKeys, originalFiveCards);

        if (isStraight)
            return new HandResult(HandRank.Straight, new List<int> { straightHigh }, originalFiveCards);

        if (groups[0].Count() == 3)
            return new HandResult(HandRank.ThreeOfAKind, groupKeys, originalFiveCards);

        if (groups[0].Count() == 2 && groups[1].Count() == 2)
            return new HandResult(HandRank.TwoPair, groupKeys, originalFiveCards);

        if (groups[0].Count() == 2)
            return new HandResult(HandRank.OnePair, groupKeys, originalFiveCards);

        return new HandResult(HandRank.HighCard, ranksDesc, originalFiveCards);
    }

    /// <summary>
    /// 判定是否為皇家同花順（同花色且點數嚴格為 10-J-Q-K-A，明確排除 A-6-7-8-9 同花順）。
    /// </summary>
    public static bool IsRoyalFlush(HandResult result)
    {
        if (result == null) return false;
        if (result.Rank == HandRank.RoyalFlush) return true;

        return result.Rank == HandRank.StraightFlush &&
               result.TieBreakers != null &&
               result.TieBreakers.Count > 0 &&
               result.TieBreakers[0] == (int)Rank.Ace;
    }

    /// <summary>
    /// 判定是否為短牌專屬最小順子 A-6-7-8-9（牌型為順子或同花順，且最高牌計為 9，無 10 以上牌面）。
    /// </summary>
    public static bool IsShortDeckWheel(HandResult result)
    {
        if (result == null) return false;
        if (result.Rank != HandRank.Straight && result.Rank != HandRank.StraightFlush) return false;

        return result.TieBreakers != null &&
               result.TieBreakers.Count > 0 &&
               result.TieBreakers[0] == (int)Rank.Nine;
    }
}
