using UnityEngine;
using UnityEngine.EventSystems;

public enum InspectTargetKind
{
    None = 0,
    InventorySlot = 1,
    BossCard = 2,
    CommunityCard = 3,
    PlayerCard = 4
}

/// <summary>
/// 可複用的戰鬥懸停情報偵測元件，掛載於戰鬥道具欄按鈕與 9 張場上 CardUI。
/// 滑鼠移入／移出或物件停用時通知 GameManager 即時更新側邊固定情報面板（BattleInspectorPanel）。
/// </summary>
public class UIHoverInspectable : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private GameManager gameManager;
    [SerializeField] private InspectTargetKind targetKind = InspectTargetKind.None;
    [SerializeField] private int slotIndex = -1;

    private bool isHovering;

    public void Configure(GameManager manager, InspectTargetKind kind, int index)
    {
        gameManager = manager;
        targetKind = kind;
        slotIndex = index;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovering = true;
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        gm?.NotifyInspectHoverEnter(targetKind, slotIndex);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!isHovering) return;
        isHovering = false;
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        gm?.NotifyInspectHoverExit(targetKind, slotIndex);
    }

    private void OnDisable()
    {
        if (!isHovering) return;
        isHovering = false;
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        gm?.NotifyInspectHoverExit(targetKind, slotIndex);
    }
}
