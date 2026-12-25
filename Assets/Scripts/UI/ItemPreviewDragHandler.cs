using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 掛載於道具圖鑑 3D 預覽窗（RawImage）上的輕量滑鼠拖曳元件，將拖曳增量轉發給 ItemPreviewStudio3D 進行 360° 旋轉檢視。
/// </summary>
public class ItemPreviewDragHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    [SerializeField] private ItemPreviewStudio3D targetStudio;

    public void BindStudio(ItemPreviewStudio3D studio)
    {
        targetStudio = studio;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (targetStudio != null)
        {
            targetStudio.SetUserDragging(true);
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (targetStudio != null)
        {
            targetStudio.SetUserDragging(false);
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (targetStudio != null)
        {
            targetStudio.RotateByDrag(eventData.delta);
        }
    }

    private void OnDisable()
    {
        if (targetStudio != null)
        {
            targetStudio.SetUserDragging(false);
        }
    }
}
