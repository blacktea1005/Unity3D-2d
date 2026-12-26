using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 階段 7 輕量 Boss「墨」非阻塞暗黑字幕條控制器（掛載於 SampleScene_3D -> BattlePanel -> BossDialogue_Panel）：
/// - 僅於 Boss「墨」給予玩家「墨的擦拭布」時，於畫面上方靠近 Boss 的位置平滑浮現台詞。
/// - 全程 blocksRaycasts = false、interactable = false，絕不阻擋玩家點擊卡牌、道具或操作按鈕。
/// - 若重複觸發，安全中斷舊協程並立即重設淡入，絕不重疊。
/// </summary>
public class BossDialogueController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private GameManager gameManager;

    [Header("Speaker & InkCloth Dialogue (Inspector Editable)")]
    [SerializeField] private string speakerName = "墨";

    [SerializeField, TextArea(2, 3)]
    private string grantInkClothLine = "「看不清底牌了？拿去擦吧……別輸得太難看。」";

    [Header("Non-Blocking Fade Timing")]
    [SerializeField] private float fadeInDuration = 0.25f;
    [SerializeField] private float holdDuration = 2.8f;
    [SerializeField] private float fadeOutDuration = 0.40f;

    private Coroutine displayRoutine;
    private bool subscribed;

    private void Awake()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }
        HideImmediate();
    }

    private void OnEnable()
    {
        TrySubscribe();
    }

    private void Start()
    {
        TrySubscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
        HideImmediate();
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void TrySubscribe()
    {
        if (subscribed) return;
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        if (gm == null) return;

        gameManager = gm;
        gm.OnInkClothGranted += HandleInkClothGranted;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        if (gameManager != null)
        {
            gameManager.OnInkClothGranted -= HandleInkClothGranted;
        }
        subscribed = false;
    }

    private void HandleInkClothGranted()
    {
        ShowLine(grantInkClothLine, speakerName);
    }

    public void ShowLine(string line, string overrideSpeaker = null)
    {
        if (string.IsNullOrWhiteSpace(line) || !gameObject.activeInHierarchy)
        {
            return;
        }

        if (speakerText != null)
        {
            speakerText.text = string.IsNullOrWhiteSpace(overrideSpeaker) ? speakerName : overrideSpeaker;
        }

        if (dialogueText != null)
        {
            dialogueText.text = line;
        }

        if (displayRoutine != null)
        {
            StopCoroutine(displayRoutine);
            displayRoutine = null;
        }

        displayRoutine = StartCoroutine(DisplayLineCoroutine());
    }

    public void HideImmediate()
    {
        if (displayRoutine != null)
        {
            StopCoroutine(displayRoutine);
            displayRoutine = null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
    }

    private IEnumerator DisplayLineCoroutine()
    {
        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        // 1. 平滑淡入（0.25s）
        float inDur = Mathf.Max(0.05f, fadeInDuration);
        float startAlpha = canvasGroup != null ? canvasGroup.alpha : 0f;
        float elapsed = 0f;
        while (elapsed < inDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / inDur);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, t * t * (3f - 2f * t));
            }
            yield return null;
        }
        if (canvasGroup != null) canvasGroup.alpha = 1f;

        // 2. 停留閱讀（2.8s，不阻塞任何操作）
        float holdElapsed = 0f;
        float hold = Mathf.Max(0.2f, holdDuration);
        while (holdElapsed < hold)
        {
            holdElapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        // 3. 自動平滑淡出（0.40s）
        float outDur = Mathf.Max(0.05f, fadeOutDuration);
        elapsed = 0f;
        while (elapsed < outDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / outDur);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.Lerp(1f, 0f, t * t * (3f - 2f * t));
            }
            yield return null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
        }
        displayRoutine = null;
    }
}
