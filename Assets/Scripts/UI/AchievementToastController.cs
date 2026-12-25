using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 右上角成就解鎖彈出橫幅佇列控制器（掛載於常駐啟動的 AchievementToast_Banner）。
/// 當同一瞬間解鎖多項成就時，自動排隊依序滑入顯示，絕不互相覆蓋。
/// </summary>
public class AchievementToastController : MonoBehaviour
{
    [Header("Toast UI References")]
    [SerializeField] private RectTransform toastCardRect;
    [SerializeField] private CanvasGroup toastCanvasGroup;
    [SerializeField] private TMP_Text toastHeaderText;
    [SerializeField] private TMP_Text toastTitleText;
    [SerializeField] private TMP_Text toastDescText;

    [Header("Animation Settings")]
    [SerializeField] private float shownPosX = -28f;
    [SerializeField] private float hiddenPosX = 460f;
    [SerializeField] private float posY = -98f;
    [SerializeField] private float slideDuration = 0.25f;
    [SerializeField] private float holdDuration = 2.35f;

    private readonly Queue<AchievementDefinition> pendingToasts = new Queue<AchievementDefinition>();
    private Coroutine queueRoutine;

    private void OnEnable()
    {
        AchievementManager.OnAchievementUnlocked += EnqueueToast;
        HideCardImmediate();
    }

    private void OnDisable()
    {
        AchievementManager.OnAchievementUnlocked -= EnqueueToast;
        if (queueRoutine != null)
        {
            StopCoroutine(queueRoutine);
            queueRoutine = null;
        }
    }

    private void EnqueueToast(AchievementDefinition def)
    {
        pendingToasts.Enqueue(def);
        if (queueRoutine == null && gameObject.activeInHierarchy)
        {
            queueRoutine = StartCoroutine(ProcessToastQueueCoroutine());
        }
    }

    private IEnumerator ProcessToastQueueCoroutine()
    {
        while (pendingToasts.Count > 0)
        {
            AchievementDefinition def = pendingToasts.Dequeue();
            transform.SetAsLastSibling();

            if (toastHeaderText != null)
            {
                toastHeaderText.text = def.IsHidden ? "★ 解鎖隱藏成就 ★" : "★ 成就解鎖 ★";
            }

            if (toastTitleText != null)
            {
                toastTitleText.text = def.Title;
            }

            if (toastDescText != null)
            {
                toastDescText.text = def.Description;
            }

            if (toastCardRect != null)
            {
                toastCardRect.gameObject.SetActive(true);
            }

            // 滑入
            yield return StartCoroutine(AnimateSlide(hiddenPosX, shownPosX, 0f, 1f, slideDuration));

            // 停留
            yield return new WaitForSeconds(holdDuration);

            // 滑出
            yield return StartCoroutine(AnimateSlide(shownPosX, hiddenPosX, 1f, 0f, slideDuration));
        }

        HideCardImmediate();
        queueRoutine = null;
    }

    private IEnumerator AnimateSlide(float fromX, float toX, float fromAlpha, float toAlpha, float duration)
    {
        float dur = Mathf.Max(0.01f, duration);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
            if (toastCardRect != null)
            {
                toastCardRect.anchoredPosition = new Vector2(Mathf.Lerp(fromX, toX, t), posY);
            }
            if (toastCanvasGroup != null)
            {
                toastCanvasGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            }
            yield return null;
        }

        if (toastCardRect != null)
        {
            toastCardRect.anchoredPosition = new Vector2(toX, posY);
        }
        if (toastCanvasGroup != null)
        {
            toastCanvasGroup.alpha = toAlpha;
        }
    }

    private void HideCardImmediate()
    {
        if (toastCardRect != null)
        {
            toastCardRect.anchoredPosition = new Vector2(hiddenPosX, posY);
            toastCardRect.gameObject.SetActive(false);
        }

        if (toastCanvasGroup != null)
        {
            toastCanvasGroup.alpha = 0f;
        }
    }
}
