using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 階段一 2D 預設戰鬥表現層實作。
/// 以明快俐落的微縮放與輕微震動回饋取代生硬瞬間跳字，並以序列鎖防止多重動畫重疊。
/// </summary>
public class BattlePresenter2D : MonoBehaviour, IBattlePresenter
{
    [Header("References")]
    [SerializeField] private UIManager uiManager;
    [SerializeField] private BossSubtitleBarController bossSubtitleBar;
    [SerializeField] private RectTransform playerHpFeedbackTarget;
    [SerializeField] private RectTransform bossHpFeedbackTarget;

    [Header("Resolution Banner Overlay (Click Anywhere to Dismiss)")]
    [SerializeField] private GameObject resolutionBannerOverlay;
    [SerializeField] private RectTransform resolutionBannerCard;
    [SerializeField] private Button resolutionFullScreenDismissButton;
    [SerializeField] private TMP_Text resolutionHeadlineText;
    [SerializeField] private TMP_Text resolutionDetailText;
    [SerializeField] private TMP_Text resolutionHintText;
    [SerializeField] private float resolutionAntiMisclickDelay = 0.25f;
    [SerializeField] private bool autoDismissResolution = false;
    [SerializeField] private float autoDismissDelay = 2.5f;
    [SerializeField] private Color winHeadlineColor = new Color(1.0f, 0.88f, 0.36f, 1f);
    [SerializeField] private Color loseHeadlineColor = new Color(1.0f, 0.32f, 0.34f, 1f);
    [SerializeField] private Color tieHeadlineColor = new Color(0.88f, 0.91f, 0.96f, 1f);

    [Header("Timing Settings")]
    [SerializeField] [Min(0.1f)] private float speedMultiplier = 1f;
    [SerializeField] private float dealStepInterval = 0.06f;
    [SerializeField] private float enemyAbilityDuration = 0.35f;
    [SerializeField] private float darkEyeRevealDuration = 0.35f;
    [SerializeField] private float itemUseDuration = 0.25f;
    [SerializeField] private float showdownRevealDuration = 0.35f;
    [SerializeField] private float resolutionDuration = 0.50f;

    private bool isSequenceRunning;
    private bool resolutionDismissRequested;

    /// <summary>
    /// 供 GameManager.CanPauseToLobby() 檢查目前是否有進行中的演出、結算橫幅或 Boss 字幕條。
    /// </summary>
    public bool IsBlockingInteraction =>
        isSequenceRunning ||
        (resolutionBannerOverlay != null && resolutionBannerOverlay.activeSelf) ||
        (bossSubtitleBar != null && bossSubtitleBar.gameObject.activeSelf);

    private void Awake()
    {
        if (resolutionFullScreenDismissButton != null)
        {
            resolutionFullScreenDismissButton.onClick.AddListener(OnResolutionDismissClicked);
        }

        if (resolutionBannerOverlay != null)
        {
            resolutionBannerOverlay.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (resolutionFullScreenDismissButton != null)
        {
            resolutionFullScreenDismissButton.onClick.RemoveListener(OnResolutionDismissClicked);
        }
    }

    private void OnResolutionDismissClicked()
    {
        resolutionDismissRequested = true;
    }

    /// <summary>
    /// 供報告演示 F9 跳轉安全收尾使用：立即中斷所有演出協程並關閉結算橫幅與 Boss 字幕條。
    /// </summary>
    public void AbortAllPresentationsForDemo()
    {
        StopAllCoroutines();
        isSequenceRunning = false;
        resolutionDismissRequested = false;

        if (resolutionBannerOverlay != null)
        {
            resolutionBannerOverlay.SetActive(false);
        }

        if (bossSubtitleBar != null)
        {
            bossSubtitleBar.StopAllCoroutines();
            bossSubtitleBar.gameObject.SetActive(false);
        }
    }

    private float Scaled(float baseSeconds)
    {
        return baseSeconds / Mathf.Max(0.1f, speedMultiplier);
    }

    private IEnumerator AcquirePresentationSlot()
    {
        while (isSequenceRunning)
        {
            yield return null;
        }
        isSequenceRunning = true;
    }

    public IEnumerator PlayBossIntroSequence(EnemyProfile profile, int playerHP, int bossHP)
    {
        if (bossSubtitleBar == null || profile == null || !profile.HasIntroDialogue)
        {
            yield break;
        }

        yield return AcquirePresentationSlot();
        try
        {
            yield return StartCoroutine(bossSubtitleBar.PlaySubtitleSequence(profile, playerHP, bossHP));
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayDealSequence(List<ICardView> playerViews, List<ICardView> communityViews, List<ICardView> enemyViews)
    {
        yield return AcquirePresentationSlot();
        try
        {
            List<ICardView> ordered = new List<ICardView>(9);
            if (playerViews != null) ordered.AddRange(playerViews);
            if (communityViews != null) ordered.AddRange(communityViews);
            if (enemyViews != null) ordered.AddRange(enemyViews);

            float stepTime = Scaled(dealStepInterval);
            for (int i = 0; i < ordered.Count; i++)
            {
                Transform tr = GetViewTransform(ordered[i]);
                if (tr != null)
                {
                    StartCoroutine(PunchScaleCoroutine(tr, 0.84f, 1.06f, stepTime * 1.4f));
                }
                yield return new WaitForSeconds(stepTime);
            }
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayFlipCardsSequence(List<ICardView> viewsToFlip)
    {
        if (viewsToFlip == null || viewsToFlip.Count == 0)
        {
            yield break;
        }

        yield return AcquirePresentationSlot();
        try
        {
            float stepTime = Scaled(dealStepInterval);
            for (int i = 0; i < viewsToFlip.Count; i++)
            {
                ICardView view = viewsToFlip[i];
                if (view == null || view.IsInked || view.IsRemoved) continue;

                yield return StartCoroutine(view.PlayFlipAnimation(true));
                Transform tr = GetViewTransform(view);
                if (tr != null)
                {
                    StartCoroutine(PunchScaleCoroutine(tr, 0.88f, 1.06f, stepTime * 1.5f));
                }
                yield return new WaitForSeconds(stepTime);
            }
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayEnemyAbilitySequence(string abilityName, List<ICardView> affectedViews, string message)
    {
        yield return AcquirePresentationSlot();
        try
        {
            if (!string.IsNullOrEmpty(message))
            {
                uiManager?.UpdatePhaseMsg(message);
            }

            float duration = Scaled(enemyAbilityDuration);
            if (affectedViews != null)
            {
                for (int i = 0; i < affectedViews.Count; i++)
                {
                    Transform tr = GetViewTransform(affectedViews[i]);
                    if (tr != null)
                    {
                        StartCoroutine(ShakeTransformCoroutine(tr, 10f, duration * 0.8f));
                    }
                }
            }

            yield return new WaitForSeconds(duration);
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayDarkEyeRevealSequence(List<ICardView> revealedEnemyViews, string message)
    {
        yield return AcquirePresentationSlot();
        try
        {
            if (!string.IsNullOrEmpty(message))
            {
                uiManager?.UpdatePhaseMsg(message);
            }

            float duration = Scaled(darkEyeRevealDuration);
            if (revealedEnemyViews != null)
            {
                for (int i = 0; i < revealedEnemyViews.Count; i++)
                {
                    ICardView view = revealedEnemyViews[i];
                    if (view == null) continue;
                    yield return StartCoroutine(view.PlayFlipAnimation(true));
                    Transform tr = GetViewTransform(view);
                    if (tr != null)
                    {
                        StartCoroutine(PunchScaleCoroutine(tr, 1.12f, 1.0f, duration * 0.75f));
                    }
                }
            }

            yield return new WaitForSeconds(duration * 0.65f);
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayItemUseSequence(ItemData item, List<ICardView> targetViews, string message)
    {
        yield return AcquirePresentationSlot();
        try
        {
            if (!string.IsNullOrEmpty(message))
            {
                uiManager?.UpdatePhaseMsg(message);
            }

            float duration = Scaled(itemUseDuration);
            if (targetViews != null)
            {
                for (int i = 0; i < targetViews.Count; i++)
                {
                    Transform tr = GetViewTransform(targetViews[i]);
                    if (tr != null)
                    {
                        StartCoroutine(PunchScaleCoroutine(tr, 1.10f, 1.0f, duration * 0.85f));
                    }
                }
            }

            yield return new WaitForSeconds(duration);
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayShowdownRevealSequence(List<ICardView> enemyViews)
    {
        yield return AcquirePresentationSlot();
        try
        {
            float duration = Scaled(showdownRevealDuration);
            yield return new WaitForSeconds(duration * 0.35f);

            if (enemyViews != null)
            {
                for (int i = 0; i < enemyViews.Count; i++)
                {
                    ICardView view = enemyViews[i];
                    if (view == null) continue;
                    if (!view.IsFaceUp)
                    {
                        yield return StartCoroutine(view.PlayFlipAnimation(true));
                        Transform tr = GetViewTransform(view);
                        if (tr != null)
                        {
                            StartCoroutine(PunchScaleCoroutine(tr, 1.10f, 1.0f, duration * 0.55f));
                        }
                    }
                }
            }

            yield return new WaitForSeconds(duration * 0.65f);
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayResolutionSequence(
        bool isPlayerWin,
        bool isTie,
        int finalDamage,
        string critLabel,
        List<string> enchantmentLogs,
        int playerHP,
        int enemyHP,
        string headlineOverride = null,
        string detailOverride = null)
    {
        yield return AcquirePresentationSlot();
        try
        {
            float duration = Scaled(resolutionDuration);

            // 1. 血量條震動／彈跳回饋
            if (!isTie && finalDamage > 0)
            {
                RectTransform hitTarget = isPlayerWin ? bossHpFeedbackTarget : playerHpFeedbackTarget;
                if (hitTarget != null)
                {
                    float strength = !string.IsNullOrEmpty(critLabel) ? 14f : 9f;
                    StartCoroutine(ShakeTransformCoroutine(hitTarget, strength, duration * 0.7f));
                    StartCoroutine(PunchScaleCoroutine(hitTarget, 1.16f, 1.0f, duration * 0.7f));
                }
            }

            // 2. 若未綁定大字結算橫幅，退回原本節奏等待
            if (resolutionBannerOverlay == null)
            {
                yield return new WaitForSeconds(duration);
                yield break;
            }

            // 3. 填入大字主標、牌型與烙印明細副標
            if (resolutionHeadlineText != null)
            {
                string headline = !string.IsNullOrWhiteSpace(headlineOverride)
                    ? headlineOverride
                    : (isTie
                        ? "雙方平手！不扣血"
                        : (isPlayerWin
                            ? (string.IsNullOrEmpty(critLabel) ? $"對手 -{finalDamage} HP！" : $"對手 -{finalDamage} HP！（{critLabel}）")
                            : $"你 -{finalDamage} HP"));
                resolutionHeadlineText.text = headline;
                resolutionHeadlineText.color = isTie ? tieHeadlineColor : (isPlayerWin ? winHeadlineColor : loseHeadlineColor);
            }

            if (resolutionDetailText != null)
            {
                if (!string.IsNullOrWhiteSpace(detailOverride))
                {
                    resolutionDetailText.text = detailOverride;
                }
                else
                {
                    string logStr = (enchantmentLogs != null && enchantmentLogs.Count > 0)
                        ? string.Join("｜", enchantmentLogs)
                        : $"目前血量：你 {playerHP} HP ／ 對手 {enemyHP} HP";
                    resolutionDetailText.text = logStr;
                }
            }

            if (resolutionHintText != null)
            {
                resolutionHintText.text = "點擊畫面任意處或按空白鍵繼續";
            }

            // 4. 顯示全螢幕結算橫幅並播放 0.15 秒彈性放大動畫（0.85 -> 1.05 -> 1.0）
            resolutionDismissRequested = false;
            resolutionBannerOverlay.SetActive(true);
            resolutionBannerOverlay.transform.SetAsLastSibling();

            if (resolutionBannerCard != null)
            {
                StartCoroutine(ElasticPopCoroutine(resolutionBannerCard, 0.85f, 1.05f, 0.15f));
            }

            // 5. 防誤觸保護：前 0.25 秒忽略點擊與按鍵輸入
            float guardTime = Mathf.Max(0f, resolutionAntiMisclickDelay);
            float guardElapsed = 0f;
            while (guardElapsed < guardTime)
            {
                guardElapsed += Time.deltaTime;
                resolutionDismissRequested = false;
                yield return null;
            }

            // 6. 等待玩家點擊畫面任意處或按 Space / Return（若啟用自動關閉則倒數結束）
            resolutionDismissRequested = false;
            float waitElapsed = 0f;
            while (!resolutionDismissRequested && !IsDismissKeyPressedThisFrame())
            {
                if (autoDismissResolution)
                {
                    waitElapsed += Time.deltaTime;
                    if (waitElapsed >= autoDismissDelay)
                    {
                        break;
                    }
                }
                yield return null;
            }

            resolutionDismissRequested = false;
            resolutionBannerOverlay.SetActive(false);
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    private static IEnumerator ElasticPopCoroutine(RectTransform target, float startScale, float overshootScale, float duration)
    {
        if (target == null || duration <= 0.001f) yield break;

        Vector3 baseScale = Vector3.one;
        float part1 = duration * 0.6f;
        float part2 = duration * 0.4f;
        float elapsed = 0f;

        while (elapsed < part1)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / part1);
            target.localScale = baseScale * Mathf.Lerp(startScale, overshootScale, t);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < part2)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / part2);
            target.localScale = baseScale * Mathf.Lerp(overshootScale, 1f, t);
            yield return null;
        }

        if (target != null)
        {
            target.localScale = baseScale;
        }
    }

    private static bool IsDismissKeyPressedThisFrame()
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

    private static Transform GetViewTransform(ICardView view)
    {
        return view is Component comp ? comp.transform : null;
    }

    private static IEnumerator PunchScaleCoroutine(Transform target, float startScale, float peakScale, float duration)
    {
        if (target == null || duration <= 0.001f) yield break;

        Vector3 originalScale = target.localScale;
        float half = duration * 0.5f;
        float elapsed = 0f;

        while (elapsed < half)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / half);
            float s = Mathf.Lerp(startScale, peakScale, t);
            target.localScale = originalScale * s;
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / half);
            float s = Mathf.Lerp(peakScale, 1f, t);
            target.localScale = originalScale * s;
            yield return null;
        }

        if (target != null)
        {
            target.localScale = originalScale;
        }
    }

    private static IEnumerator ShakeTransformCoroutine(Transform target, float amplitudePx, float duration)
    {
        if (target == null || duration <= 0.001f) yield break;

        RectTransform rt = target as RectTransform;
        Vector2 origAnchored = rt != null ? rt.anchoredPosition : Vector2.zero;
        Vector3 origLocal = target.localPosition;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            float offsetX = Mathf.Sin(elapsed * 55f) * amplitudePx * damper;
            if (rt != null)
            {
                rt.anchoredPosition = origAnchored + new Vector2(offsetX, 0f);
            }
            else
            {
                target.localPosition = origLocal + new Vector3(offsetX * 0.01f, 0f, 0f);
            }
            yield return null;
        }

        if (target != null)
        {
            if (rt != null) rt.anchoredPosition = origAnchored;
            else target.localPosition = origLocal;
        }
    }
}
