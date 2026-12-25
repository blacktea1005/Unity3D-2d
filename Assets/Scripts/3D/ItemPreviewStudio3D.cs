using UnityEngine;

/// <summary>
/// 階段 6/7 場外 3D 道具旋轉展示台（置於 (0, -40, 0) 遠離主牌桌）：
/// - 使用獨立 RenderTexture（512×512）與指定 Holdem3D_Renderer（Index 1）的 ItemPreviewCamera。
/// - 嚴格生命週期保護：預設停用；僅在「道具圖鑑」開啟時啟用攝影機與棚內近距局部燈光，關閉或進戰立刻關閉以維持 0 戰鬥開銷。
/// - 支援平常緩慢自轉（32°/秒）與滑鼠在圖鑑 RawImage 上自由 360° 拖曳檢視。
/// </summary>
public class ItemPreviewStudio3D : MonoBehaviour
{
    [Header("Studio Rig References")]
    [SerializeField] private Camera previewCamera;
    [SerializeField] private Light studioKeyLight;
    [SerializeField] private Transform turntablePivot;
    [SerializeField] private Transform propMount;
    [SerializeField] private RenderTexture targetRenderTexture;
    [SerializeField] private ItemProp3DFactory.PropMaterialSet materialSet;
    [SerializeField] private ItemVisualCatalog3D visualCatalog;

    [Header("Turntable Motion")]
    [SerializeField] private float autoSpinSpeed = 32f;
    [SerializeField] private float dragSensitivity = 0.45f;
    [SerializeField] private float defaultPitch = 14f;
    [SerializeField] private float minPitch = -32f;
    [SerializeField] private float maxPitch = 44f;
    [SerializeField] private float normalizedPropExtent = 0.42f;

    public RenderTexture TargetRenderTexture => targetRenderTexture;
    public ItemVisualCatalog3D VisualCatalog => visualCatalog;
    public bool IsStudioActive { get; private set; }
    public bool HasValidMaterialSet => materialSet.HasAllRequiredMaterials();
    public bool HasValidWiring => previewCamera != null && turntablePivot != null && propMount != null && targetRenderTexture != null;

    private GameObject currentPropInstance;
    private float currentYaw;
    private float currentPitch;
    private bool isUserDragging;

    private void Awake()
    {
        currentPitch = defaultPitch;
        SetStudioActive(false);
    }

    private void OnDisable()
    {
        SetStudioActive(false);
    }

    private void Update()
    {
        if (!IsStudioActive || turntablePivot == null) return;

        if (!isUserDragging)
        {
            currentYaw = (currentYaw + autoSpinSpeed * Time.unscaledDeltaTime) % 360f;
        }

        ApplyTurntableRotation();
    }

    /// <summary>
    /// 開啟或關閉場外攝影棚（僅在圖鑑分頁開啟時啟用攝影機與棚內局部燈光，關閉即停用）。
    /// </summary>
    public void SetStudioActive(bool active)
    {
        IsStudioActive = active;
        isUserDragging = false;

        if (previewCamera != null)
        {
            if (active && targetRenderTexture != null && previewCamera.targetTexture != targetRenderTexture)
            {
                previewCamera.targetTexture = targetRenderTexture;
            }
            previewCamera.enabled = active;
        }

        if (studioKeyLight != null)
        {
            studioKeyLight.enabled = active;
        }
    }

    /// <summary>
    /// 切換展示台顯示的 3D 道具模型，回傳是否退回佔位模型（isFallback）、是否使用外部自訂模型（isCustomModel）與造型名稱標籤。
    /// </summary>
    public bool ShowItem(ItemType type, out bool isFallback, out bool isCustomModel, out string shapeLabel)
    {
        ClearCurrentProp();

        if (propMount == null)
        {
            isFallback = true;
            isCustomModel = false;
            shapeLabel = "展示台掛點未綁定";
            return false;
        }

        ItemProp3DFactory.BuildResult result = ItemProp3DFactory.BuildPropGeometry(
            type,
            propMount,
            materialSet,
            castShadows: false,
            customRootName: $"PreviewProp_{type}",
            visualCatalog: visualCatalog,
            customModelTargetExtent: normalizedPropExtent);

        currentPropInstance = result.Root;
        isCustomModel = result.IsCustomModel;
        isFallback = result.IsFallback || (!isCustomModel && !materialSet.HasAllRequiredMaterials());
        shapeLabel = result.ShapeLabel;

        // 外部模型已在 BuildPropGeometry 依 normalizedPropExtent 完成歸一化貼地與偏移；內建幾何墊檔在此歸一化至展示台尺寸
        if (currentPropInstance != null && !isCustomModel)
        {
            ItemProp3DFactory.NormalizeToPedestal(currentPropInstance, normalizedPropExtent);
        }

        currentYaw = 28f;
        currentPitch = defaultPitch;
        ApplyTurntableRotation();
        return !isFallback;
    }

    public void SetUserDragging(bool dragging)
    {
        isUserDragging = dragging;
    }

    /// <summary>
    /// 供圖鑑 RawImage 的拖曳元件呼叫，自由 360° 旋轉檢查 3D 模型各角度。
    /// </summary>
    public void RotateByDrag(Vector2 delta)
    {
        if (!IsStudioActive) return;

        currentYaw = (currentYaw - delta.x * dragSensitivity) % 360f;
        currentPitch = Mathf.Clamp(currentPitch + delta.y * dragSensitivity * 0.65f, minPitch, maxPitch);
        ApplyTurntableRotation();
    }

    private void ApplyTurntableRotation()
    {
        if (turntablePivot == null) return;
        turntablePivot.localRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
    }

    private void ClearCurrentProp()
    {
        if (currentPropInstance != null)
        {
            if (Application.isPlaying)
            {
                Destroy(currentPropInstance);
            }
            else
            {
                DestroyImmediate(currentPropInstance);
            }
            currentPropInstance = null;
        }

        if (propMount != null)
        {
            for (int i = propMount.childCount - 1; i >= 0; i--)
            {
                Transform child = propMount.GetChild(i);
                if (Application.isPlaying)
                {
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }
    }
}
