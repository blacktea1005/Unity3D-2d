using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum MapNodeState
{
    Available = 0, // 下一步可點擊
    Cleared = 1,   // 已通關／已走過
    Missed = 2,    // 已錯過分岔
    Future = 3     // 未來未解鎖
}

/// <summary>
/// 輕量地圖節點視覺元件（於執行期動態掛載於 MapNode_Btn，不修改 Prefab YAML）。
/// 負責依節點類型分級配色、Boss 約 1.22x 放大、三態視覺（可選亮金呼吸／已通關壓暗朱印／未解鎖暗灰）、
/// 以及 Hover 平滑微放大 1.08x 與預覽提示連動。
/// </summary>
public class MapNodeVisual : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private MapNodeState currentState;
    private bool isBossNode;
    private bool isHovered;
    private string hoverDescription;
    private Action<string> onHoverEnter;
    private Action onHoverExit;

    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private Image bgImage;
    private Outline borderOutline;
    private Image availableGlowImg;
    private TMP_Text symbolTmp;
    private Button nodeButton;
    private GameObject clearedRingObj;

    private float breathPhaseOffset;
    private float currentScale = 1f;

    public void Initialize(
        MapNodeState state,
        bool isBoss,
        Color typeAccentColor,
        string shortLabel,
        string previewDescription,
        Vector2 baseNodeSize,
        Action<string> hoverEnterCallback,
        Action hoverExitCallback,
        Action onClickCallback,
        Color? typeFillColor = null,
        string iconSymbol = null)
    {
        currentState = state;
        isBossNode = isBoss;
        hoverDescription = previewDescription;
        onHoverEnter = hoverEnterCallback;
        onHoverExit = hoverExitCallback;
        isHovered = false;
        currentScale = 1f;
        breathPhaseOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

        rectTransform = GetComponent<RectTransform>();
        bgImage = GetComponent<Image>();
        nodeButton = GetComponent<Button>();

        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        borderOutline = GetComponent<Outline>();
        if (borderOutline == null)
        {
            borderOutline = gameObject.AddComponent<Outline>();
        }

        // Boss 節點放大為一般節點 1.22x（顯眼但不擁擠）
        float sizeMultiplier = isBoss ? 1.22f : 1.0f;
        Vector2 finalSize = baseNodeSize * sizeMultiplier;
        if (rectTransform != null)
        {
            rectTransform.sizeDelta = finalSize;
            rectTransform.localScale = Vector3.one;
        }

        // 配置既有子物件（不破壞 MapNode_Btn 原結構）
        Transform legacyClearedMask = transform.Find("Cleared_Mask");
        if (legacyClearedMask != null)
        {
            legacyClearedMask.gameObject.SetActive(false);
        }

        Transform iconTrans = transform.Find("NodeIcon");
        if (iconTrans != null)
        {
            // 隱藏原本的純色方塊佔位圖，改由上方的清晰 TMP 符號圖示呈現
            Image iconImg = iconTrans.GetComponent<Image>();
            if (iconImg != null)
            {
                iconImg.enabled = false;
                iconImg.raycastTarget = false;
            }
        }

        TMP_Text labelTmp = GetComponentInChildren<TMP_Text>(true);
        TMP_FontAsset sharedFont = labelTmp != null ? labelTmp.font : null;
        if (labelTmp != null)
        {
            RectTransform txtRt = labelTmp.rectTransform;
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(6f, 6f);
            txtRt.offsetMax = new Vector2(-6f, isBoss ? -56f : -46f);

            labelTmp.text = shortLabel;
            labelTmp.alignment = TextAlignmentOptions.Center;
            labelTmp.fontStyle = FontStyles.Bold;
            labelTmp.color = isBoss
                ? new Color(1.0f, 0.90f, 0.64f, 1f)
                : new Color(0.94f, 0.94f, 0.96f, 1f);
            labelTmp.textWrappingMode = TextWrappingModes.Normal;
            labelTmp.enableAutoSizing = true;
            labelTmp.fontSizeMin = 12f;
            labelTmp.fontSizeMax = isBoss ? 19f : 16f;
            labelTmp.raycastTarget = false;
        }

        Color resolvedSymbolColor = state == MapNodeState.Cleared
            ? Color.Lerp(typeAccentColor, new Color(0.32f, 0.30f, 0.32f, 1f), 0.45f)
            : (state == MapNodeState.Future || state == MapNodeState.Missed)
                ? Color.Lerp(typeAccentColor, new Color(0.36f, 0.36f, 0.40f, 1f), 0.50f)
                : typeAccentColor;
        EnsureNodeSymbolVisual(sharedFont, iconSymbol, resolvedSymbolColor, isBoss);

        EnsureAvailableGlowVisual();
        EnsureClearedRingVisual();

        Color resolvedFill = typeFillColor ?? (isBossNode
            ? new Color(0.16f, 0.055f, 0.105f, 0.96f)
            : new Color(0.10f, 0.11f, 0.15f, 0.95f));
        ApplyStateVisuals(typeAccentColor, resolvedFill);

        if (nodeButton != null)
        {
            nodeButton.onClick.RemoveAllListeners();
            nodeButton.interactable = state == MapNodeState.Available;
            if (state == MapNodeState.Available && onClickCallback != null)
            {
                nodeButton.onClick.AddListener(() => onClickCallback.Invoke());
            }
        }
    }

    private void Update()
    {
        if (rectTransform == null) return;

        float unscaledTime = Time.unscaledTime;
        float unscaledDt = Time.unscaledDeltaTime;

        float targetScale = 1f;
        if (currentState == MapNodeState.Available)
        {
            float wave = (Mathf.Sin(unscaledTime * 3.0f + breathPhaseOffset) + 1f) * 0.5f;
            if (isHovered)
            {
                targetScale = 1.08f;
            }
            else
            {
                // 平滑呼吸縮放（1.00 ~ 1.05 循環，使用 unscaledTime）
                targetScale = Mathf.Lerp(1.00f, 1.05f, wave);
            }

            if (availableGlowImg != null)
            {
                float glowAlpha = isHovered ? 0.42f : Mathf.Lerp(0.10f, 0.28f, wave);
                availableGlowImg.color = new Color(1.0f, 0.86f, 0.40f, glowAlpha);
            }

            if (borderOutline != null)
            {
                float outlineAlpha = isHovered ? 1.0f : Mathf.Lerp(0.78f, 1.0f, wave);
                borderOutline.effectColor = new Color(1.0f, 0.87f, 0.44f, outlineAlpha);
            }
        }
        else if (isHovered && currentState == MapNodeState.Future)
        {
            targetScale = 1.03f;
        }

        currentScale = Mathf.Lerp(currentScale, targetScale, 1f - Mathf.Exp(-14f * unscaledDt));
        rectTransform.localScale = Vector3.one * currentScale;
    }

    private void ApplyStateVisuals(Color typeAccentColor, Color typeFillColor)
    {
        switch (currentState)
        {
            case MapNodeState.Available:
                if (bgImage != null) bgImage.color = typeFillColor;
                canvasGroup.alpha = 1.0f;
                borderOutline.effectColor = new Color(1.0f, 0.87f, 0.44f, 1.0f);
                borderOutline.effectDistance = isBossNode ? new Vector2(3.5f, -3.5f) : new Vector2(3.0f, -3.0f);
                if (availableGlowImg != null) availableGlowImg.gameObject.SetActive(true);
                if (clearedRingObj != null) clearedRingObj.SetActive(false);
                break;

            case MapNodeState.Cleared:
                if (bgImage != null)
                {
                    bgImage.color = Color.Lerp(typeFillColor, new Color(0.06f, 0.06f, 0.08f, 0.94f), 0.52f);
                }
                canvasGroup.alpha = 0.74f;
                borderOutline.effectColor = new Color(0.76f, 0.24f, 0.22f, 0.85f);
                borderOutline.effectDistance = new Vector2(2.2f, -2.2f);
                if (availableGlowImg != null) availableGlowImg.gameObject.SetActive(false);
                if (clearedRingObj != null) clearedRingObj.SetActive(true);
                break;

            case MapNodeState.Missed:
                if (bgImage != null) bgImage.color = new Color(0.08f, 0.085f, 0.105f, 0.88f);
                canvasGroup.alpha = 0.24f;
                borderOutline.effectColor = new Color(0.24f, 0.26f, 0.30f, 0.42f);
                borderOutline.effectDistance = new Vector2(1.5f, -1.5f);
                if (availableGlowImg != null) availableGlowImg.gameObject.SetActive(false);
                if (clearedRingObj != null) clearedRingObj.SetActive(false);
                break;

            default: // Future（未解鎖：降低透明度呈現暗灰，仍保留類型邊框辨識）
                if (bgImage != null)
                {
                    bgImage.color = Color.Lerp(typeFillColor, new Color(0.09f, 0.095f, 0.12f, 0.92f), 0.58f);
                }
                canvasGroup.alpha = 0.48f;
                borderOutline.effectColor = new Color(typeAccentColor.r, typeAccentColor.g, typeAccentColor.b, 0.88f);
                borderOutline.effectDistance = isBossNode ? new Vector2(2.8f, -2.8f) : new Vector2(2.0f, -2.0f);
                if (availableGlowImg != null) availableGlowImg.gameObject.SetActive(false);
                if (clearedRingObj != null) clearedRingObj.SetActive(false);
                break;
        }
    }

    private void EnsureNodeSymbolVisual(TMP_FontAsset font, string symbol, Color symbolColor, bool isBoss)
    {
        Transform existing = transform.Find("NodeSymbol_Text");
        GameObject symbolObj;
        if (existing != null)
        {
            symbolObj = existing.gameObject;
            symbolTmp = symbolObj.GetComponent<TMP_Text>();
        }
        else
        {
            symbolObj = new GameObject("NodeSymbol_Text", typeof(RectTransform));
            symbolObj.layer = gameObject.layer;
            symbolObj.transform.SetParent(transform, false);
            symbolTmp = symbolObj.AddComponent<TextMeshProUGUI>();

            Shadow dropShadow = symbolObj.AddComponent<Shadow>();
            dropShadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            dropShadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        RectTransform rt = symbolObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, isBoss ? -7f : -6f);
        rt.sizeDelta = isBoss ? new Vector2(68f, 48f) : new Vector2(56f, 40f);

        if (symbolTmp != null)
        {
            if (font != null) symbolTmp.font = font;
            symbolTmp.text = string.IsNullOrEmpty(symbol) ? "◆" : symbol;
            symbolTmp.fontSize = isBoss ? 38f : 31f;
            symbolTmp.fontStyle = FontStyles.Bold;
            symbolTmp.color = symbolColor;
            symbolTmp.alignment = TextAlignmentOptions.Center;
            symbolTmp.textWrappingMode = TextWrappingModes.NoWrap;
            symbolTmp.raycastTarget = false;
        }
    }

    private void EnsureAvailableGlowVisual()
    {
        Transform existing = transform.Find("AvailableGlow");
        if (existing != null)
        {
            availableGlowImg = existing.GetComponent<Image>();
            return;
        }

        GameObject glow = new GameObject("AvailableGlow", typeof(RectTransform));
        glow.layer = gameObject.layer;
        glow.transform.SetParent(transform, false);
        glow.transform.SetAsFirstSibling();

        RectTransform rt = glow.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-6f, -6f);
        rt.offsetMax = new Vector2(6f, 6f);

        availableGlowImg = glow.AddComponent<Image>();
        availableGlowImg.color = new Color(1.0f, 0.86f, 0.40f, 0.22f);
        availableGlowImg.raycastTarget = false;
        glow.SetActive(false);
    }

    private void EnsureClearedRingVisual()
    {
        Transform existing = transform.Find("ClearedRing");
        if (existing != null)
        {
            clearedRingObj = existing.gameObject;
            return;
        }

        GameObject ring = new GameObject("ClearedRing", typeof(RectTransform));
        ring.layer = gameObject.layer;
        ring.transform.SetParent(transform, false);

        RectTransform rt = ring.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-4f, -4f);
        rt.sizeDelta = new Vector2(30f, 30f);

        Image stampBg = ring.AddComponent<Image>();
        stampBg.color = new Color(0.68f, 0.14f, 0.16f, 0.92f);
        stampBg.raycastTarget = false;

        Outline stampOutline = ring.AddComponent<Outline>();
        stampOutline.effectColor = new Color(0.95f, 0.80f, 0.46f, 0.92f);
        stampOutline.effectDistance = new Vector2(1.2f, -1.2f);

        // 以兩條細線組成打勾圖示，完全不受字型缺字影響（100% 繁中安全）
        Color checkColor = new Color(1.0f, 0.94f, 0.80f, 1f);
        CreateCheckStroke("CheckShort", ring.transform, new Vector2(-4.5f, -1.8f), new Vector2(8.5f, 2.8f), -45f, checkColor);
        CreateCheckStroke("CheckLong", ring.transform, new Vector2(2.6f, 0.6f), new Vector2(14.5f, 2.8f), 45f, checkColor);

        ring.SetActive(false);
        clearedRingObj = ring;
    }

    private static void CreateCheckStroke(string name, Transform parent, Vector2 pos, Vector2 size, float angleDeg, Color color)
    {
        GameObject stroke = new GameObject(name, typeof(RectTransform));
        stroke.layer = parent.gameObject.layer;
        stroke.transform.SetParent(parent, false);

        RectTransform rt = stroke.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

        Image img = stroke.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        if (!string.IsNullOrEmpty(hoverDescription))
        {
            onHoverEnter?.Invoke(hoverDescription);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        onHoverExit?.Invoke();
    }

    private void OnDisable()
    {
        if (isHovered)
        {
            isHovered = false;
            onHoverExit?.Invoke();
        }
    }
}
