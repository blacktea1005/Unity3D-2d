#if UNITY_EDITOR
using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 戰鬥中 F12 全道具快速發放測試小窗（純 OnGUI，不動任何場景 UI，且僅編譯於 Unity Editor，絕不打包進正式 .exe）。
/// </summary>
public class BattleItemsDebugOverlay : MonoBehaviour
{
    private static BattleItemsDebugOverlay instance;

    private bool isVisible;
    private Vector2 scrollPos;
    private Rect windowRect = new Rect(22f, 92f, 430f, 590f);
    private ItemType[] allItemTypes;
    private int debugEventIndex = 0; // 0 = 尚未開啟；按下後依序 1..8 輪播

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (instance != null) return;
        GameObject go = new GameObject("__BattleItemsDebugOverlay_EditorOnly__");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<BattleItemsDebugOverlay>();
    }

    private void Awake()
    {
        allItemTypes = (ItemType[])Enum.GetValues(typeof(ItemType));
    }

    private void Update()
    {
        if (WasF12PressedThisFrame())
        {
            isVisible = !isVisible;
        }
    }

    private void OnGUI()
    {
        if (!isVisible) return;

        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            return;
        }

        GUI.backgroundColor = new Color(0.12f, 0.11f, 0.14f, 0.96f);
        windowRect = GUI.Window(861209, windowRect, DrawDebugWindow, "F12 全道具實測發放面板（僅 Editor）");
    }

    private void DrawDebugWindow(int id)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            GUILayout.Label("找不到 GameManager.Instance。");
            GUI.DragWindow();
            return;
        }

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("清空道具欄", GUILayout.Height(28f)))
        {
            gm.DebugClearInventoryForTesting();
        }
        if (GUILayout.Button("補滿血量", GUILayout.Height(28f)))
        {
            gm.DebugFillPlayerHpForTesting();
        }
        if (GUILayout.Button("設為 1 HP", GUILayout.Height(28f)))
        {
            gm.DebugSetPlayerHpForTesting(1);
        }
        if (GUILayout.Button("關閉", GUILayout.Width(54f), GUILayout.Height(28f)))
        {
            isVisible = false;
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(6f);

        // 8 則未知事件快速輪播驗收區
        string eventBtnLabel = debugEventIndex <= 0
            ? "切換下一個未知事件（1/8 ～ 8/8）"
            : $"切換下一個未知事件（目前 {debugEventIndex}/8 → {(debugEventIndex % 8) + 1}/8）";
        if (GUILayout.Button(eventBtnLabel, GUILayout.Height(30f)))
        {
            LocationManager lm = FindFirstObjectByType<LocationManager>();
            if (lm != null)
            {
                debugEventIndex = (debugEventIndex % 8) + 1;
                lm.DebugOpenUnknownEventById(debugEventIndex);
            }
        }

        GUILayout.Space(6f);
        GUILayout.Label("點擊直接塞入道具欄（滿包時覆蓋最後一格，立即同步 2D 與 3D 桌邊道具）：");
        GUILayout.Space(4f);

        scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(true));
        if (allItemTypes != null)
        {
            for (int i = 0; i < allItemTypes.Length; i++)
            {
                ItemType type = allItemTypes[i];
                string baseName = ItemData.GetName(type);

                GUILayout.BeginHorizontal();
                if (GUILayout.Button(baseName, GUILayout.Height(26f)))
                {
                    gm.DebugGrantItemForTesting(type, isUpgraded: false);
                }
                if (GUILayout.Button($"{baseName}+", GUILayout.Width(175f), GUILayout.Height(26f)))
                {
                    gm.DebugGrantItemForTesting(type, isUpgraded: true);
                }
                GUILayout.EndHorizontal();
            }
        }
        GUILayout.EndScrollView();

        GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
    }

    private static bool WasF12PressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f12Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.F12);
#else
        return false;
#endif
    }
}
#endif
