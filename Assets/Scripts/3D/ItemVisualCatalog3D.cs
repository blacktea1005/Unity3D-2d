using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 外部 3D 模型（FBX / GLB / Prefab）覆寫目錄：
/// - 資產存檔於 Assets/Settings/ItemVisualCatalog3D.asset，由 TableItemProps3D 與 ItemPreviewStudio3D 共用。
/// - 欄位留空時自動退回 ItemProp3DFactory 內建低多邊形幾何墊檔；拖入自訂 Prefab／模型後，牌桌與大廳圖鑑將同步自動替換。
/// </summary>
[CreateAssetMenu(fileName = "ItemVisualCatalog3D", menuName = "Holdem 3D/Item Visual Catalog 3D")]
public class ItemVisualCatalog3D : ScriptableObject
{
    [Serializable]
    public class ItemVisualEntry
    {
        public ItemType itemType;
        public string displayStyleLabel;
        public GameObject customModelPrefab;
        public Vector3 rotationOffset;
        public Vector3 positionOffset;
        public float scaleMultiplier = 1f;
    }

    [SerializeField] private List<ItemVisualEntry> entries = new List<ItemVisualEntry>();

    public IReadOnlyList<ItemVisualEntry> Entries => entries;

    public bool TryGetEntry(ItemType type, out ItemVisualEntry entry)
    {
        if (entries != null)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].itemType == type)
                {
                    entry = entries[i];
                    return true;
                }
            }
        }

        entry = null;
        return false;
    }

    public int CountAssignedCustomModels()
    {
        if (entries == null) return 0;
        int count = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] != null && entries[i].customModelPrefab != null)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>
    /// 補齊全部 13 種實際 ItemType 項目（絕不覆蓋使用者已手動拖入的 customModelPrefab 或自訂偏移／縮放）。
    /// 若有新增項目或修正殘留舊標籤則回傳 true。
    /// </summary>
    public bool EnsureAllItemTypesPresent()
    {
        if (entries == null)
        {
            entries = new List<ItemVisualEntry>();
        }

        bool changed = false;
        Array allTypes = Enum.GetValues(typeof(ItemType));
        foreach (ItemType type in allTypes)
        {
            if (TryGetEntry(type, out ItemVisualEntry existing))
            {
                if (existing.scaleMultiplier <= 0.0001f)
                {
                    existing.scaleMultiplier = 1f;
                    changed = true;
                }

                // 修正早期「鬼手千術」被誤標為烏鴉羽的殘留標籤，其餘自訂標籤不覆蓋
                if (type == ItemType.PhantomHand &&
                    (string.IsNullOrEmpty(existing.displayStyleLabel) || existing.displayStyleLabel.Contains("烏鴉羽")))
                {
                    existing.displayStyleLabel = ItemProp3DFactory.GetShapeLabel(type);
                    changed = true;
                }
                else if (string.IsNullOrEmpty(existing.displayStyleLabel))
                {
                    existing.displayStyleLabel = ItemProp3DFactory.GetShapeLabel(type);
                    changed = true;
                }
            }
            else
            {
                entries.Add(new ItemVisualEntry
                {
                    itemType = type,
                    displayStyleLabel = ItemProp3DFactory.GetShapeLabel(type),
                    customModelPrefab = null,
                    rotationOffset = Vector3.zero,
                    positionOffset = Vector3.zero,
                    scaleMultiplier = 1f
                });
                changed = true;
            }
        }

        return changed;
    }
}
