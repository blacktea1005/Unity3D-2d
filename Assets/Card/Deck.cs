using System.Collections.Generic;
using UnityEngine;

public class Deck
{
    private readonly List<Card> cards = new List<Card>();

    public int RemainingCount => cards.Count;

    public Deck()
    {
        ResetAndShuffle();
    }

    public const Rank MinShortDeckRank = Rank.Six;

    /// <summary>
    /// 重建 36 張正統短牌（僅保留 6～A，移除 2～5）並洗牌（每手開始時呼叫）
    /// </summary>
    public void ResetAndShuffle()
    {
        cards.Clear();
        foreach (Suit suit in System.Enum.GetValues(typeof(Suit)))
        {
            foreach (Rank rank in System.Enum.GetValues(typeof(Rank)))
            {
                if (rank < MinShortDeckRank)
                {
                    continue;
                }

                cards.Add(new Card(suit, rank));
            }
        }
        Shuffle();
    }

    /// <summary>
    /// 重洗所有「非場上」的短牌（6～A，排除目前手牌與保留中的公開牌），避免牌堆不足時抽出重複場上牌。
    /// </summary>
    public void RebuildExcluding(IEnumerable<Card> excludedCards)
    {
        HashSet<(Suit, Rank)> excluded = new HashSet<(Suit, Rank)>();
        if (excludedCards != null)
        {
            foreach (Card c in excludedCards)
            {
                if (c != null)
                {
                    excluded.Add((c.Suit, c.Rank));
                }
            }
        }

        cards.Clear();
        foreach (Suit suit in System.Enum.GetValues(typeof(Suit)))
        {
            foreach (Rank rank in System.Enum.GetValues(typeof(Rank)))
            {
                if (rank < MinShortDeckRank)
                {
                    continue;
                }

                if (!excluded.Contains((suit, rank)))
                {
                    cards.Add(new Card(suit, rank));
                }
            }
        }

        Shuffle();
    }

    public void Shuffle()
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }

    /// <summary>
    /// 從來源牌庫（例如玩家永久專屬牌庫 masterPlayerDeck）深拷貝所有牌並洗牌，確保單手操作絕不污染永久牌庫。
    /// </summary>
    public void LoadFromClonedCards(IEnumerable<Card> sourceCards)
    {
        cards.Clear();
        if (sourceCards != null)
        {
            foreach (Card c in sourceCards)
            {
                if (c != null)
                {
                    cards.Add(c.Clone());
                }
            }
        }

        if (cards.Count == 0)
        {
            ResetAndShuffle();
            return;
        }

        Shuffle();
    }

    /// <summary>
    /// 混入指定數量的碎鏡廢牌（isCurseBlank = true）並重新洗牌，供未知事件「詭異的鏡面賭注」下場戰鬥使用。
    /// </summary>
    public void MixInCurseBlankCards(int count)
    {
        if (count <= 0)
        {
            return;
        }

        for (int i = 0; i < count; i++)
        {
            cards.Add(new Card(Suit.Clubs, Rank.Six) { isCurseBlank = true });
        }

        Shuffle();
    }

    /// <summary>
    /// 檢查牌堆中是否仍存在指定點數的牌（不消耗牌堆，供 Boss 偽相前判斷用）。
    /// </summary>
    public bool ContainsRank(Rank rank)
    {
        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i].Rank == rank)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 抽一張牌（換牌、NPC 能力強制換牌時呼叫）
    /// </summary>
    public Card DrawCard()
    {
        if (cards.Count == 0)
        {
            ResetAndShuffle();
        }

        int lastIndex = cards.Count - 1;
        Card drawn = cards[lastIndex];
        cards.RemoveAt(lastIndex);
        return drawn;
    }

    /// <summary>
    /// 一次抽多張牌（開局發 5 張手牌用）
    /// </summary>
    public List<Card> DrawCards(int count)
    {
        List<Card> hand = new List<Card>(count);
        for (int i = 0; i < count; i++)
        {
            hand.Add(DrawCard());
        }
        return hand;
    }
}
