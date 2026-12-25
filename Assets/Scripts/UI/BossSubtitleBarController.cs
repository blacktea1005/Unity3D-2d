using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 輕量底部 Boss 對話字幕條控制器（掛載於 BossSubtitleBar，無 2D 立繪、無全螢幕黑幕）。
/// 置於獨立層級且不受牌桌 isPresenting 輸入鎖影響，未來階段 6 3D 運鏡抬頭看 Boss 時可直接沿用。
/// </summary>
public class BossSubtitleBarController : MonoBehaviour
{
    [Header("Timing & Testing")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float fadeDuration = 0.20f;
    [SerializeField] private float charInterval = 0.028f;
    [SerializeField] private bool alwaysPlayFullIntro = false;

    [Header("Subtitle UI References")]
    [SerializeField] private Image accentBarImage;
    [SerializeField] private TMP_Text speakerNameText;
    [SerializeField] private TMP_Text speakerSubtitleText;
    [SerializeField] private TMP_Text dialogueBodyText;
    [SerializeField] private TMP_Text continueHintText;
    [SerializeField] private Button advanceBarButton;
    [SerializeField] private Button skipButton;

    [Header("100% Achievement Fourth-Wall Lines (Step 1 Ink)")]
    [SerializeField] private string[] fullAchievementStep1Lines =
    {
        "……又是你。這張桌上所有的規則、暗號與把戲，早就被你翻了個底朝天吧？",
        "既然連莊家的底細都看穿了——這一局，就別再裝作只是過客了。",
        "來吧，讓我看看站在莊家之上的人，還藏了什麼新手段。"
    };

    private bool advanceRequested;
    private bool skipRequested;
    private bool isPlaying;

    private void Awake()
    {
        if (advanceBarButton != null)
        {
            advanceBarButton.onClick.AddListener(RequestAdvance);
        }

        if (skipButton != null)
        {
            skipButton.onClick.AddListener(RequestSkip);
        }

        if (!isPlaying && canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
    }

    private void OnDestroy()
    {
        if (advanceBarButton != null)
        {
            advanceBarButton.onClick.RemoveListener(RequestAdvance);
        }

        if (skipButton != null)
        {
            skipButton.onClick.RemoveListener(RequestSkip);
        }
    }

    public static string GetSeenPrefsKey(EnemyProfile profile)
    {
        string area = string.IsNullOrEmpty(profile?.areaId) ? EnemyProfile.DefaultArea1Id : profile.areaId;
        string id = string.IsNullOrEmpty(profile?.enemyId) ? "unknown_boss" : profile.enemyId;
        return $"BossIntroSeen_{area}_{id}";
    }

    public IEnumerator PlaySubtitleSequence(EnemyProfile profile, int playerHP, int bossHP)
    {
        if (profile == null || !profile.HasIntroDialogue)
        {
            yield break;
        }

        string prefsKey = GetSeenPrefsKey(profile);
        bool isStep1Ink = profile.enemyId == "boss_ink_1";
        bool playFullAchievementDialogue = isStep1Ink &&
                                           AchievementManager.IsAllUnlocked() &&
                                           fullAchievementStep1Lines != null &&
                                           fullAchievementStep1Lines.Length > 0;

        string[] lines;
        if (playFullAchievementDialogue)
        {
            // 100% 全成就專屬破牆台詞：不受 BossIntroSeen 已讀旗標限制
            lines = fullAchievementStep1Lines;
        }
        else
        {
            bool hasSeenBefore = PlayerPrefs.GetInt(prefsKey, 0) == 1;
            bool useRepeat = hasSeenBefore && !alwaysPlayFullIntro &&
                             profile.repeatIntroLines != null && profile.repeatIntroLines.Length > 0;
            lines = useRepeat ? profile.repeatIntroLines : profile.introLines;
        }

        if (lines == null || lines.Length == 0)
        {
            yield break;
        }

        isPlaying = true;
        advanceRequested = false;
        skipRequested = false;

        gameObject.SetActive(true);
        transform.SetAsLastSibling();

        if (speakerNameText != null)
        {
            speakerNameText.text = string.IsNullOrEmpty(profile.displayName) ? "未知莊家" : profile.displayName;
        }

        if (speakerSubtitleText != null)
        {
            bool hasSub = !string.IsNullOrWhiteSpace(profile.introSubtitle);
            speakerSubtitleText.gameObject.SetActive(hasSub);
            speakerSubtitleText.text = hasSub ? profile.introSubtitle : string.Empty;
        }

        if (accentBarImage != null)
        {
            accentBarImage.color = profile.introAccentColor;
        }

        if (dialogueBodyText != null) dialogueBodyText.text = string.Empty;
        if (continueHintText != null) continueHintText.gameObject.SetActive(false);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        // 輕量淡入（0.2 秒）
        yield return StartCoroutine(FadeCanvasGroup(0f, 1f, fadeDuration));

        for (int i = 0; i < lines.Length; i++)
        {
            if (skipRequested) break;

            string line = FormatLine(lines[i], playerHP, bossHP);
            advanceRequested = false;

            if (continueHintText != null)
            {
                continueHintText.gameObject.SetActive(false);
            }

            if (dialogueBodyText != null)
            {
                dialogueBodyText.text = line;
                dialogueBodyText.maxVisibleCharacters = 0;
                dialogueBodyText.ForceMeshUpdate();
                int totalChars = dialogueBodyText.textInfo.characterCount;

                float elapsed = 0f;
                int visibleCount = 0;

                while (visibleCount < totalChars)
                {
                    if (skipRequested) break;
                    if (ConsumeAdvanceInput())
                    {
                        dialogueBodyText.maxVisibleCharacters = totalChars;
                        break;
                    }

                    elapsed += Time.deltaTime;
                    int targetVisible = charInterval > 0.001f
                        ? Mathf.Min(totalChars, Mathf.FloorToInt(elapsed / charInterval) + 1)
                        : totalChars;

                    if (targetVisible != visibleCount)
                    {
                        visibleCount = targetVisible;
                        dialogueBodyText.maxVisibleCharacters = visibleCount;
                    }

                    yield return null;
                }

                dialogueBodyText.maxVisibleCharacters = int.MaxValue;
            }

            if (skipRequested) break;

            if (continueHintText != null)
            {
                bool isLast = i == lines.Length - 1;
                continueHintText.text = isLast
                    ? "點擊畫面任意處或按空白鍵開始對局 ▼"
                    : "點擊畫面任意處或按空白鍵繼續 ▼";
                continueHintText.gameObject.SetActive(true);
            }

            yield return null;
            advanceRequested = false;
            while (!skipRequested && !ConsumeAdvanceInput())
            {
                yield return null;
            }
        }

        // 記錄已看過標記
        PlayerPrefs.SetInt(prefsKey, 1);
        PlayerPrefs.Save();

        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
        }

        // 輕量淡出（0.2 秒）
        yield return StartCoroutine(FadeCanvasGroup(1f, 0f, fadeDuration));

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = false;
        }

        isPlaying = false;
        gameObject.SetActive(false);
    }

    private IEnumerator FadeCanvasGroup(float from, float to, float duration)
    {
        if (canvasGroup == null || duration <= 0.001f)
        {
            if (canvasGroup != null) canvasGroup.alpha = to;
            yield break;
        }

        float elapsed = 0f;
        canvasGroup.alpha = from;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        canvasGroup.alpha = to;
    }

    private static string FormatLine(string rawLine, int playerHP, int bossHP)
    {
        if (string.IsNullOrEmpty(rawLine)) return string.Empty;
        return rawLine
            .Replace("{playerHP}", playerHP.ToString())
            .Replace("{bossHP}", bossHP.ToString());
    }

    private void RequestAdvance()
    {
        if (isPlaying)
        {
            advanceRequested = true;
        }
    }

    private void RequestSkip()
    {
        if (isPlaying)
        {
            skipRequested = true;
        }
    }

    private bool ConsumeAdvanceInput()
    {
        if (advanceRequested)
        {
            advanceRequested = false;
            return true;
        }

        return IsAdvanceKeyPressedThisFrame();
    }

    private static bool IsAdvanceKeyPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            return kb.spaceKey.wasPressedThisFrame ||
                   kb.enterKey.wasPressedThisFrame ||
                   kb.numpadEnterKey.wasPressedThisFrame;
        }
        return false;
#else
        return Input.GetKeyDown(KeyCode.Space) ||
               Input.GetKeyDown(KeyCode.Return) ||
               Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
    }
}
