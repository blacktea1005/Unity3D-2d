using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 管理桌前 4 格迷你實體道具擺件與左下角 4 顆 2D 道具按鈕的雙向懸停高亮與消耗動畫。
/// （單格元件 TableItemPropSlot3D 已獨立至 TableItemPropSlot3D.cs）
/// </summary>
public class TableItemProps3D : MonoBehaviour
{
    [SerializeField] private TableItemPropSlot3D[] propSlots = new TableItemPropSlot3D[4];
    [SerializeField] private Button[] linked2DItemButtons = new Button[4];
    [SerializeField] private ItemVisualCatalog3D visualCatalog;
    [SerializeField] private Color buttonHighlightTint = new Color(0.42f, 0.34f, 0.16f, 1f);
    [SerializeField] private Color buttonHighlightOutlineColor = new Color(0.961f, 0.824f, 0.463f, 0.96f);

    public TableItemPropSlot3D[] PropSlots => propSlots;
    public ItemVisualCatalog3D VisualCatalog => visualCatalog;

    public bool IsAnySlotConsuming
    {
        get
        {
            if (propSlots == null) return false;
            for (int i = 0; i < propSlots.Length; i++)
            {
                if (propSlots[i] != null && propSlots[i].IsConsuming) return true;
            }
            return false;
        }
    }

    public int ActivePropCount
    {
        get
        {
            if (propSlots == null) return 0;
            int count = 0;
            for (int i = 0; i < propSlots.Length; i++)
            {
                if (propSlots[i] != null && propSlots[i].HasItem && propSlots[i].gameObject.activeSelf) count++;
            }
            return count;
        }
    }

    private int hoveredFrom2D = -1;
    private int hoveredFrom3D = -1;
    private Color[] cachedButtonColors;
    private bool buttonColorsCached;
    private IReadOnlyList<ItemInstance> lastInventory;
    private bool lastInBattle;

    private void Awake()
    {
        CacheButtonDefaults();
    }

    private void CacheButtonDefaults()
    {
        if (buttonColorsCached || linked2DItemButtons == null) return;
        cachedButtonColors = new Color[linked2DItemButtons.Length];
        for (int i = 0; i < linked2DItemButtons.Length; i++)
        {
            Image img = linked2DItemButtons[i] != null ? linked2DItemButtons[i].GetComponent<Image>() : null;
            cachedButtonColors[i] = img != null ? img.color : new Color(0.20f, 0.24f, 0.30f, 1f);
        }
        buttonColorsCached = true;
    }

    public void SyncInventory(IReadOnlyList<ItemInstance> inventory, bool inBattle)
    {
        lastInventory = inventory;
        lastInBattle = inBattle;

        if (!inBattle)
        {
            hoveredFrom2D = -1;
            hoveredFrom3D = -1;
            Apply2DButtonHighlights();
        }

        if (propSlots == null) return;

        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        for (int i = 0; i < propSlots.Length; i++)
        {
            TableItemPropSlot3D slot = propSlots[i];
            if (slot == null) continue;

            ItemInstance item = (inBattle && inventory != null && i < inventory.Count) ? inventory[i] : null;
            slot.SyncItem(item);
        }

        Apply3DPropHovers();
    }

    /// <summary>
    /// 道具被消耗時播放該格 0.25s 浮起縮小動畫，結束後自動對齊最新背包。
    /// </summary>
    public void PlayConsumeAnimation(int slotIndex)
    {
        if (propSlots == null || slotIndex < 0 || slotIndex >= propSlots.Length) return;
        TableItemPropSlot3D slot = propSlots[slotIndex];
        if (slot == null) return;

        ItemInstance nextItem = (lastInBattle && lastInventory != null && slotIndex < lastInventory.Count)
            ? lastInventory[slotIndex]
            : null;
        slot.PlayConsumeAndSync(nextItem);
    }

    /// <summary>
    /// 2D → 3D：滑鼠移到左下角 2D 道具按鈕時，同步抬升旋轉對應 3D 擺件並亮起金環。
    /// </summary>
    public void Set2DHoveredSlot(int slotIndex)
    {
        if (hoveredFrom2D == slotIndex) return;
        hoveredFrom2D = slotIndex;
        Apply3DPropHovers();
    }

    /// <summary>
    /// 3D → 2D：滑鼠移到桌上 3D 道具時，同步高亮左下角對應 2D 道具按鈕與 3D 擺件。
    /// </summary>
    public void Set3DHoveredSlot(int slotIndex)
    {
        if (hoveredFrom3D == slotIndex) return;
        hoveredFrom3D = slotIndex;
        Apply3DPropHovers();
        Apply2DButtonHighlights();
    }

    private void Apply3DPropHovers()
    {
        if (propSlots == null) return;
        for (int i = 0; i < propSlots.Length; i++)
        {
            if (propSlots[i] == null) continue;
            bool shouldHover = (i == hoveredFrom2D) || (i == hoveredFrom3D);
            propSlots[i].SetHovered(shouldHover);
        }
    }

    private void Apply2DButtonHighlights()
    {
        CacheButtonDefaults();
        if (linked2DItemButtons == null) return;

        for (int i = 0; i < linked2DItemButtons.Length; i++)
        {
            Button btn = linked2DItemButtons[i];
            if (btn == null) continue;

            bool highlight = (i == hoveredFrom3D) && lastInBattle && lastInventory != null && i < lastInventory.Count;
            Image img = btn.GetComponent<Image>();
            if (img != null && cachedButtonColors != null && i < cachedButtonColors.Length)
            {
                img.color = highlight ? buttonHighlightTint : cachedButtonColors[i];
            }

            Outline outline = btn.GetComponent<Outline>();
            if (highlight)
            {
                if (outline == null) outline = btn.gameObject.AddComponent<Outline>();
                outline.enabled = true;
                outline.effectColor = buttonHighlightOutlineColor;
                outline.effectDistance = new Vector2(2.5f, -2.5f);
            }
            else if (outline != null)
            {
                outline.enabled = false;
            }
        }
    }
}
