using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 掛載於 SampleScene_3D 的 Table3D_Root，由 Table3DWhiteboxBuilder 自動綁定所有 3D 牌桌錨點與燈光參照。
/// 供步驟 20-B（BattlePresenter3D）與步驟 21（命火蠟燭／Boss 暗影眼球）直接讀取，完全避免 GameObject.Find。
/// </summary>
public class Table3DLayoutRef : MonoBehaviour
{
    [Header("Camera & Volume")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Volume postProcessVolume;
    [SerializeField] private Table3DCameraController cameraController;

    [Header("Card Anchors (9 Slots)")]
    [SerializeField] private Transform[] bossCardAnchors = new Transform[2];
    [SerializeField] private Transform[] communityCardAnchors = new Transform[5];
    [SerializeField] private Transform[] playerCardAnchors = new Transform[2];

    [Header("Table Prop & Stage 21 Anchors")]
    [SerializeField] private Transform deckAnchor;
    [SerializeField] private Transform[] candleAnchors = new Transform[10];
    [SerializeField] private Transform[] enemyFlameAnchors = new Transform[10];
    [SerializeField] private Transform bossPresenceAnchor;
    [SerializeField] private TableCandleSystem3D tableCandleSystem;
    [SerializeField] private BossInkPresence3D bossInkPresence;
    [SerializeField] private TableItemProps3D tableItemProps;
    [SerializeField] private ItemPreviewStudio3D itemPreviewStudio;

    [Header("Lighting References")]
    [SerializeField] private Light overheadSpotLight;
    [SerializeField] private Light playerWarmFillLight;

    public Camera MainCamera => mainCamera;
    public Volume PostProcessVolume => postProcessVolume;
    public Table3DCameraController CameraController => cameraController;
    public Transform[] BossCardAnchors => bossCardAnchors;
    public Transform[] CommunityCardAnchors => communityCardAnchors;
    public Transform[] PlayerCardAnchors => playerCardAnchors;
    public Transform DeckAnchor => deckAnchor;
    public Transform[] CandleAnchors => candleAnchors;
    public Transform[] EnemyFlameAnchors => enemyFlameAnchors;
    public Transform BossPresenceAnchor => bossPresenceAnchor;
    public TableCandleSystem3D TableCandleSystem => tableCandleSystem;
    public BossInkPresence3D BossInkPresence => bossInkPresence;
    public TableItemProps3D TableItemProps => tableItemProps;
    public ItemPreviewStudio3D ItemPreviewStudio => itemPreviewStudio;
    public Light OverheadSpotLight => overheadSpotLight;
    public Light PlayerWarmFillLight => playerWarmFillLight;

    /// <summary>
    /// 供步驟 20-B 切換正式 3D 卡牌前，一鍵隱藏所有白盒佔位卡板（PlaceholderMesh）。
    /// </summary>
    public void SetPlaceholderMeshesVisible(bool visible)
    {
        TogglePlaceholderGroup(bossCardAnchors, visible);
        TogglePlaceholderGroup(communityCardAnchors, visible);
        TogglePlaceholderGroup(playerCardAnchors, visible);
    }

    private static void TogglePlaceholderGroup(Transform[] anchors, bool visible)
    {
        if (anchors == null) return;
        for (int i = 0; i < anchors.Length; i++)
        {
            if (anchors[i] == null) continue;
            Transform placeholder = anchors[i].Find("PlaceholderMesh");
            if (placeholder != null)
            {
                placeholder.gameObject.SetActive(visible);
            }
        }
    }
}
