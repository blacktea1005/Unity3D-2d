using UnityEngine;
using UnityEngine.UI;

public enum MapEdgeState
{
    Traversed = 0,     // 已走過的實際路徑（粗實線 5px，亮金／暖琥珀）
    NextAvailable = 1, // 下一步可前往分岔（明顯虛線 3.5px，暖白／淡金）
    Future = 2,        // 未來尚未到達（細淡灰虛線 2.5px，alpha 0.32）
    Missed = 3         // 已錯過的未選支線（極暗灰線 2px，alpha 0.12）
}

/// <summary>
/// 動態路徑連線繪製控制器（掛載於 MapPanel，連線層永遠在節點層下方且 raycastTarget = false）。
/// 支援實線與分段虛線，自動依兩端節點半徑裁切起終點避免壓字。
/// </summary>
public class MapPathVisualController : MonoBehaviour
{
    [Header("Container")]
    [SerializeField] private RectTransform linesContainer;

    [Header("Edge Colors")]
    [SerializeField] private Color traversedColor = new Color(0.80f, 0.45f, 0.22f, 0.96f);     // 亮古銅／暗紅實線
    [SerializeField] private Color nextAvailableColor = new Color(1.0f, 0.88f, 0.46f, 0.96f);  // 亮金高亮分支
    [SerializeField] private Color futureColor = new Color(0.46f, 0.48f, 0.52f, 0.20f);        // 低干擾暗灰虛線
    [SerializeField] private Color missedColor = new Color(0.36f, 0.38f, 0.42f, 0.10f);        // 極淡已錯過灰線

    [Header("Edge Widths & Dash")]
    [SerializeField] private float traversedWidth = 5.0f;
    [SerializeField] private float nextAvailableWidth = 4.0f;
    [SerializeField] private float futureWidth = 2.0f;
    [SerializeField] private float missedWidth = 1.8f;
    [SerializeField] private float dashLength = 14f;
    [SerializeField] private float dashGap = 9f;

    public void ClearLines()
    {
        if (linesContainer == null) return;

        for (int i = linesContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(linesContainer.GetChild(i).gameObject);
        }
    }

    public void DrawEdge(Vector2 fromPos, Vector2 toPos, float startTrimRadius, float endTrimRadius, MapEdgeState state)
    {
        if (linesContainer == null) return;

        Vector2 delta = toPos - fromPos;
        float totalDist = delta.magnitude;
        float usableDist = totalDist - startTrimRadius - endTrimRadius;
        if (usableDist <= 4f)
        {
            return;
        }

        Vector2 dir = delta / totalDist;
        Vector2 start = fromPos + dir * startTrimRadius;
        Vector2 end = toPos - dir * endTrimRadius;
        float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        Color color;
        float width;
        bool dashed;

        switch (state)
        {
            case MapEdgeState.Traversed:
                color = traversedColor;
                width = traversedWidth;
                dashed = false;
                break;

            case MapEdgeState.NextAvailable:
                color = nextAvailableColor;
                width = nextAvailableWidth;
                dashed = true;
                break;

            case MapEdgeState.Future:
                color = futureColor;
                width = futureWidth;
                dashed = true;
                break;

            default: // Missed
                color = missedColor;
                width = missedWidth;
                dashed = false;
                break;
        }

        if (!dashed)
        {
            CreateSegment((start + end) * 0.5f, usableDist, width, angleDeg, color);
            return;
        }

        float step = Mathf.Max(6f, dashLength + dashGap);
        float cursor = 0f;
        while (cursor < usableDist)
        {
            float segLen = Mathf.Min(dashLength, usableDist - cursor);
            Vector2 segMid = start + dir * (cursor + segLen * 0.5f);
            CreateSegment(segMid, segLen, width, angleDeg, color);
            cursor += step;
        }
    }

    private void CreateSegment(Vector2 centerPos, float length, float thickness, float angleDeg, Color color)
    {
        GameObject seg = new GameObject("MapEdge_Seg", typeof(RectTransform));
        seg.layer = linesContainer.gameObject.layer;
        seg.transform.SetParent(linesContainer, false);

        RectTransform rt = seg.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = centerPos;
        rt.sizeDelta = new Vector2(length, thickness);
        rt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

        Image img = seg.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }
}
