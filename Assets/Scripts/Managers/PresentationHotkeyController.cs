using System.Collections;
using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 展示打包專用常駐熱鍵控制器（掛載於 GameManagers，全程監聽）：
/// - F11：無邊框全螢幕 ↔ 1280x720 視窗模式切換（始終啟用）
/// - F8 ：報告演示補給／一擊斬殺（受 enableDemoHotkeys 控制）
/// - F9 ：一鍵跳轉第 10 步終戰「墨」（含擦拭布，受 enableDemoHotkeys 控制）
/// - F10：循環切換成就里程碑 25% / 50% / 100% / 重置（靜默不轟炸 Toast，受 enableDemoHotkeys 控制）
/// </summary>
public class PresentationHotkeyController : MonoBehaviour
{
    private enum HotkeyAction
    {
        Escape,
        F8,
        F9,
        F10,
        F11
    }

    [Header("Core References")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private UIManager uiManager;
    [SerializeField] private MapGenerator mapGenerator;
    [SerializeField] private TMP_Text demoToastText;

    [Header("Hotkey Switches")]
    [SerializeField] private bool enableDemoHotkeys = true;
    [SerializeField] private bool showCornerFeedback = true;

    [Header("Corner Toast Timing")]
    [SerializeField] private float toastHoldDuration = 1.5f;
    [SerializeField] private float toastFadeDuration = 0.35f;

    private Coroutine toastRoutine;
    private Color baseToastColor = new Color(0.92f, 0.84f, 0.62f, 1f);

    private void Awake()
    {
        if (demoToastText != null)
        {
            baseToastColor = new Color(demoToastText.color.r, demoToastText.color.g, demoToastText.color.b, 1f);
            SetToastAlpha(0f);
            demoToastText.raycastTarget = false;
        }
    }

    private void OnEnable()
    {
        GameManager.OnCornerFeedbackRequested += ShowCornerToast;
    }

    private void OnDisable()
    {
        GameManager.OnCornerFeedbackRequested -= ShowCornerToast;
    }

    private void Update()
    {
        // Escape 智慧分層鍵（正式版始終啟用，不受 enableDemoHotkeys 限制）
        if (WasKeyPressedThisFrame(HotkeyAction.Escape))
        {
            HandleEscapeKey();
        }

        // F11 全螢幕切換始終保持啟用
        if (WasKeyPressedThisFrame(HotkeyAction.F11))
        {
            ToggleFullscreen();
        }

        if (!enableDemoHotkeys)
        {
            return;
        }

        if (WasKeyPressedThisFrame(HotkeyAction.F8))
        {
            HandleF8SupplyOrExecute();
        }
        else if (WasKeyPressedThisFrame(HotkeyAction.F9))
        {
            HandleF9JumpToFinalBoss();
        }
        else if (WasKeyPressedThisFrame(HotkeyAction.F10))
        {
            HandleF10CycleAchievements();
        }
    }

    /// <summary>
    /// Unity 6 新舊 Input System 雙相容偵測封裝（支援 New / Legacy / Both，0 報錯）。
    /// </summary>
    private static bool WasKeyPressedThisFrame(HotkeyAction action)
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            switch (action)
            {
                case HotkeyAction.Escape: return kb.escapeKey.wasPressedThisFrame;
                case HotkeyAction.F8:     return kb.f8Key.wasPressedThisFrame;
                case HotkeyAction.F9:     return kb.f9Key.wasPressedThisFrame;
                case HotkeyAction.F10:    return kb.f10Key.wasPressedThisFrame;
                case HotkeyAction.F11:    return kb.f11Key.wasPressedThisFrame;
            }
        }
        return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
        switch (action)
        {
            case HotkeyAction.Escape: return Input.GetKeyDown(KeyCode.Escape);
            case HotkeyAction.F8:     return Input.GetKeyDown(KeyCode.F8);
            case HotkeyAction.F9:     return Input.GetKeyDown(KeyCode.F9);
            case HotkeyAction.F10:    return Input.GetKeyDown(KeyCode.F10);
            case HotkeyAction.F11:    return Input.GetKeyDown(KeyCode.F11);
        }
        return false;
#else
        return false;
#endif
    }

    private void HandleEscapeKey()
    {
        if (uiManager == null)
        {
            return;
        }

        // 1. 優先關閉開新局確認窗或大廳彈窗（成就殿堂／規則與圖鑑）
        if (uiManager.TryCloseTopLobbyPopup())
        {
            return;
        }

        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        if (gm == null)
        {
            return;
        }

        // 2. 若在主選單且有暫停中的牌局 -> 直接恢復牌局
        if (uiManager.IsStartMenuActive && gm.HasPausedRun)
        {
            gm.ResumePausedRun();
            return;
        }

        // 3. 若處於局內且有進行中的牌局 -> 嘗試暫停返回大廳（內部走 CanPauseToLobby 防呆）
        if (gm.HasActiveRun)
        {
            gm.PauseRunToLobby();
        }
    }

    private void ToggleFullscreen()
    {
        if (Screen.fullScreen)
        {
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            ShowCornerToast("[F11] 視窗模式 (1280x720)");
        }
        else
        {
            int width = (Display.main != null && Display.main.systemWidth > 0)
                ? Display.main.systemWidth
                : 1920;
            int height = (Display.main != null && Display.main.systemHeight > 0)
                ? Display.main.systemHeight
                : 1080;

            Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
            ShowCornerToast("[F11] 無邊框全螢幕");
        }
    }

    private void HandleF8SupplyOrExecute()
    {
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        if (gm == null || uiManager == null)
        {
            return;
        }

        if (uiManager.IsBattleActive)
        {
            gm.ApplyDemoBattleCheat();
            ShowCornerToast("[F8] 演示模式：敵方 1 HP｜玩家滿血 +15 金");
        }
        else if (uiManager.IsMapOrLocationActive)
        {
            gm.ApplyDemoOutOfBattleSupply();
            ShowCornerToast("[F8] 演示補給：滿血 +20 金");
        }
    }

    private void HandleF9JumpToFinalBoss()
    {
        if (mapGenerator == null)
        {
            return;
        }

        mapGenerator.JumpToFinalBossStepForDemo();
        ShowCornerToast("[F9] 已跳轉第 10 步終戰「墨」（含擦拭布）");
    }

    private void HandleF10CycleAchievements()
    {
        int currentUnlocked = AchievementManager.GetUnlockedCount();
        string feedback;

        if (currentUnlocked < 5)
        {
            AchievementManager.DebugSetUnlockedCountForDemo(5);
            feedback = "[F10] 成就演示：25% (5/20)｜前廳常客";
        }
        else if (currentUnlocked < 10)
        {
            AchievementManager.DebugSetUnlockedCountForDemo(10);
            feedback = "[F10] 成就演示：50% (10/20)｜改則老千";
        }
        else if (currentUnlocked < 20)
        {
            AchievementManager.DebugSetUnlockedCountForDemo(20);
            feedback = "[F10] 成就演示：100% (20/20)｜莊家之上";
        }
        else
        {
            AchievementManager.DebugSetUnlockedCountForDemo(0);
            feedback = "[F10] 成就演示：已重置 (0/20)";
        }

        uiManager?.RefreshAllAchievementRelatedUI();
        ShowCornerToast(feedback);
    }

    private void ShowCornerToast(string message)
    {
        if (!showCornerFeedback || demoToastText == null || string.IsNullOrEmpty(message))
        {
            return;
        }

        demoToastText.text = message;
        demoToastText.transform.SetAsLastSibling();

        if (toastRoutine != null)
        {
            StopCoroutine(toastRoutine);
        }

        toastRoutine = StartCoroutine(ToastFadeCoroutine());
    }

    private IEnumerator ToastFadeCoroutine()
    {
        SetToastAlpha(0.92f);

        float hold = Mathf.Max(0.2f, toastHoldDuration);
        yield return new WaitForSecondsRealtime(hold);

        float fade = Mathf.Max(0.1f, toastFadeDuration);
        float elapsed = 0f;
        while (elapsed < fade)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fade);
            SetToastAlpha(Mathf.Lerp(0.92f, 0f, t));
            yield return null;
        }

        SetToastAlpha(0f);
        toastRoutine = null;
    }

    private void SetToastAlpha(float alpha)
    {
        if (demoToastText == null) return;
        demoToastText.color = new Color(baseToastColor.r, baseToastColor.g, baseToastColor.b, alpha);
    }
}
