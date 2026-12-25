using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 階段 6/7 受限電影運鏡控制器（掛載於 Main Camera，僅在戰鬥中且無任何覆蓋彈窗時啟用）：
/// 1. 常駐極輕微滑鼠視差（Yaw ±3.5°、Pitch ±2°、位移 ±0.03m），絕不干擾點牌精準度。
/// 2. 按住滑鼠右鍵或 W 鍵：平滑抬頭環顧對面 Boss「墨」與天花板晃動吊燈（Pitch -24°、Yaw ±14°），放開後約 0.35s 回正；期間暫停 3D 卡牌射線防誤觸。
/// 3. 戰鬥關鍵微運鏡 API：PlayShowdownFocus(isCrit)、PlayDamageShake(intensity)、PlayBossGlance()。
/// </summary>
public class Table3DCameraController : MonoBehaviour
{
    [Header("Battle State & Blocking Overlays")]
    [SerializeField] private GameObject battlePanel;
    [SerializeField] private GameObject[] blockingOverlayPanels = new GameObject[0];
    [SerializeField] private GameObject lookUpHintObject;

    [Header("Base Framing Pose (Calibrated by Editor Tool)")]
    [SerializeField] private Vector3 baseWorldPosition = new Vector3(0.24f, 1.66f, -1.80f);
    [SerializeField] private Vector3 baseWorldEuler = new Vector3(31f, 0f, 0f);

    [Header("Idle Mouse Parallax")]
    [SerializeField] private float idleYawMax = 3.5f;
    [SerializeField] private float idlePitchMax = 2.0f;
    [SerializeField] private float idlePosShiftMax = 0.03f;
    [SerializeField] private float parallaxSmoothSpeed = 6.5f;

    [Header("Right-Click / W Look-Up Around Room")]
    [SerializeField] private float lookUpPitchOffset = -45f;
    [SerializeField] private float lookUpYawMax = 14f;
    [SerializeField] private float lookUpPitchFineMax = 6.0f;
    [SerializeField] private float lookUpEnterSpeed = 8.0f;
    [SerializeField] private float lookUpReturnSpeed = 9.5f; // 約 0.35s 絲滑回正

    [Header("Look-Up HUD Fade (Cinematic Immersion)")]
    [SerializeField] private CanvasGroup[] lookUpFadeHudGroups = new CanvasGroup[0];
    [SerializeField] private float lookUpHudMinAlpha = 0.12f;
    [SerializeField] private float lookUpHudFadeOutSpeed = 10f;
    [SerializeField] private float lookUpHudFadeInSpeed = 12f; // 放開後約 0.25s 平滑復原

    [Header("Cinematic Micro-Shot Settings")]
    [SerializeField] private float showdownPushDistance = 0.12f;
    [SerializeField] private float bossGlancePitchOffset = -5.0f;
    [SerializeField] private float bossGlanceHoldDuration = 0.35f;

    public bool IsLookingUp { get; private set; }

    private Vector3 currentPosOffset;
    private float currentYaw;
    private float currentPitchOffset;
    private float currentHudAlpha = 1f;

    // 微運鏡疊加狀態
    private float focusPushOffset;
    private float glancePitchOffset;
    private Vector3 shakePosOffset;
    private float shakeRollOffset;

    private Coroutine focusRoutine;
    private Coroutine glanceRoutine;
    private Coroutine shakeRoutine;

    private void Awake()
    {
        ApplyPoseImmediate();
    }

    private void OnDisable()
    {
        ResetOffsetsImmediate();
    }

    /// <summary>
    /// 供 Editor 工具更新基準機位後同步快取。
    /// </summary>
    public void SetBasePose(Vector3 pos, Vector3 euler)
    {
        baseWorldPosition = pos;
        baseWorldEuler = euler;
        ApplyPoseImmediate();
    }

    private void LateUpdate()
    {
        bool canInteract = CanRunInteractiveCamera();

        if (lookUpHintObject != null && lookUpHintObject.activeSelf != canInteract)
        {
            lookUpHintObject.SetActive(canInteract);
        }

        if (!canInteract)
        {
            if (IsLookingUp || currentYaw != 0f || currentPitchOffset != 0f || currentPosOffset.sqrMagnitude > 0.000001f || currentHudAlpha < 0.999f)
            {
                ResetOffsetsImmediate();
            }
            return;
        }

        float dt = Time.deltaTime;
        bool holdingLookUp = IsLookUpInputHeld();
        IsLookingUp = holdingLookUp;

        UpdateHudFade(holdingLookUp, dt);

        Vector2 normMouse = GetNormalizedMouseOffset(); // (-1..1, -1..1)

        float targetYaw = holdingLookUp
            ? normMouse.x * lookUpYawMax
            : normMouse.x * idleYawMax;

        float targetPitch = holdingLookUp
            ? lookUpPitchOffset - normMouse.y * lookUpPitchFineMax
            : -normMouse.y * idlePitchMax;

        Vector3 targetPosShift = holdingLookUp
            ? new Vector3(normMouse.x * 0.05f, -0.02f, 0.04f)
            : new Vector3(normMouse.x * idlePosShiftMax, normMouse.y * (idlePosShiftMax * 0.55f), 0f);

        float rotSpeed = holdingLookUp ? lookUpEnterSpeed : lookUpReturnSpeed;
        float smoothRot = 1f - Mathf.Exp(-rotSpeed * dt);
        float smoothPos = 1f - Mathf.Exp(-parallaxSmoothSpeed * dt);

        currentYaw = Mathf.Lerp(currentYaw, targetYaw, smoothRot);
        currentPitchOffset = Mathf.Lerp(currentPitchOffset, targetPitch, smoothRot);
        currentPosOffset = Vector3.Lerp(currentPosOffset, targetPosShift, smoothPos);

        ApplyComposedPose();
    }

    private bool CanRunInteractiveCamera()
    {
        if (battlePanel == null || !battlePanel.activeInHierarchy)
        {
            return false;
        }

        if (blockingOverlayPanels != null)
        {
            for (int i = 0; i < blockingOverlayPanels.Length; i++)
            {
                GameObject overlay = blockingOverlayPanels[i];
                if (overlay != null && overlay.activeInHierarchy)
                {
                    return false;
                }
            }
        }

        return true;
    }

    public void ResetOffsetsImmediate()
    {
        StopCinematicCoroutines();
        IsLookingUp = false;
        currentYaw = 0f;
        currentPitchOffset = 0f;
        currentPosOffset = Vector3.zero;
        focusPushOffset = 0f;
        glancePitchOffset = 0f;
        shakePosOffset = Vector3.zero;
        shakeRollOffset = 0f;
        RestoreHudImmediate();
        ApplyPoseImmediate();
    }

    private void UpdateHudFade(bool holdingLookUp, float dt)
    {
        if (lookUpFadeHudGroups == null || lookUpFadeHudGroups.Length == 0) return;

        float targetAlpha = holdingLookUp ? lookUpHudMinAlpha : 1f;
        float speed = holdingLookUp ? lookUpHudFadeOutSpeed : lookUpHudFadeInSpeed;
        float smooth = 1f - Mathf.Exp(-speed * dt);
        currentHudAlpha = Mathf.Lerp(currentHudAlpha, targetAlpha, smooth);
        if (Mathf.Abs(currentHudAlpha - targetAlpha) < 0.005f)
        {
            currentHudAlpha = targetAlpha;
        }

        bool allowRaycasts = !holdingLookUp;
        for (int i = 0; i < lookUpFadeHudGroups.Length; i++)
        {
            CanvasGroup cg = lookUpFadeHudGroups[i];
            if (cg == null) continue;
            cg.alpha = currentHudAlpha;
            cg.blocksRaycasts = allowRaycasts;
        }
    }

    private void RestoreHudImmediate()
    {
        currentHudAlpha = 1f;
        if (lookUpFadeHudGroups == null) return;
        for (int i = 0; i < lookUpFadeHudGroups.Length; i++)
        {
            CanvasGroup cg = lookUpFadeHudGroups[i];
            if (cg == null) continue;
            cg.alpha = 1f;
            cg.blocksRaycasts = true;
        }
    }

    private void ApplyPoseImmediate()
    {
        transform.position = baseWorldPosition;
        transform.rotation = Quaternion.Euler(baseWorldEuler);
    }

    private void ApplyComposedPose()
    {
        Quaternion baseRot = Quaternion.Euler(baseWorldEuler);
        Vector3 forward = baseRot * Vector3.forward;

        Vector3 composedPos = baseWorldPosition + currentPosOffset + forward * focusPushOffset + shakePosOffset;
        Vector3 composedEuler = new Vector3(
            baseWorldEuler.x + currentPitchOffset + glancePitchOffset,
            baseWorldEuler.y + currentYaw,
            baseWorldEuler.z + shakeRollOffset);

        transform.position = composedPos;
        transform.rotation = Quaternion.Euler(composedEuler);
    }

    #region Cinematic Micro-Shot APIs

    /// <summary>
    /// 開牌結算微推鏡（約 0.12m），玩家觸發大牌暴擊（葫蘆以上）額外疊加 0.18s 短促微震動。
    /// </summary>
    public void PlayShowdownFocus(bool isCrit)
    {
        if (!gameObject.activeInHierarchy) return;
        if (focusRoutine != null) StopCoroutine(focusRoutine);
        focusRoutine = StartCoroutine(ShowdownFocusCoroutine(isCrit));
    }

    /// <summary>
    /// 玩家或 Boss 扣血瞬間的輕微震鏡回饋。
    /// </summary>
    public void PlayDamageShake(float intensity)
    {
        if (!gameObject.activeInHierarchy) return;
        if (shakeRoutine != null) StopCoroutine(shakeRoutine);
        shakeRoutine = StartCoroutine(DamageShakeCoroutine(Mathf.Clamp(intensity, 0.2f, 2.0f), 0.20f));
    }

    /// <summary>
    /// Boss 發動能力（墨蝕／追視／偽相）時鏡頭短暫微上抬約 5°（0.35s）後回落，不拖慢節奏。
    /// </summary>
    public void PlayBossGlance()
    {
        if (!gameObject.activeInHierarchy) return;
        if (glanceRoutine != null) StopCoroutine(glanceRoutine);
        glanceRoutine = StartCoroutine(BossGlanceCoroutine());
    }

    private IEnumerator ShowdownFocusCoroutine(bool isCrit)
    {
        float inDur = 0.14f;
        float holdDur = isCrit ? 0.22f : 0.16f;
        float outDur = 0.28f;

        float elapsed = 0f;
        while (elapsed < inDur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / inDur);
            focusPushOffset = Mathf.Lerp(0f, showdownPushDistance, 1f - Mathf.Pow(1f - t, 3f));
            yield return null;
        }

        if (isCrit)
        {
            if (shakeRoutine != null) StopCoroutine(shakeRoutine);
            shakeRoutine = StartCoroutine(DamageShakeCoroutine(1.25f, 0.18f));
        }

        yield return new WaitForSeconds(holdDur);

        elapsed = 0f;
        float startPush = focusPushOffset;
        while (elapsed < outDur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / outDur);
            focusPushOffset = Mathf.Lerp(startPush, 0f, t * t * (3f - 2f * t));
            yield return null;
        }

        focusPushOffset = 0f;
        focusRoutine = null;
    }

    private IEnumerator BossGlanceCoroutine()
    {
        float inDur = 0.12f;
        float outDur = 0.22f;

        float elapsed = 0f;
        while (elapsed < inDur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / inDur);
            glancePitchOffset = Mathf.Lerp(0f, bossGlancePitchOffset, t);
            yield return null;
        }

        yield return new WaitForSeconds(bossGlanceHoldDuration);

        elapsed = 0f;
        float startVal = glancePitchOffset;
        while (elapsed < outDur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / outDur);
            glancePitchOffset = Mathf.Lerp(startVal, 0f, t);
            yield return null;
        }

        glancePitchOffset = 0f;
        glanceRoutine = null;
    }

    private IEnumerator DamageShakeCoroutine(float intensity, float duration)
    {
        float elapsed = 0f;
        float maxPos = 0.018f * intensity;
        float maxRoll = 0.95f * intensity;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            float sx = Mathf.Sin(elapsed * 72f) * maxPos * damper;
            float sy = Mathf.Cos(elapsed * 59f) * maxPos * 0.65f * damper;
            shakePosOffset = new Vector3(sx, sy, 0f);
            shakeRollOffset = Mathf.Sin(elapsed * 64f) * maxRoll * damper;
            yield return null;
        }

        shakePosOffset = Vector3.zero;
        shakeRollOffset = 0f;
        shakeRoutine = null;
    }

    private void StopCinematicCoroutines()
    {
        if (focusRoutine != null) { StopCoroutine(focusRoutine); focusRoutine = null; }
        if (glanceRoutine != null) { StopCoroutine(glanceRoutine); glanceRoutine = null; }
        if (shakeRoutine != null) { StopCoroutine(shakeRoutine); shakeRoutine = null; }
    }

    #endregion

    #region Dual Input System Wrappers (Consistent with BattlePresenter3D)

    private static bool IsLookUpInputHeld()
    {
#if ENABLE_INPUT_SYSTEM
        bool rightMouse = Mouse.current != null && Mouse.current.rightButton.isPressed;
        bool wKey = Keyboard.current != null && Keyboard.current.wKey.isPressed;
        return rightMouse || wKey;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButton(1) || Input.GetKey(KeyCode.W);
#else
        return false;
#endif
    }

    private static Vector2 GetNormalizedMouseOffset()
    {
        Vector2 screenPos;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null) return Vector2.zero;
        screenPos = Mouse.current.position.ReadValue();
#elif ENABLE_LEGACY_INPUT_MANAGER
        screenPos = Input.mousePosition;
#else
        return Vector2.zero;
#endif

        float w = Mathf.Max(1f, Screen.width);
        float h = Mathf.Max(1f, Screen.height);
        float nx = Mathf.Clamp((screenPos.x / w) * 2f - 1f, -1f, 1f);
        float ny = Mathf.Clamp((screenPos.y / h) * 2f - 1f, -1f, 1f);
        return new Vector2(nx, ny);
    }

    #endregion
}
