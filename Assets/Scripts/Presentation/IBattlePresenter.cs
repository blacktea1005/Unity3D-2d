using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 戰鬥表現層抽象介面（為階段 6 3D 牌桌預留）。
/// GameManager 透過此介面以 yield return 依序串接演出佇列，
/// 未來切換 3D 表現只需掛上實作同一介面的 BattlePresenter3D，無須更動規則邏輯。
/// </summary>
public interface IBattlePresenter
{
    /// <summary>目前是否有進行中的演出序列、結算橫幅或 Boss 字幕條（供 CanPauseToLobby 防呆使用）。</summary>
    bool IsBlockingInteraction { get; }

    /// <summary>立即中斷所有進行中的演出協程並關閉結算橫幅／字幕條（供 F9 演示跳轉與返回大廳安全收尾）。</summary>
    void AbortAllPresentationsForDemo();

    /// <summary>Boss 登場美術與對話過場演出（2D 為同場景疊層，階段 6 可由 3D 鏡頭替換）。</summary>
    IEnumerator PlayBossIntroSequence(EnemyProfile profile, int playerHP, int bossHP);

    /// <summary>依序亮出本手發牌（全程背面朝上，避免墨蝕前洩漏）。</summary>
    IEnumerator PlayDealSequence(List<ICardView> playerViews, List<ICardView> communityViews, List<ICardView> enemyViews);

    /// <summary>依序翻開指定清單中未沾墨的卡牌正面。</summary>
    IEnumerator PlayFlipCardsSequence(List<ICardView> viewsToFlip);

    /// <summary>敵方發動墨蝕、追視、偽相或主動喊注時的重點提示與受影響卡牌回饋。</summary>
    IEnumerator PlayEnemyAbilitySequence(string abilityName, List<ICardView> affectedViews, string message);

    /// <summary>【暗眼】或【靈視】自動偷看敵方手牌時的專屬節奏停頓與翻牌動畫。</summary>
    IEnumerator PlayDarkEyeRevealSequence(List<ICardView> revealedEnemyViews, string message);

    /// <summary>使用道具時的視覺回饋節奏。</summary>
    IEnumerator PlayItemUseSequence(ItemData item, List<ICardView> targetViews, string message);

    /// <summary>開牌比大小前翻開敵方未公開手牌的懸念停頓。</summary>
    IEnumerator PlayShowdownRevealSequence(List<ICardView> enemyViews);

    /// <summary>比牌結算演出（大字衝擊橫幅、勝負／暴擊／烙印提示、血量回饋與點畫面任意處關閉；3D 版對應熄滅命火蠟燭）。</summary>
    IEnumerator PlayResolutionSequence(
        bool isPlayerWin,
        bool isTie,
        int finalDamage,
        string critLabel,
        List<string> enchantmentLogs,
        int playerHP,
        int enemyHP,
        string headlineOverride = null,
        string detailOverride = null);
}
