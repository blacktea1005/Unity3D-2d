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
/// 負責四態視覺、Boss 1.28x 放大、平滑呼吸動畫、懸停放大 1.12x 與已通關朱印墨圈標記。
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
        Action onClickCallback)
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

        // Boss 節點放大為一般節點 1.28x
        float sizeMultiplier = isBoss ? 1.28f : 1.0f;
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
        if (iconTrans is RectTransform iconRt)
        {
            iconRt.anchorMin = new Vector2(0.5f, 1f);
            iconRt.anchorMax = new Vector2(0.5f, 1f);
            iconRt.pivot = new Vector2(0.5f, 1f);
            float iconSize = isBoss ? 44f : 34f;
            iconRt.sizeDelta = new Vector2(iconSize, iconSize);
            iconRt.anchoredPosition = new Vector2(0f, -10f);

            Image iconImg = iconTrans.GetComponent<Image>();
            if (iconImg != null)
            {
                iconImg.color = typeAccentColor;
                iconImg.raycastTarget = false;
            }
        }

        TMP_Text labelTmp = GetComponentInChildren<TMP_Text>(true);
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
            labelTmp.color = isBoss ? new Color(1.0f, 0.90f, 0.62f, 1f) : new Color(0.94f, 0.95f, 0.98f, 1f);
            labelTmp.textWrappingMode = TextWrappingModes.Normal;
            labelTmp.enableAutoSizing = true;
            labelTmp.fontSizeMin = 12f;
            labelTmp.fontSizeMax = isBoss ? 20f : 17f;
            labelTmp.raycastTarget = false;
        }

        EnsureClearedRingVisual(labelTmp != null ? labelTmp.font : null);
        ApplyStateVisuals(typeAccentColor);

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

        float targetScale = 1f;
        if (currentState == MapNodeState.Available)
        {
            if (isHovered)
            {
                targetScale = 1.12f;
            }
            else
            {
                // 平滑呼吸縮放（1.00 ~ 1.07 循環）
                float wave = (Mathf.Sin(Time.time * 3.2f + breathPhaseOffset) + 1f) * 0.5f;
                targetScale = Mathf.Lerp(1.00f, 1.07f, wave);
            }
        }
        else if (isHovered && currentState == MapNodeState.Future)
        {
            targetScale = 1.04f;
        }

        currentScale = Mathf.Lerp(currentScale, targetScale, 1f - Mathf.Exp(-14f * Time.deltaTime));
        rectTransform.localScale = Vector3.one * currentScale;
    }

    private void ApplyStateVisuals(Color typeAccentColor)
    {
        if (bgImage != null)
        {
            bgImage.color = isBossNode
                ? new Color(0.24f, 0.07f, 0.10f, 0.96f)
                : new Color(0.11f, 0.12f, 0.17f, 0.95f);
        }

        switch (currentState)
        {
            case MapNodeState.Available:
                canvasGroup.alpha = 1.0f;
                borderOutline.effectColor = new Color(1.0f, 0.86f, 0.40f, 1.0f);
                borderOutline.effectDistance = isBossNode ? new Vector2(4f, -4f) : new Vector2(3f, -3f);
                if (clearedRingObj != null) clearedRingObj.SetActive(false);
                break;

            case MapNodeState.Cleared:
                canvasGroup.alpha = 0.88f;
                borderOutline.effectColor = new Color(0.84f, 0.28f, 0.24f, 0.92f);
                borderOutline.effectDistance = new Vector2(2.5f, -2.5f);
                if (clearedRingObj != null) clearedRingObj.SetActive(true);
                break;

            case MapNodeState.Missed:
                canvasGroup.alpha = 0.35f;
                borderOutline.effectColor = new Color(0.25f, 0.27f, 0.32f, 0.45f);
                borderOutline.effectDistance = new Vector2(1.5f, -1.5f);
                if (clearedRingObj != null) clearedRingObj.SetActive(false);
                break;

            default: // Future
                canvasGroup.alpha = 0.68f;
                borderOutline.effectColor = isBossNode
                    ? new Color(0.92f, 0.72f, 0.28f, 0.92f)
                    : new Color(typeAccentColor.r, typeAccentColor.g, typeAccentColor.b, 0.75f);
                borderOutline.effectDistance = isBossNode ? new Vector2(3f, -3f) : new Vector2(2f, -2f);
                if (clearedRingObj != null) clearedRingObj.SetActive(false);
                break;
        }
    }

    private void EnsureClearedRingVisual(TMP_FontAsset font)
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
        rt.sizeDelta = new Vector2(36f, 36f);

        Image stampBg = ring.AddComponent<Image>();
        stampBg.color = new Color(0.76f, 0.16f, 0.16f, 0.88f);
        stampBg.raycastTarget = false;

        Outline stampOutline = ring.AddComponent<Outline>();
        stampOutline.effectColor = new Color(1.0f, 0.86f, 0.56f, 0.95f);
        stampOutline.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject txtObj = new GameObject("ClearedStamp_Text", typeof(RectTransform));
        txtObj.layer = gameObject.layer;
        txtObj.transform.SetParent(ring.transform, false);
        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        tmp.text = "✓";
        if (font != null) tmp.font = font;
        tmp.fontSize = 22f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = new Color(1.0f, 0.94f, 0.80f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        ring.SetActive(false);
        clearedRingObj = ring;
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
