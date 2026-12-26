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
    [SerializeField] private GameObject startMenuPanel;
    [SerializeField] private GameObject battlePanel;
    [SerializeField] private GameObject[] blockingOverlayPanels = new GameObject[0];
    [SerializeField] private GameObject lookUpHintObject;

    [Header("Base Framing Pose (Calibrated by Editor Tool)")]
    [SerializeField] private Vector3 baseWorldPosition = new Vector3(0.24f, 1.74f, -1.96f);
    [SerializeField] private Vector3 baseWorldEuler = new Vector3(27f, 0f, 0f);
    [SerializeField] private float baseFov = 40f;

    [Header("Start Menu Idle Orbit & Sit-Down Transition")]
    [SerializeField] private Vector3 menuOrbitBasePosition = new Vector3(1.12f, 2.34f, -2.58f);
    [SerializeField] private Vector3 menuOrbitBaseEuler = new Vector3(33.5f, -20.5f, 0f);
    [SerializeField] private float menuOrbitBaseFov = 42f;
    [SerializeField] private float menuOrbitPosAmplitudeX = 0.22f;
    [SerializeField] private float menuOrbitYawAmplitude = 4.0f;
    [SerializeField] private float menuOrbitPitchAmplitude = 0.9f;
    [SerializeField] private float menuOrbitSpeed = 0.34f;
    [SerializeField] private float sitDownTransitionDuration = 1.2f;
    [SerializeField] private float returnToMenuTransitionDuration = 0.85f;

    [Header("Idle Mouse Micro-Parallax")]
    [SerializeField] private float idleYawMax = 1.5f;
    [SerializeField] private float idlePitchMax = 0.8f;
    [SerializeField] private float idlePosShiftMax = 0.015f;
    [SerializeField] private float parallaxSmoothSpeed = 6.0f;

    [Header("Right-Click / W Look-Up Around Room")]
    [SerializeField] private float lookUpPitchOffset = -41f;
    [SerializeField] private float lookUpYawMax = 14f;
    [SerializeField] private float lookUpPitchFineMax = 6.0f;
    [SerializeField] private float lookUpEnterSpeed = 8.0f;
    [SerializeField] private float lookUpReturnSpeed = 9.5f; // 約 0.35s 絲滑回正

    [Header("Look-Up HUD Fade (Cinematic Immersion)")]
    [SerializeField] private CanvasGroup[] lookUpFadeHudGroups = new CanvasGroup[0];
    [SerializeField] private float lookUpHudMinAlpha = 0.12f;
    [SerializeField] private float lookUpHudFadeOutSpeed = 10f;
    [SerializeField] private float lookUpHudFadeInSpeed = 12f; // 放開後約 0.25s 平滑復原

    [Header("Cinematic Micro-Shot & Shake Settings")]
    [SerializeField] private float showdownFovOffset = -3.5f;
    [SerializeField] private float showdownHoldPushZ = 0.07f;
    [SerializeField] private float showdownPushSmoothSpeed = 5.5f;
    [SerializeField] private float showdownPushDistance = 0.10f;
    [SerializeField] private float raisePulsePushDistance = 0.035f;
    [SerializeField] private float raisePulseFovOffset = -1.0f;
    [SerializeField] private float bossGlancePitchOffset = -5.0f;
    [SerializeField] private float bossGlanceHoldDuration = 0.35f;
    [SerializeField] private float shakePosAmplitude = 0.016f;
    [SerializeField] private float shakeRollAmplitude = 0.85f;
    [SerializeField] private float shakeNoiseFrequency = 26f;

    public enum CameraViewMode
    {
        Seated = 0,
        MenuIdle = 1,
        TransitionToSeat = 2,
        TransitionToMenu = 3
    }

    public bool IsLookingUp { get; private set; }
    public bool IsTransitioning => currentMode == CameraViewMode.TransitionToSeat || currentMode == CameraViewMode.TransitionToMenu;
    public float SitDownTransitionDuration => sitDownTransitionDuration;

    private Camera managedCamera;
    private CameraViewMode currentMode = CameraViewMode.Seated;
    private float modeTransitionElapsed;
    private float modeTransitionDuration = 1.2f;
    private Vector3 transStartPos;
    private Quaternion transStartRot = Quaternion.identity;
    private float transStartFov = 40f;
    private System.Action onSitDownCompleted;

    private Vector3 currentPosOffset;
    private float currentYaw;
    private float currentPitchOffset;
    private float currentHudAlpha = 1f;

    // 微運鏡疊加狀態（全部以 Additive Offset 疊加在基準值上，歸位絕不漂移）
    private bool showdownPushActive;
    private float currentShowdownFovOffset;
    private float currentShowdownHoldZ;
    private float focusPushOffset;
    private float pulseFovOffset;
    private float glancePitchOffset;
    private Vector3 shakePosOffset;
    private float shakeRollOffset;
    private float shakeSeed;

    private Coroutine focusRoutine;
    private Coroutine raisePulseRoutine;
    private Coroutine glanceRoutine;
    private Coroutine shakeRoutine;

    private void Awake()
    {
        managedCamera = GetComponent<Camera>();
        if (managedCamera != null && managedCamera.fieldOfView > 1f)
        {
            baseFov = managedCamera.fieldOfView;
        }
        shakeSeed = Random.Range(1f, 97f);

        if (startMenuPanel != null && startMenuPanel.activeInHierarchy)
        {
            currentMode = CameraViewMode.MenuIdle;
            ApplyMenuOrbitPoseImmediate();
        }
        else
        {
            currentMode = CameraViewMode.Seated;
            ApplyPoseImmediate();
        }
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

    /// <summary>
    /// 切換至主選單待機巡航視角（首次開局設 instant=true 立即定位，返回大廳設 instant=false 平滑滑回）。
    /// </summary>
    public void EnterMenuMode(bool instant = false)
    {
        StopCinematicCoroutines();
        onSitDownCompleted = null;
        IsLookingUp = false;
        showdownPushActive = false;
        currentYaw = 0f;
        currentPitchOffset = 0f;
        currentPosOffset = Vector3.zero;
        currentShowdownFovOffset = 0f;
        currentShowdownHoldZ = 0f;
        focusPushOffset = 0f;
        pulseFovOffset = 0f;
        glancePitchOffset = 0f;
        shakePosOffset = Vector3.zero;
        shakeRollOffset = 0f;
        RestoreHudImmediate();

        if (instant || !gameObject.activeInHierarchy || returnToMenuTransitionDuration <= 0.05f)
        {
            currentMode = CameraViewMode.MenuIdle;
            ApplyMenuOrbitPoseImmediate();
            return;
        }

        transStartPos = transform.position;
        transStartRot = transform.rotation;
        transStartFov = managedCamera != null ? managedCamera.fieldOfView : baseFov;
        modeTransitionElapsed = 0f;
        modeTransitionDuration = Mathf.Max(0.2f, returnToMenuTransitionDuration);
        currentMode = CameraViewMode.TransitionToMenu;
    }

    /// <summary>
    /// 玩家點擊「坐上牌桌」時，從主選單斜上方巡航視角以 EaseInOutCubic 平滑滑入第一人稱坐桌基準視角。
    /// </summary>
    public void PlaySitDownTransition(System.Action onCompleted = null)
    {
        StopCinematicCoroutines();
        IsLookingUp = false;
        showdownPushActive = false;
        currentYaw = 0f;
        currentPitchOffset = 0f;
        currentPosOffset = Vector3.zero;
        currentShowdownFovOffset = 0f;
        currentShowdownHoldZ = 0f;
        focusPushOffset = 0f;
        pulseFovOffset = 0f;
        glancePitchOffset = 0f;
        shakePosOffset = Vector3.zero;
        shakeRollOffset = 0f;

        if (!gameObject.activeInHierarchy || sitDownTransitionDuration <= 0.05f)
        {
            currentMode = CameraViewMode.Seated;
            ApplyPoseImmediate();
            onCompleted?.Invoke();
            return;
        }

        transStartPos = transform.position;
        transStartRot = transform.rotation;
        transStartFov = managedCamera != null ? managedCamera.fieldOfView : menuOrbitBaseFov;
        modeTransitionElapsed = 0f;
        modeTransitionDuration = Mathf.Max(0.25f, sitDownTransitionDuration);
        onSitDownCompleted = onCompleted;
        currentMode = CameraViewMode.TransitionToSeat;
    }

    private void ComputeMenuOrbitPose(out Vector3 pos, out Quaternion rot, out float fov)
    {
        float t = Time.unscaledTime * menuOrbitSpeed;
        float sway = Mathf.Sin(t);
        float pitchWave = Mathf.Sin(t * 0.7f + 0.8f);

        pos = menuOrbitBasePosition + new Vector3(sway * menuOrbitPosAmplitudeX, 0f, 0f);
        Vector3 euler = new Vector3(
            menuOrbitBaseEuler.x + pitchWave * menuOrbitPitchAmplitude,
            menuOrbitBaseEuler.y + sway * menuOrbitYawAmplitude,
            menuOrbitBaseEuler.z);
        rot = Quaternion.Euler(euler);
        fov = menuOrbitBaseFov;
    }

    private void ApplyMenuOrbitPoseImmediate()
    {
        ComputeMenuOrbitPose(out Vector3 pos, out Quaternion rot, out float fov);
        transform.position = pos;
        transform.rotation = rot;
        if (managedCamera != null)
        {
            managedCamera.fieldOfView = fov;
        }
    }

    private static float EaseInOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f
            ? 4f * t * t * t
            : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }

    private void LateUpdate()
    {
        float unscaledDt = Time.unscaledDeltaTime;

        // 1. 「坐上牌桌」一鏡到底平滑運鏡過渡
        if (currentMode == CameraViewMode.TransitionToSeat)
        {
            IsLookingUp = false;
            if (lookUpHintObject != null && lookUpHintObject.activeSelf) lookUpHintObject.SetActive(false);

            modeTransitionElapsed += unscaledDt;
            float rawT = Mathf.Clamp01(modeTransitionElapsed / modeTransitionDuration);
            float eased = EaseInOutCubic(rawT);

            transform.position = Vector3.Lerp(transStartPos, baseWorldPosition, eased);
            transform.rotation = Quaternion.Slerp(transStartRot, Quaternion.Euler(baseWorldEuler), eased);
            if (managedCamera != null)
            {
                managedCamera.fieldOfView = Mathf.Lerp(transStartFov, baseFov, eased);
            }

            if (rawT >= 1f)
            {
                currentMode = CameraViewMode.Seated;
                ApplyPoseImmediate();
                System.Action cb = onSitDownCompleted;
                onSitDownCompleted = null;
                cb?.Invoke();
            }
            return;
        }

        // 2. 「返回大廳」平滑退回主選單巡航視角
        if (currentMode == CameraViewMode.TransitionToMenu)
        {
            IsLookingUp = false;
            if (lookUpHintObject != null && lookUpHintObject.activeSelf) lookUpHintObject.SetActive(false);

            modeTransitionElapsed += unscaledDt;
            float rawT = Mathf.Clamp01(modeTransitionElapsed / modeTransitionDuration);
            float eased = EaseInOutCubic(rawT);

            ComputeMenuOrbitPose(out Vector3 targetPos, out Quaternion targetRot, out float targetFov);
            transform.position = Vector3.Lerp(transStartPos, targetPos, eased);
            transform.rotation = Quaternion.Slerp(transStartRot, targetRot, eased);
            if (managedCamera != null)
            {
                managedCamera.fieldOfView = Mathf.Lerp(transStartFov, targetFov, eased);
            }

            if (rawT >= 1f)
            {
                currentMode = CameraViewMode.MenuIdle;
            }
            return;
        }

        // 3. 主選單待機巡航模式（StartMenuPanel 開啟時自動維持緩慢左右擺動，停用戰鬥視差與右鍵抬頭）
        bool menuOpen = startMenuPanel != null && startMenuPanel.activeInHierarchy;
        if (currentMode == CameraViewMode.MenuIdle || menuOpen)
        {
            if (menuOpen)
            {
                currentMode = CameraViewMode.MenuIdle;
                IsLookingUp = false;
                if (lookUpHintObject != null && lookUpHintObject.activeSelf) lookUpHintObject.SetActive(false);
                UpdateHudFade(false, Time.deltaTime);
                ApplyMenuOrbitPoseImmediate();
                return;
            }
            else
            {
                currentMode = CameraViewMode.Seated;
            }
        }

        float dt = Time.deltaTime;
        bool inBattle = battlePanel != null && battlePanel.activeInHierarchy;
        bool canInteract = CanRunInteractiveCamera();

        if (lookUpHintObject != null && lookUpHintObject.activeSelf != canInteract)
        {
            lookUpHintObject.SetActive(canInteract);
        }

        // 開牌推近（FOV 縮小 + Z 軸微前推）在戰鬥內持續平滑過渡；離開戰鬥立刻平滑退回
        float targetShowdownFov = (inBattle && showdownPushActive) ? showdownFovOffset : 0f;
        float targetShowdownZ = (inBattle && showdownPushActive) ? showdownHoldPushZ : 0f;
        float pushSmooth = 1f - Mathf.Exp(-showdownPushSmoothSpeed * dt);
        currentShowdownFovOffset = Mathf.Lerp(currentShowdownFovOffset, targetShowdownFov, pushSmooth);
        currentShowdownHoldZ = Mathf.Lerp(currentShowdownHoldZ, targetShowdownZ, pushSmooth);

        if (!canInteract)
        {
            // 開啟地圖、商店、規則、成就、暫停或結算橫幅時，平滑將滑鼠微視差歸零，但保留結算推近與震鏡演出
            IsLookingUp = false;
            UpdateHudFade(false, dt);

            float returnSmooth = 1f - Mathf.Exp(-lookUpReturnSpeed * dt);
            currentYaw = Mathf.Lerp(currentYaw, 0f, returnSmooth);
            currentPitchOffset = Mathf.Lerp(currentPitchOffset, 0f, returnSmooth);
            currentPosOffset = Vector3.Lerp(currentPosOffset, Vector3.zero, returnSmooth);

            if (!inBattle)
            {
                showdownPushActive = false;
            }

            ApplyComposedPose();
            return;
        }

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
        showdownPushActive = false;
        currentYaw = 0f;
        currentPitchOffset = 0f;
        currentPosOffset = Vector3.zero;
        currentShowdownFovOffset = 0f;
        currentShowdownHoldZ = 0f;
        focusPushOffset = 0f;
        pulseFovOffset = 0f;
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
        if (managedCamera != null)
        {
            managedCamera.fieldOfView = baseFov;
        }
    }

    private void ApplyComposedPose()
    {
        Quaternion baseRot = Quaternion.Euler(baseWorldEuler);
        Vector3 forward = baseRot * Vector3.forward;

        Vector3 composedPos = baseWorldPosition + currentPosOffset + forward * (currentShowdownHoldZ + focusPushOffset) + shakePosOffset;
        Vector3 composedEuler = new Vector3(
            baseWorldEuler.x + currentPitchOffset + glancePitchOffset,
            baseWorldEuler.y + currentYaw,
            baseWorldEuler.z + shakeRollOffset);

        transform.position = composedPos;
        transform.rotation = Quaternion.Euler(composedEuler);

        if (managedCamera != null)
        {
            managedCamera.fieldOfView = Mathf.Clamp(baseFov + currentShowdownFovOffset + pulseFovOffset, 24f, 65f);
        }
    }

    #region Cinematic Micro-Shot APIs

    /// <summary>
    /// 開牌結算推近切換：進入開牌翻牌階段設 true（FOV 縮小 3.5° ＋ Z 軸微前推），下一手發牌設 false 平滑退回基準視角。
    /// </summary>
    public void SetShowdownPushActive(bool active)
    {
        showdownPushActive = active;
    }

    /// <summary>
    /// 加注瞬間的短促前頓與微震，呼應命火蠟燭竄高與燃焰音效張力。
    /// </summary>
    public void PlayRaisePulse()
    {
        if (!gameObject.activeInHierarchy) return;
        if (raisePulseRoutine != null) StopCoroutine(raisePulseRoutine);
        raisePulseRoutine = StartCoroutine(RaisePulseCoroutine());
        PlayShake(0.38f, 0.15f);
    }

    /// <summary>
    /// 開牌結算微推鏡強調，玩家觸發大牌暴擊（葫蘆／同花／四條／同花順）額外疊加俐落衝擊微震。
    /// </summary>
    public void PlayShowdownFocus(bool isCrit)
    {
        if (!gameObject.activeInHierarchy) return;
        if (focusRoutine != null) StopCoroutine(focusRoutine);
        focusRoutine = StartCoroutine(ShowdownFocusCoroutine(isCrit));
    }

    /// <summary>
    /// Perlin Noise 阻尼衰減微震 API（克制不頭暈，供扣血／蠟燭熄滅／大牌暴擊呼叫）。
    /// </summary>
    public void PlayShake(float intensity, float duration = 0.22f)
    {
        if (!gameObject.activeInHierarchy) return;
        if (shakeRoutine != null) StopCoroutine(shakeRoutine);
        shakeRoutine = StartCoroutine(DamageShakeCoroutine(Mathf.Clamp(intensity, 0.15f, 2.0f), Mathf.Clamp(duration, 0.08f, 0.55f)));
    }

    /// <summary>
    /// 相容舊呼叫入口，轉發至 PlayShake。
    /// </summary>
    public void PlayDamageShake(float intensity)
    {
        PlayShake(intensity, 0.20f);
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
            PlayShake(1.20f, 0.24f);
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

    private IEnumerator RaisePulseCoroutine()
    {
        float inDur = 0.10f;
        float outDur = 0.22f;

        float elapsed = 0f;
        while (elapsed < inDur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / inDur);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            focusPushOffset = Mathf.Lerp(0f, raisePulsePushDistance, eased);
            pulseFovOffset = Mathf.Lerp(0f, raisePulseFovOffset, eased);
            yield return null;
        }

        elapsed = 0f;
        float startPush = focusPushOffset;
        float startFov = pulseFovOffset;
        while (elapsed < outDur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / outDur);
            float eased = t * t * (3f - 2f * t);
            focusPushOffset = Mathf.Lerp(startPush, 0f, eased);
            pulseFovOffset = Mathf.Lerp(startFov, 0f, eased);
            yield return null;
        }

        focusPushOffset = 0f;
        pulseFovOffset = 0f;
        raisePulseRoutine = null;
    }

    private IEnumerator DamageShakeCoroutine(float intensity, float duration)
    {
        float elapsed = 0f;
        float maxPos = shakePosAmplitude * intensity;
        float maxRoll = shakeRollAmplitude * intensity;
        shakeSeed += 13.7f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float remain = 1f - Mathf.Clamp01(elapsed / duration);
            float damper = remain * remain; // 二次阻尼衰減：起手俐落、收尾平順不頭暈
            float sample = elapsed * shakeNoiseFrequency;

            float nx = (Mathf.PerlinNoise(shakeSeed, sample) * 2f - 1f) * maxPos * damper;
            float ny = (Mathf.PerlinNoise(shakeSeed + 31.3f, sample) * 2f - 1f) * maxPos * 0.72f * damper;
            float nRoll = (Mathf.PerlinNoise(shakeSeed + 67.1f, sample) * 2f - 1f) * maxRoll * damper;

            shakePosOffset = new Vector3(nx, ny, 0f);
            shakeRollOffset = nRoll;
            yield return null;
        }

        shakePosOffset = Vector3.zero;
        shakeRollOffset = 0f;
        shakeRoutine = null;
    }

    private void StopCinematicCoroutines()
    {
        if (focusRoutine != null) { StopCoroutine(focusRoutine); focusRoutine = null; }
        if (raisePulseRoutine != null) { StopCoroutine(raisePulseRoutine); raisePulseRoutine = null; }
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
