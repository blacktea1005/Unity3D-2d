using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 階段 6/7 共用 3D 道具幾何工廠：
/// 讓「戰鬥牌桌 TableItemProps3D」與「大廳圖鑑 ItemPreviewStudio3D」100% 使用同一套 13 種低多邊形造型與材質。
/// 若遇到未註冊的 ItemType 會回傳佔位方塊並標記 IsFallback = true，供圖鑑與健檢工具即時抓錯。
/// </summary>
public static class ItemProp3DFactory
{
    [Serializable]
    public struct PropMaterialSet
    {
        public Material DeepIndigoCloth; // 墨的擦拭布
        public Material AntiqueBrass;    // 莊家的鈴 / 籌碼金邊 / 灌鉛骰點 / 皇冠
        public Material IvoryCard;       // 袖中備牌 / 灌鉛骰
        public Material IceBlueMirror;   // 桌底鏡鏡面
        public Material SilverSteel;     // 桌底鏡框 / 碎牌剪 / 移牌夾臂 / 羽尖
        public Material DarkIron;        // 移牌夾座 / 籌碼黑底 / 按鈴底座
        public Material Parchment;       // 拓印紙
        public Material CrimsonWax;      // 封蠟印章 / 血粉筆 / 紅繩
        public Material WoodHandle;      // 封蠟木柄
        public Material ObsidianFeather; // 鬼手千術玄黑幽紫羽
        public Material VioletGoldJoker; // 畸形鬼牌紫金牌片
        public Material HoverGoldRing;   // 高亮金環／強化光點

        public bool HasAllRequiredMaterials()
        {
            return DeepIndigoCloth != null
                && AntiqueBrass != null
                && IvoryCard != null
                && IceBlueMirror != null
                && SilverSteel != null
                && DarkIron != null
                && Parchment != null
                && CrimsonWax != null
                && WoodHandle != null
                && ObsidianFeather != null
                && VioletGoldJoker != null;
        }
    }

    public readonly struct BuildResult
    {
        public GameObject Root { get; }
        public bool IsFallback { get; }
        public bool IsCustomModel { get; }
        public string ShapeLabel { get; }

        public BuildResult(GameObject root, bool isFallback, bool isCustomModel, string shapeLabel)
        {
            Root = root;
            IsFallback = isFallback;
            IsCustomModel = isCustomModel;
            ShapeLabel = shapeLabel;
        }
    }

    public static bool HasDedicatedShape(ItemType type)
    {
        return type switch
        {
            ItemType.InkCloth => true,
            ItemType.DealersBell => true,
            ItemType.SleeveCard => true,
            ItemType.UnderTableMirror => true,
            ItemType.CardShifterClip => true,
            ItemType.RubbingPaper => true,
            ItemType.Scissors => true,
            ItemType.WaxSeal => true,
            ItemType.BloodChalk => true,
            ItemType.LoadedDie => true,
            ItemType.PhantomHand => true,
            ItemType.SoulPactChip => true,
            ItemType.JokerWildcard => true,
            _ => false
        };
    }

    public static string GetShapeLabel(ItemType type)
    {
        return type switch
        {
            ItemType.InkCloth => "深紫藍摺布",
            ItemType.DealersBell => "古銅圓頂按鈴",
            ItemType.SleeveCard => "疊放象牙秘牌",
            ItemType.UnderTableMirror => "銀框冰藍小圓鏡",
            ItemType.CardShifterClip => "深鐵雙臂移牌夾",
            ItemType.RubbingPaper => "羊皮紙捲筒與紅繩",
            ItemType.Scissors => "銀灰交叉雙刃剪",
            ItemType.WaxSeal => "赤紅封蠟木柄印章",
            ItemType.BloodChalk => "暗緋紅血粉筆條",
            ItemType.LoadedDie => "象牙古銅灌鉛骰",
            ItemType.PhantomHand => "玄黑幽紫鬼手",
            ItemType.SoulPactChip => "黑金厚重噬魂籌碼",
            ItemType.JokerWildcard => "紫金微斜畸形鬼牌",
            _ => "未對應 3D 模型"
        };
    }

    /// <summary>
    /// 在 parent 下建立指定道具的 3D 模型：
    /// 1. 若 visualCatalog 有為該道具指定 customModelPrefab，優先實例化外部 FBX / GLB / Prefab，
    ///    自動剝除 Camera / Light / Animator / AudioListener / Collider，計算合併 Renderer.bounds 等比歸一化至 customModelTargetExtent 並底部貼齊 y = 0，再套用目錄偏移與縮放倍率。
    /// 2. 否則退回內建 13 種低多邊形幾何墊檔（IsCustomModel = false）。
    /// </summary>
    public static BuildResult BuildPropGeometry(
        ItemType type,
        Transform parent,
        in PropMaterialSet mats,
        bool castShadows = true,
        string customRootName = null,
        ItemVisualCatalog3D visualCatalog = null,
        float customModelTargetExtent = 0.055f)
    {
        string rootName = string.IsNullOrEmpty(customRootName) ? $"Shape_{type}" : customRootName;
        GameObject root = new GameObject(rootName);
        if (parent != null)
        {
            root.transform.SetParent(parent, false);
        }
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        ItemVisualCatalog3D.ItemVisualEntry catalogEntry = null;
        if (visualCatalog != null)
        {
            visualCatalog.TryGetEntry(type, out catalogEntry);
        }

        string label = (catalogEntry != null && !string.IsNullOrEmpty(catalogEntry.displayStyleLabel))
            ? catalogEntry.displayStyleLabel
            : GetShapeLabel(type);

        // 優先載入外部自訂 3D 模型（FBX / GLB / Prefab）
        if (catalogEntry != null && catalogEntry.customModelPrefab != null)
        {
            GameObject instance = UnityEngine.Object.Instantiate(catalogEntry.customModelPrefab, root.transform, false);
            instance.name = $"CustomModel_{type}";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.Euler(catalogEntry.rotationOffset);
            instance.transform.localScale = Vector3.one;

            StripExternalModelComponents(instance);
            ApplyShadowSettings(instance, castShadows);

            // 先依合併 Renderer.bounds 等比歸一化並讓底部貼齊本地 y = 0，再套用目錄的縮放倍率與位置偏移
            NormalizeToPedestal(instance, customModelTargetExtent);

            float scaleMul = catalogEntry.scaleMultiplier > 0.0001f ? catalogEntry.scaleMultiplier : 1f;
            if (!Mathf.Approximately(scaleMul, 1f))
            {
                instance.transform.localScale *= scaleMul;
                instance.transform.localPosition *= scaleMul;
            }
            instance.transform.localPosition += catalogEntry.positionOffset;

            return new BuildResult(root, isFallback: false, isCustomModel: true, shapeLabel: label);
        }

        bool isFallback = false;

        switch (type)
        {
            case ItemType.InkCloth:
                // 墨的擦拭布：深紫藍摺疊絨布＋交錯折角
                CreatePart("ClothFoldA", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, 0.007f, 0f), new Vector3(0.050f, 0.012f, 0.036f),
                    mats.DeepIndigoCloth, castShadows, new Vector3(0f, 14f, 0f));
                CreatePart("ClothFoldB", PrimitiveType.Cube, root.transform,
                    new Vector3(0.004f, 0.015f, -0.002f), new Vector3(0.040f, 0.008f, 0.028f),
                    mats.DeepIndigoCloth, false, new Vector3(4f, -10f, 0f));
                CreatePart("ClothTrim", PrimitiveType.Cube, root.transform,
                    new Vector3(-0.006f, 0.0195f, 0.003f), new Vector3(0.024f, 0.003f, 0.018f),
                    mats.AntiqueBrass, false, new Vector3(4f, -10f, 0f));
                break;

            case ItemType.DealersBell:
                // 莊家的鈴：深鐵底盤＋復古暗金圓頂＋頂部按壓鈕
                CreatePart("Base", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.004f, 0f), new Vector3(0.052f, 0.004f, 0.052f),
                    mats.DarkIron, castShadows);
                CreatePart("Dome", PrimitiveType.Sphere, root.transform,
                    new Vector3(0f, 0.014f, 0f), new Vector3(0.044f, 0.028f, 0.044f),
                    mats.AntiqueBrass, castShadows);
                CreatePart("Button", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.030f, 0f), new Vector3(0.014f, 0.006f, 0.014f),
                    mats.AntiqueBrass, false);
                break;

            case ItemType.SleeveCard:
                // 袖中備牌：雙張交錯疊放象牙迷你秘牌＋暗紅卡背點綴
                CreatePart("CardBot", PrimitiveType.Cube, root.transform,
                    new Vector3(-0.004f, 0.005f, 0f), new Vector3(0.038f, 0.006f, 0.052f),
                    mats.IvoryCard, castShadows, new Vector3(0f, -12f, 0f));
                CreatePart("CardTop", PrimitiveType.Cube, root.transform,
                    new Vector3(0.004f, 0.013f, 0.002f), new Vector3(0.038f, 0.006f, 0.052f),
                    mats.IvoryCard, castShadows, new Vector3(-10f, 16f, 0f));
                CreatePart("CardPip", PrimitiveType.Cube, root.transform,
                    new Vector3(0.004f, 0.0165f, 0.002f), new Vector3(0.012f, 0.002f, 0.012f),
                    mats.CrimsonWax, false, new Vector3(-10f, 61f, 0f));
                break;

            case ItemType.UnderTableMirror:
                // 桌底鏡：傾斜銀鋼鏡框＋微發光冰藍鏡面＋短握柄
                GameObject mirrorRoot = new GameObject("MirrorTilt");
                mirrorRoot.transform.SetParent(root.transform, false);
                mirrorRoot.transform.localPosition = new Vector3(0f, 0.020f, 0f);
                mirrorRoot.transform.localEulerAngles = new Vector3(-26f, 8f, 0f);
                CreatePart("Rim", PrimitiveType.Cylinder, mirrorRoot.transform,
                    Vector3.zero, new Vector3(0.048f, 0.004f, 0.048f), mats.SilverSteel, castShadows);
                CreatePart("Glass", PrimitiveType.Cylinder, mirrorRoot.transform,
                    new Vector3(0f, 0.0025f, 0f), new Vector3(0.040f, 0.0025f, 0.040f), mats.IceBlueMirror, false);
                CreatePart("Handle", PrimitiveType.Cube, mirrorRoot.transform,
                    new Vector3(0f, 0f, -0.032f), new Vector3(0.009f, 0.005f, 0.022f), mats.SilverSteel, false);
                break;

            case ItemType.CardShifterClip:
                // 移牌夾：深鐵夾座＋銀鋼張開雙臂＋銅軸
                CreatePart("JawBase", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, 0.011f, 0f), new Vector3(0.044f, 0.018f, 0.024f),
                    mats.DarkIron, castShadows);
                CreatePart("ArmL", PrimitiveType.Cube, root.transform,
                    new Vector3(-0.012f, 0.028f, 0.004f), new Vector3(0.006f, 0.026f, 0.006f),
                    mats.SilverSteel, false, new Vector3(0f, 0f, 16f));
                CreatePart("ArmR", PrimitiveType.Cube, root.transform,
                    new Vector3(0.012f, 0.028f, 0.004f), new Vector3(0.006f, 0.026f, 0.006f),
                    mats.SilverSteel, false, new Vector3(0f, 0f, -16f));
                CreatePart("SpringPin", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.017f, 0.004f), new Vector3(0.010f, 0.014f, 0.010f),
                    mats.AntiqueBrass, false, new Vector3(0f, 0f, 90f));
                break;

            case ItemType.RubbingPaper:
                // 拓印紙：微捲羊皮紙筒＋赤紅封印綁繩
                CreatePart("Scroll", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.013f, 0f), new Vector3(0.024f, 0.028f, 0.024f),
                    mats.Parchment, castShadows, new Vector3(0f, 24f, 90f));
                CreatePart("Ribbon", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.013f, 0f), new Vector3(0.026f, 0.005f, 0.026f),
                    mats.CrimsonWax, false, new Vector3(0f, 24f, 90f));
                break;

            case ItemType.Scissors:
                // 碎牌剪：銀灰交叉雙刃＋古銅鉚釘＋雙指環
                CreatePart("BladeA", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, 0.008f, 0.004f), new Vector3(0.058f, 0.005f, 0.009f),
                    mats.SilverSteel, castShadows, new Vector3(0f, 28f, 0f));
                CreatePart("BladeB", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, 0.011f, 0.004f), new Vector3(0.058f, 0.005f, 0.009f),
                    mats.SilverSteel, castShadows, new Vector3(0f, -28f, 0f));
                CreatePart("Pin", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.011f, 0.004f), new Vector3(0.010f, 0.005f, 0.010f),
                    mats.AntiqueBrass, false);
                CreatePart("HandleRingL", PrimitiveType.Cylinder, root.transform,
                    new Vector3(-0.024f, 0.008f, -0.012f), new Vector3(0.014f, 0.004f, 0.014f),
                    mats.DarkIron, false);
                CreatePart("HandleRingR", PrimitiveType.Cylinder, root.transform,
                    new Vector3(-0.024f, 0.011f, 0.016f), new Vector3(0.014f, 0.004f, 0.014f),
                    mats.DarkIron, false);
                break;

            case ItemType.WaxSeal:
                // 封蠟印章：赤紅圓形蠟盤＋古銅頸環＋胡桃木球柄
                CreatePart("WaxDisc", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.006f, 0f), new Vector3(0.042f, 0.006f, 0.042f),
                    mats.CrimsonWax, castShadows);
                CreatePart("BrassNeck", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.016f, 0f), new Vector3(0.018f, 0.006f, 0.018f),
                    mats.AntiqueBrass, castShadows);
                CreatePart("WoodGrip", PrimitiveType.Sphere, root.transform,
                    new Vector3(0f, 0.033f, 0f), new Vector3(0.024f, 0.028f, 0.024f),
                    mats.WoodHandle, castShadows);
                break;

            case ItemType.BloodChalk:
                // 血粉筆：暗緋紅主粉筆條＋斷落短粉筆頭
                CreatePart("ChalkBody", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.009f, 0f), new Vector3(0.015f, 0.026f, 0.015f),
                    mats.CrimsonWax, castShadows, new Vector3(0f, -26f, 90f));
                CreatePart("ChalkTip", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0.014f, 0.007f, -0.014f), new Vector3(0.011f, 0.011f, 0.011f),
                    mats.CrimsonWax, false, new Vector3(0f, 40f, 90f));
                break;

            case ItemType.LoadedDie:
                // 灌鉛骰：象牙微斜方骰＋頂面與側面古銅鑲點
                GameObject die = CreatePart("DieCube", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, 0.016f, 0f), new Vector3(0.032f, 0.032f, 0.032f),
                    mats.IvoryCard, castShadows, new Vector3(0f, 24f, 0f));
                CreatePart("GoldPipTop", PrimitiveType.Sphere, die.transform,
                    new Vector3(0f, 0.51f, 0f), new Vector3(0.28f, 0.10f, 0.28f),
                    mats.AntiqueBrass, false);
                CreatePart("GoldPipFrontA", PrimitiveType.Sphere, die.transform,
                    new Vector3(-0.22f, 0.22f, -0.51f), new Vector3(0.20f, 0.20f, 0.10f),
                    mats.AntiqueBrass, false);
                CreatePart("GoldPipFrontB", PrimitiveType.Sphere, die.transform,
                    new Vector3(0.22f, -0.22f, -0.51f), new Vector3(0.20f, 0.20f, 0.10f),
                    mats.AntiqueBrass, false);
                break;

            case ItemType.PhantomHand:
                // 鬼手千術：玄黑幽紫細長烏鴉羽＋銀鋼羽軸尖端
                CreatePart("FeatherPlume", PrimitiveType.Capsule, root.transform,
                    new Vector3(0f, 0.016f, 0f), new Vector3(0.016f, 0.036f, 0.007f),
                    mats.ObsidianFeather, castShadows, new Vector3(-22f, 20f, 70f));
                CreatePart("QuillTip", PrimitiveType.Cylinder, root.transform,
                    new Vector3(-0.022f, 0.007f, -0.006f), new Vector3(0.005f, 0.015f, 0.005f),
                    mats.SilverSteel, false, new Vector3(0f, 20f, 75f));
                break;

            case ItemType.SoulPactChip:
                // 噬魂籌碼：黑鐵厚重籌碼＋古銅鑲心＋血紋點綴
                CreatePart("ChipCore", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.007f, 0f), new Vector3(0.048f, 0.007f, 0.048f),
                    mats.DarkIron, castShadows);
                CreatePart("ChipGoldInlay", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.008f, 0f), new Vector3(0.032f, 0.0072f, 0.032f),
                    mats.AntiqueBrass, false);
                CreatePart("ChipCrimsonGem", PrimitiveType.Sphere, root.transform,
                    new Vector3(0f, 0.015f, 0f), new Vector3(0.012f, 0.006f, 0.012f),
                    mats.CrimsonWax, false);
                break;

            case ItemType.JokerWildcard:
                // 畸形鬼牌：紫金微斜立牌＋古銅小丑冠徽記
                GameObject joker = CreatePart("JokerSlip", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, 0.022f, 0f), new Vector3(0.038f, 0.050f, 0.005f),
                    mats.VioletGoldJoker, castShadows, new Vector3(-24f, 12f, -8f));
                CreatePart("JokerCrown", PrimitiveType.Sphere, joker.transform,
                    new Vector3(0f, 0.35f, -0.55f), new Vector3(0.34f, 0.26f, 0.45f),
                    mats.AntiqueBrass, false);
                break;

            default:
                // 明確退回佔位模型並標記 IsFallback = true（方便圖鑑與健檢抓錯）
                isFallback = true;
                CreatePart("FallbackPlaceholder", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, 0.018f, 0f), new Vector3(0.034f, 0.034f, 0.034f),
                    mats.CrimsonWax, castShadows);
                break;
        }

        return new BuildResult(root, isFallback, isCustomModel: false, shapeLabel: label);
    }

    private static void StripExternalModelComponents(GameObject modelRoot)
    {
        if (modelRoot == null) return;

        DestroyComponentsOfType<Camera>(modelRoot);
        DestroyComponentsOfType<Light>(modelRoot);
        DestroyComponentsOfType<Animator>(modelRoot);
        DestroyComponentsOfType<AudioListener>(modelRoot);
        DestroyComponentsOfType<Collider>(modelRoot);
    }

    private static void DestroyComponentsOfType<T>(GameObject root) where T : Component
    {
        T[] comps = root.GetComponentsInChildren<T>(true);
        for (int i = 0; i < comps.Length; i++)
        {
            if (comps[i] == null) continue;
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(comps[i]);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(comps[i]);
            }
        }
    }

    private static void ApplyShadowSettings(GameObject modelRoot, bool castShadows)
    {
        if (modelRoot == null) return;
        Renderer[] renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            renderers[i].shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderers[i].receiveShadows = true;
        }
    }

    /// <summary>
    /// 將建出的道具模型自動等比正規化至 targetMaxExtent 並底部貼齊 y = 0（供場外旋轉展示台使用）。
    /// </summary>
    public static void NormalizeToPedestal(GameObject propRoot, float targetMaxExtent = 0.42f)
    {
        if (propRoot == null) return;

        Renderer[] renderers = propRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        float maxDim = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (maxDim < 0.0001f) return;

        float scaleFactor = targetMaxExtent / maxDim;
        propRoot.transform.localScale = Vector3.one * scaleFactor;

        // 重新量測縮放後的包圍盒，將水平置中並讓底部輕觸展示台 y = 0
        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        Transform parent = propRoot.transform.parent;
        Vector3 localCenter = parent != null
            ? parent.InverseTransformPoint(bounds.center)
            : bounds.center;
        Vector3 localBottom = parent != null
            ? parent.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z))
            : new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

        propRoot.transform.localPosition -= new Vector3(localCenter.x, localBottom.y, localCenter.z);
    }

    private static GameObject CreatePart(
        string name,
        PrimitiveType type,
        Transform parent,
        Vector3 localPos,
        Vector3 localScale,
        Material material,
        bool castShadows,
        Vector3? localEuler = null)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        if (localEuler.HasValue)
        {
            go.transform.localEulerAngles = localEuler.Value;
        }
        go.transform.localScale = localScale;

        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(col);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(col);
            }
        }

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (material != null) mr.sharedMaterial = material;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        return go;
    }
}
