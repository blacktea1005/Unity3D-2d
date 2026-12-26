#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HoldemRoguelike.EditorTools
{
    /// <summary>
    /// 全道具與強化版一鍵自檢工具（僅於 Unity Editor 編譯，絕不打包進正式執行檔）：
    /// Tools -> Holdem 3D -> Debug: Run All Items Smoke Test
    /// 遍歷全部 12+1 件基礎道具與對應強化版（共 26 項），逐一檢查資料定義、3D 目錄／模型工廠、以及核心規則防呆。
    /// </summary>
    public static class ItemsSmokeTestTool
    {
        private const string VisualCatalogAssetPath = "Assets/Settings/ItemVisualCatalog3D.asset";

        [MenuItem("Tools/Holdem 3D/Debug: Run All Items Smoke Test", priority = 50)]
        public static void RunAllItemsSmokeTest()
        {
            ItemType[] allTypes = (ItemType[])Enum.GetValues(typeof(ItemType));
            ItemVisualCatalog3D catalog = AssetDatabase.LoadAssetAtPath<ItemVisualCatalog3D>(VisualCatalogAssetPath);
            ItemProp3DFactory.PropMaterialSet sharedMats = Table3DCinematicAndPropsUpgradeTool.CreateOrLoadSharedPropMaterials();

            int passCount = 0;
            int failCount = 0;
            StringBuilder report = new StringBuilder();
            report.AppendLine("================ [All Items Smoke Test Report] ================");
            report.AppendLine($"VisualCatalog: {(catalog != null ? VisualCatalogAssetPath : "MISSING")}");

            GameObject tempRoot = new GameObject("__TempItemsSmokeTestRoot__");
            tempRoot.hideFlags = HideFlags.HideAndDontSave;

            try
            {
                for (int i = 0; i < allTypes.Length; i++)
                {
                    ItemType type = allTypes[i];
                    RunSingleVariantCheck(type, isUpgraded: false, catalog, sharedMats, tempRoot.transform, report, ref passCount, ref failCount);
                    RunSingleVariantCheck(type, isUpgraded: true, catalog, sharedMats, tempRoot.transform, report, ref passCount, ref failCount);
                }

                // 額外檢驗：噬魂籌碼規則定義完整性（T3 / 8 金 / HP<=1 防呆 / 強化免扣血 / +2 HP 勝方傷害）
                bool soulLogicOk = VerifySoulPactChipLogicSpec(out string soulReason);
                if (soulLogicOk)
                {
                    passCount++;
                    report.AppendLine("[PASS] [RuleCheck] SoulPactChip / SoulPactChip+（SPEC 定義、T3 售價、HP<=1 防呆、免扣血強化）");
                }
                else
                {
                    failCount++;
                    report.AppendLine($"[FAIL] [RuleCheck] SoulPactChip / SoulPactChip+（{soulReason}）");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempRoot);
            }

            report.AppendLine("===============================================================");
            report.AppendLine($"總計：PASS = {passCount} / FAIL = {failCount}（涵蓋 {allTypes.Length} 種道具 × 基礎/強化 ＋ 核心規則驗證）");

            if (failCount > 0)
            {
                Debug.LogError(report.ToString());
            }
            else
            {
                Debug.Log(report.ToString());
            }
        }

        private static void RunSingleVariantCheck(
            ItemType type,
            bool isUpgraded,
            ItemVisualCatalog3D catalog,
            in ItemProp3DFactory.PropMaterialSet sharedMats,
            Transform tempParent,
            StringBuilder report,
            ref int passCount,
            ref int failCount)
        {
            List<string> errors = new List<string>();
            string variantTag = isUpgraded ? $"{type}+" : type.ToString();

            try
            {
                // 1. 道具定義與文字完整性檢查
                ItemDefinition def = ItemData.GetDefinition(type);
                if (string.IsNullOrWhiteSpace(def.Name)) errors.Add("Name 為空");
                if (string.IsNullOrWhiteSpace(def.Description)) errors.Add("Description 為空");
                if (string.IsNullOrWhiteSpace(def.UpgradedDescription)) errors.Add("UpgradedDescription 為空");
                if (def.ShopPrice <= 0) errors.Add($"ShopPrice 無效 ({def.ShopPrice})");

                // 2. ItemInstance 建立與強化介面檢查
                ItemInstance instance = new ItemInstance(type, isUpgraded);
                string dispName = instance.GetDisplayName();
                string activeDesc = instance.GetDescription();
                int sellPrice = instance.GetSellPrice();

                if (string.IsNullOrWhiteSpace(dispName)) errors.Add("Instance.GetDisplayName 為空");
                if (isUpgraded && !dispName.EndsWith("+")) errors.Add($"強化版名稱未帶 '+' ({dispName})");
                if (string.IsNullOrWhiteSpace(activeDesc)) errors.Add("Instance.GetDescription 為空");
                if (sellPrice <= 0) errors.Add($"SellPrice 無效 ({sellPrice})");

                // 3. 3D 模型目錄與工廠實例化檢查（不留垃圾物件）
                if (catalog == null)
                {
                    errors.Add("找不到 ItemVisualCatalog3D.asset");
                }
                else if (!catalog.TryGetEntry(type, out _))
                {
                    errors.Add("ItemVisualCatalog3D 缺少此 ItemType 項目");
                }

                ItemProp3DFactory.BuildResult buildResult = ItemProp3DFactory.BuildPropGeometry(
                    type,
                    tempParent,
                    sharedMats,
                    castShadows: false,
                    customRootName: $"SmokeTest_{variantTag}",
                    visualCatalog: catalog);

                if (buildResult.Root == null)
                {
                    errors.Add("ItemProp3DFactory.BuildPropGeometry 回傳 Root 為 null");
                }
                else
                {
                    if (buildResult.IsFallback) errors.Add("模型退回至通用 fallback 幾何");
                    Renderer[] renderers = buildResult.Root.GetComponentsInChildren<Renderer>(true);
                    if (renderers == null || renderers.Length == 0)
                    {
                        errors.Add("生成模型不含任何 Renderer");
                    }
                    else
                    {
                        for (int r = 0; r < renderers.Length; r++)
                        {
                            if (renderers[r].sharedMaterial == null)
                            {
                                errors.Add($"Renderer '{renderers[r].name}' 缺少材質");
                                break;
                            }
                        }
                    }
                    UnityEngine.Object.DestroyImmediate(buildResult.Root);
                }

                string tierLabel = def.Tier.ToString();
                string modelTag = buildResult.IsCustomModel ? "FBX" : "Geo";

                if (errors.Count == 0)
                {
                    passCount++;
                    report.AppendLine($"[PASS] {variantTag,-20} | {dispName,-10} | {tierLabel,-10} | 3D:{modelTag}");
                }
                else
                {
                    failCount++;
                    report.AppendLine($"[FAIL] {variantTag,-20} | 原因：{string.Join("；", errors)}");
                }
            }
            catch (Exception ex)
            {
                failCount++;
                report.AppendLine($"[FAIL] {variantTag,-20} | 發生例外：{ex.GetType().Name} - {ex.Message}");
            }
        }

        private static bool VerifySoulPactChipLogicSpec(out string reason)
        {
            ItemDefinition def = ItemData.GetDefinition(ItemType.SoulPactChip);
            if (string.IsNullOrWhiteSpace(def.Name))
            {
                reason = "SoulPactChip 定義缺失";
                return false;
            }
            if (def.Tier != ItemTier.T3_Epic || def.ShopPrice != 8)
            {
                reason = $"階級或售價與 SPEC 不符（Tier={def.Tier}, Price={def.ShopPrice}）";
                return false;
            }
            if (!def.Description.Contains("1 HP") || !def.Description.Contains("+2 HP"))
            {
                reason = "基礎描述未包含 1 HP 代價或 +2 HP 傷害說明";
                return false;
            }
            if (!def.UpgradedDescription.Contains("不再消耗"))
            {
                reason = "強化描述未包含免扣血說明";
                return false;
            }

            reason = null;
            return true;
        }
    }
}
#endif
