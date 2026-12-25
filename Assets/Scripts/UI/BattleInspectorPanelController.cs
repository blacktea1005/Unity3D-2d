using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 純資料驅動的側邊固定情報面板控制器（掛載於 BattleInspectorPanel）。
/// 不依賴任何 2D UI 物件來源，讓 2D 懸停橋接（UIHoverInspectable）與未來階段 6 的 3D Raycast 可共用同一套方法。
/// </summary>
public class BattleInspectorPanelController : MonoBehaviour
{
    [Header("Inspector Text References")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text tagsText;
    [SerializeField] private TMP_Text bodyText;

    /// <summary>
    /// 顯示道具情報（純資料介面）。
    /// </summary>
    public void ShowItemInfo(ItemData item, bool isUpgraded, int sellPrice)
    {
        if (item == null)
        {
            return;
        }

        string displayName = isUpgraded ? $"{ItemData.GetName(item.Type)}+" : ItemData.GetName(item.Type);
        string tags = $"{ItemData.GetTierLabel(item.Tier)}｜出售估價：{sellPrice} 金";

        string body = $"<b>【目前效果】</b>\n{ItemData.GetDescription(item.Type, isUpgraded)}";
        if (!isUpgraded)
        {
            body += $"\n\n<color=#9AA6B8><b>【鐵匠強化預覽】</b>\n{ItemData.GetDescription(item.Type, isUpgraded: true)}</color>";
        }
        else
        {
            body += "\n\n<color=#7CC8FF>（已達最高強化階級）</color>";
        }

        ApplyContent(displayName, tags, body);
    }

    /// <summary>
    /// 顯示場上或手牌情報（嚴格防洩漏：沾墨牌與蓋牌絕不存取 card 內部點數、花色或烙印屬性）。
    /// </summary>
    public void ShowCardInfo(Card card, bool isFaceUp, bool isInked, bool isLocked, bool isSealed)
    {
        // 【關鍵防洩漏 1】：沾墨牌（即使維持背面未翻開），嚴禁讀取 card 的任何屬性
        if (isInked)
        {
            ApplyContent(
                "沾墨遮蔽",
                "[墨汁遮蓋]",
                "點數與花色無法辨識，仍會參與開牌比大小。\n可用【墨的擦拭布】或【血粉筆+】清除。");
            return;
        }

        // 【關鍵防洩漏 2】：未公開的敵方底牌，嚴禁讀取 card 的任何屬性
        if (!isFaceUp)
        {
            ApplyContent(
                "未知底牌",
                "[蓋牌]",
                "對手尚未翻開的底牌。\n可用【桌底鏡】或【暗眼】烙印窺視。");
            return;
        }

        if (card == null)
        {
            ApplyContent(
                "已剪除牌位",
                "[碎牌剪]",
                "此公開牌位已被剪除，不參與本手比牌。");
            return;
        }

        string title;
        if (card.isWildcard)
            title = "★ 臨時萬能牌";
        else if (card.isCurseBlank)
            title = "✕ 碎鏡廢牌";
        else
            title = $"{card.GetSuitSymbol()} {card.GetRankString()}";

        List<string> tagList = new List<string>();
        bool sealedActive = isSealed || card.isSealed;
        if (sealedActive) tagList.Add("[封蠟]");
        if (isLocked) tagList.Add("[追視鎖定]");
        if (card.enchantment != CardEnchantment.None)
        {
            tagList.Add($"[烙印：{Card.GetEnchantmentShortName(card.enchantment)}]");
        }
        string tags = tagList.Count > 0 ? string.Join(" ", tagList) : "[一般卡牌]";

        List<string> lines = new List<string>();
        if (card.isWildcard)
        {
            lines.Add("開牌時自動模擬 36 張短牌中最有利的點數與花色，本手結算後消失。");
        }
        else if (card.isCurseBlank)
        {
            lines.Add("0 點無花色的詛咒廢牌，比牌時自動忽略，本場戰鬥結束後消失。");
        }
        else
        {
            lines.Add("正統 36 張短牌（6～A，同花 ＞ 葫蘆）。");
        }

        if (sealedActive)
        {
            lines.Add("• <b>封蠟保護</b>：免疫敵方能力干擾，且不受【莊家的鈴】重洗影響。");
        }

        if (isLocked)
        {
            lines.Add("• <b>追視鎖定</b>：本手無法被任何道具移除、改點、換色或替換。");
        }

        if (card.enchantment != CardEnchantment.None)
        {
            lines.Add($"\n<b>【牌面烙印】</b>\n{Card.GetEnchantmentDescription(card.enchantment)}");
        }

        ApplyContent(title, tags, string.Join("\n", lines));
    }

    /// <summary>
    /// 顯示未懸停任何物件時的預設常駐對局總覽（純資料介面）。
    /// </summary>
    public void ShowDefaultOverview(
        EnemyProfile enemy,
        string activeStatusSummary,
        int masterDeckCount,
        int remainingHandDeckCount)
    {
        string enemyName = enemy != null && !string.IsNullOrEmpty(enemy.displayName) ? enemy.displayName : "未知對手";
        string tags = $"對手：{enemyName}";

        List<string> mechanics = new List<string>();
        if (enemy != null)
        {
            if (enemy.hasInkErosion && enemy.inkErosionCount > 0)
                mechanics.Add($"• 【墨蝕】開場遮蔽 {enemy.inkErosionCount} 張公牌");
            if (enemy.hasTrackingGaze)
                mechanics.Add("• 【追視】鎖定 1 張可見公牌");
            if (enemy.hasFalseVisage)
                mechanics.Add("• 【偽相】開牌前置換剩餘沾墨牌");
            if (enemy.immuneToHighCardAndOnePair)
                mechanics.Add("• 【高牌／一對無傷】須兩對以上才能造成傷害");
        }
        if (mechanics.Count == 0)
        {
            mechanics.Add("• 無特殊機制");
        }

        string statusBlock = string.IsNullOrWhiteSpace(activeStatusSummary) ? "• 無特殊狀態" : activeStatusSummary;

        string body =
            $"<b>【對手機制】</b>\n{string.Join("\n", mechanics)}\n\n" +
            $"<b>【跨戰狀態】</b>\n{statusBlock}\n\n" +
            $"<b>【專屬牌庫】</b>\n私牌庫：總計 {masterDeckCount} 張（本手剩餘 {remainingHandDeckCount} 張）";

        ApplyContent("對局情報總覽", tags, body);
    }

    private void ApplyContent(string title, string tags, string body)
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        if (titleText != null)
        {
            titleText.text = title ?? string.Empty;
        }

        if (tagsText != null)
        {
            bool hasTags = !string.IsNullOrWhiteSpace(tags);
            tagsText.gameObject.SetActive(hasTags);
            tagsText.text = hasTags ? tags : string.Empty;
        }

        if (bodyText != null)
        {
            bodyText.text = body ?? string.Empty;
        }
    }
}
