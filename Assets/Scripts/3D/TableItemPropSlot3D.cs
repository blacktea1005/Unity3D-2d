using System.Collections;
using UnityEngine;

/// <summary>
/// 階段 6/7 單格桌前迷你實體道具擺件（13 種道具各自獨立低多邊形造型）：
/// - 必須獨立成檔 TableItemPropSlot3D.cs（符合 Unity MonoBehaviour 檔名與類別名一致規範，杜絕 Missing Script）。
/// - 空槽位嚴格 SetActive(false)，絕不顯示佔位圓柱。
/// - 支援 2D 按鈕懸停與 3D 射線懸停同步：平滑抬升 +0.035m、緩慢 Y 軸旋轉並亮起金色底座環。
/// - 道具被消耗使用時播放約 0.25s 的向上浮起縮小動畫後隱藏。
/// </summary>
public class TableItemPropSlot3D : MonoBehaviour
{
    public enum PropShape
    {
        InkCloth = 0,         // 墨的擦拭布：深紫藍捲布／摺布
        DealersBell = 1,      // 莊家的鈴：復古暗金圓頂小按鈴
        SleeveCard = 2,       // 袖中備牌：疊放象牙迷你秘牌
        UnderTableMirror = 3, // 桌底鏡：銀框冰藍反光小圓鏡
        CardShifterClip = 4,  // 移牌夾：深鐵雙臂小夾具
        RubbingPaper = 5,     // 拓印紙：微捲羊皮紙筒
        Scissors = 6,         // 碎牌剪：銀灰交叉雙刃小剪刀
        WaxSeal = 7,          // 封蠟印章：赤紅圓章＋木柄
        BloodChalk = 8,       // 血粉筆：暗緋紅短粉筆條
        LoadedDie = 9,        // 灌鉛骰：象牙古銅方骰
        PhantomHand = 10,     // 鬼手千術：玄黑幽紫羽毛
        SoulPactChip = 11,    // 噬魂籌碼：黑金厚重籌碼幣
        JokerWildcard = 12    // 畸形鬼牌：紫金微斜小丑牌片
    }

    public const int ShapeCount = 13;

    [SerializeField] private int slotIndex;
    [SerializeField] private Transform visualPivot;
    [SerializeField] private Collider propCollider;
    [SerializeField] private GameObject hoverRingVisual;
    [SerializeField] private GameObject upgradedGlowVisual;
    [SerializeField] private GameObject[] shapeMeshes = new GameObject[ShapeCount];
    [SerializeField] private float hoverLiftY = 0.035f;
    [SerializeField] private float hoverSpinSpeed = 72f;
    [SerializeField] private float liftSmoothSpeed = 14f;
    [SerializeField] private float consumeDuration = 0.25f;

    public int SlotIndex => slotIndex;
    public bool HasItem { get; private set; }
    public bool IsConsuming { get; private set; }

    private bool isHovered;
    private float currentLiftY;
    private float currentSpinY;
    private Coroutine consumeRoutine;
    private ItemInstance deferredSyncItem;
    private bool hasDeferredSync;

    private void Update()
    {
        if (visualPivot == null || IsConsuming) return;

        float dt = Time.deltaTime;
        bool activeHover = HasItem && isHovered;
        float targetLift = activeHover ? hoverLiftY : 0f;
        float smooth = 1f - Mathf.Exp(-liftSmoothSpeed * dt);
        currentLiftY = Mathf.Lerp(currentLiftY, targetLift, smooth);

        if (activeHover)
        {
            currentSpinY = (currentSpinY + hoverSpinSpeed * dt) % 360f;
        }
        else
        {
            currentSpinY = Mathf.LerpAngle(currentSpinY, 0f, smooth);
        }

        visualPivot.localPosition = new Vector3(0f, currentLiftY, 0f);
        visualPivot.localRotation = Quaternion.Euler(0f, currentSpinY, 0f);
    }

    public void SyncItem(ItemInstance item)
    {
        if (IsConsuming)
        {
            deferredSyncItem = item;
            hasDeferredSync = true;
            return;
        }

        ApplyItemImmediate(item);
    }

    public void PlayConsumeAndSync(ItemInstance nextItemAfterConsume)
    {
        if (!gameObject.activeInHierarchy || !HasItem)
        {
            ApplyItemImmediate(nextItemAfterConsume);
            return;
        }

        deferredSyncItem = nextItemAfterConsume;
        hasDeferredSync = true;

        if (consumeRoutine != null)
        {
            StopCoroutine(consumeRoutine);
        }
        consumeRoutine = StartCoroutine(ConsumeFloatShrinkCoroutine());
    }

    private IEnumerator ConsumeFloatShrinkCoroutine()
    {
        IsConsuming = true;
        isHovered = false;
        if (hoverRingVisual != null) hoverRingVisual.SetActive(false);
        if (propCollider != null) propCollider.enabled = false;

        float dur = Mathf.Max(0.12f, consumeDuration);
        float elapsed = 0f;
        Vector3 startPos = visualPivot != null ? visualPivot.localPosition : Vector3.zero;

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            if (visualPivot != null)
            {
                visualPivot.localPosition = startPos + new Vector3(0f, eased * 0.11f, 0f);
                visualPivot.localScale = Vector3.one * Mathf.Lerp(1f, 0.05f, eased);
                visualPivot.localRotation = Quaternion.Euler(0f, currentSpinY + eased * 140f, 0f);
            }
            yield return null;
        }

        IsConsuming = false;
        consumeRoutine = null;

        if (visualPivot != null)
        {
            visualPivot.localPosition = Vector3.zero;
            visualPivot.localRotation = Quaternion.identity;
            visualPivot.localScale = Vector3.one;
        }

        ItemInstance next = hasDeferredSync ? deferredSyncItem : null;
        hasDeferredSync = false;
        ApplyItemImmediate(next);
    }

    private void ApplyItemImmediate(ItemInstance item)
    {
        if (consumeRoutine != null)
        {
            StopCoroutine(consumeRoutine);
            consumeRoutine = null;
        }
        IsConsuming = false;

        if (visualPivot != null)
        {
            visualPivot.localScale = Vector3.one;
        }

        HasItem = item != null;
        if (propCollider != null) propCollider.enabled = HasItem;
        gameObject.SetActive(HasItem);

        if (!HasItem)
        {
            isHovered = false;
            currentLiftY = 0f;
            currentSpinY = 0f;
            if (hoverRingVisual != null) hoverRingVisual.SetActive(false);
            return;
        }

        PropShape shape = MapItemTypeToShape(item.Type);
        if (shapeMeshes != null)
        {
            for (int i = 0; i < shapeMeshes.Length; i++)
            {
                if (shapeMeshes[i] != null)
                {
                    shapeMeshes[i].SetActive(i == (int)shape);
                }
            }
        }

        if (upgradedGlowVisual != null)
        {
            upgradedGlowVisual.SetActive(item.IsUpgraded);
        }

        if (hoverRingVisual != null)
        {
            hoverRingVisual.SetActive(isHovered);
        }
    }

    public void SetHovered(bool hovered)
    {
        bool next = hovered && HasItem && !IsConsuming;
        if (isHovered == next) return;
        isHovered = next;
        if (hoverRingVisual != null)
        {
            hoverRingVisual.SetActive(isHovered);
        }
    }

    private static PropShape MapItemTypeToShape(ItemType type)
    {
        return type switch
        {
            ItemType.InkCloth => PropShape.InkCloth,
            ItemType.DealersBell => PropShape.DealersBell,
            ItemType.SleeveCard => PropShape.SleeveCard,
            ItemType.UnderTableMirror => PropShape.UnderTableMirror,
            ItemType.CardShifterClip => PropShape.CardShifterClip,
            ItemType.RubbingPaper => PropShape.RubbingPaper,
            ItemType.Scissors => PropShape.Scissors,
            ItemType.WaxSeal => PropShape.WaxSeal,
            ItemType.BloodChalk => PropShape.BloodChalk,
            ItemType.LoadedDie => PropShape.LoadedDie,
            ItemType.PhantomHand => PropShape.PhantomHand,
            ItemType.SoulPactChip => PropShape.SoulPactChip,
            ItemType.JokerWildcard => PropShape.JokerWildcard,
            _ => PropShape.SleeveCard
        };
    }
}
