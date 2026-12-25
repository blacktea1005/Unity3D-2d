using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 3 句短序章過場面板控制器（掛載於 ProloguePanel）。
/// 首次點擊「坐上牌桌」時播放，點擊畫面任意處或按 Space / Return 推進，右上角可跳過；
/// 以 PlayerPrefs（BTS_PrologueSeen）紀錄初見狀態，並提供 alwaysPlayPrologue 供報告展示強制重播。
/// </summary>
public class PrologueController : MonoBehaviour
{
    public const string SeenPrefsKey = "BTS_PrologueSeen";

    [Header("References")]
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private CanvasGroup textCanvasGroup;
    [SerializeField] private TMP_Text prologueBodyText;
    [SerializeField] private TMP_Text continueHintText;
    [SerializeField] private Button fullScreenAdvanceButton;
    [SerializeField] private Button skipButton;

    [Header("Prologue Content & Timing")]
    [SerializeField] private string[] prologueLines =
    {
        "入座即押上命火。火滅前，無人能離席。",
        "對面的黑墨會遮住你的視線、吞掉你的牌面，直到最後一盞光熄滅。",
        "想活著離席，就別傻等比大小……<color=#E6C17A>在開牌之前，動手腳。</color>"
    };
    [SerializeField] private float lineFadeInDuration = 0.35f;
    [SerializeField] private float antiMisclickDelay = 0.20f;
    [SerializeField] private float panelFadeOutDuration = 0.25f;
    [SerializeField] private bool alwaysPlayPrologue = false;

    private Coroutine playRoutine;
    private bool advanceRequested;
    private bool skipRequested;
    private bool isPlaying;

    private void Awake()
    {
        if (fullScreenAdvanceButton != null)
        {
            fullScreenAdvanceButton.onClick.AddListener(OnAdvanceClicked);
        }

        if (skipButton != null)
        {
            skipButton.onClick.AddListener(OnSkipClicked);
        }

        if (!isPlaying && panelCanvasGroup != null)
        {
            panelCanvasGroup.alpha = 0f;
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
        }
    }

    private void OnDestroy()
    {
        if (fullScreenAdvanceButton != null)
        {
            fullScreenAdvanceButton.onClick.RemoveListener(OnAdvanceClicked);
        }

        if (skipButton != null)
        {
            skipButton.onClick.RemoveListener(OnSkipClicked);
        }
    }

    public bool ShouldPlayPrologue()
    {
        if (prologueLines == null || prologueLines.Length == 0)
        {
            return false;
        }

        return alwaysPlayPrologue || PlayerPrefs.GetInt(SeenPrefsKey, 0) == 0;
    }

    public static void ResetPrologueSeen()
    {
        PlayerPrefs.DeleteKey(SeenPrefsKey);
        PlayerPrefs.Save();
    }

    public void PlayPrologue(Action onComplete)
    {
        if (!ShouldPlayPrologue())
        {
            onComplete?.Invoke();
            return;
        }

        if (playRoutine != null)
        {
            StopCoroutine(playRoutine);
        }

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        playRoutine = StartCoroutine(PlayPrologueCoroutine(onComplete));
    }

    public void ForceStopAndHide()
    {
        if (playRoutine != null)
        {
            StopCoroutine(playRoutine);
            playRoutine = null;
        }

        isPlaying = false;
        advanceRequested = false;
        skipRequested = false;

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.alpha = 0f;
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
        }

        gameObject.SetActive(false);
    }

    private IEnumerator PlayPrologueCoroutine(Action onComplete)
    {
        isPlaying = true;
        advanceRequested = false;
        skipRequested = false;

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.alpha = 1f;
            panelCanvasGroup.interactable = true;
            panelCanvasGroup.blocksRaycasts = true;
        }

        if (continueHintText != null)
        {
            continueHintText.text = "點擊畫面任意處繼續";
            continueHintText.gameObject.SetActive(false);
        }

        for (int i = 0; i < prologueLines.Length; i++)
        {
            if (skipRequested) break;

            if (prologueBodyText != null)
            {
                prologueBodyText.text = prologueLines[i];
            }

            if (textCanvasGroup != null)
            {
                textCanvasGroup.alpha = 0f;
            }

            if (continueHintText != null)
            {
                continueHintText.gameObject.SetActive(false);
            }

            advanceRequested = false;

            // 0.35 秒平滑淡入（前 0.2 秒防誤觸，之後點擊先立刻補完淡入）
            float elapsed = 0f;
            float fadeDur = Mathf.Max(0.01f, lineFadeInDuration);
            while (elapsed < fadeDur)
            {
                if (skipRequested) break;

                elapsed += Time.deltaTime;
                if (elapsed < antiMisclickDelay)
                {
                    advanceRequested = false;
                }
                else if (ConsumeAdvanceInput())
                {
                    if (textCanvasGroup != null) textCanvasGroup.alpha = 1f;
                    break;
                }

                if (textCanvasGroup != null)
                {
                    textCanvasGroup.alpha = Mathf.Clamp01(elapsed / fadeDur);
                }

                yield return null;
            }

            if (skipRequested) break;

            if (textCanvasGroup != null)
            {
                textCanvasGroup.alpha = 1f;
            }

            // 確保至少經過 0.2 秒防誤觸保護
            while (elapsed < antiMisclickDelay && !skipRequested)
            {
                elapsed += Time.deltaTime;
                advanceRequested = false;
                yield return null;
            }

            if (skipRequested) break;

            if (continueHintText != null)
            {
                continueHintText.text = (i == prologueLines.Length - 1)
                    ? "點擊畫面任意處進入染墨前廳"
                    : "點擊畫面任意處繼續";
                continueHintText.gameObject.SetActive(true);
            }

            // 等待玩家點擊畫面任意處或按 Space / Return 進入下一句
            yield return null;
            advanceRequested = false;
            while (!skipRequested && !ConsumeAdvanceInput())
            {
                yield return null;
            }
        }

        // 記錄已看過標記（播完或跳過皆寫入）
        PlayerPrefs.SetInt(SeenPrefsKey, 1);
        PlayerPrefs.Save();

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.interactable = false;
            float fadeElapsed = 0f;
            float outDur = Mathf.Max(0.01f, panelFadeOutDuration);
            while (fadeElapsed < outDur)
            {
                fadeElapsed += Time.deltaTime;
                panelCanvasGroup.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(fadeElapsed / outDur));
                yield return null;
            }
            panelCanvasGroup.alpha = 0f;
            panelCanvasGroup.blocksRaycasts = false;
        }

        isPlaying = false;
        playRoutine = null;
        gameObject.SetActive(false);

        onComplete?.Invoke();
    }

    private void OnAdvanceClicked()
    {
        if (isPlaying)
        {
            advanceRequested = true;
        }
    }

    private void OnSkipClicked()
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
