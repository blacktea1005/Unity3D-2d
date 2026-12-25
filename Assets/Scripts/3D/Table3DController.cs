using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 3D 暗黑賭桌氛圍控制器（方案 A）：
/// 1. 第一人稱微幅呼吸感與滑鼠視差（相容 Unity 6 New Input System）。
/// 2. 吊燈聚光燈微閃、Boss 發動能力／扣血與玩家受傷的光影脈衝。
/// 3. 依地點（對戰／商店／鐵匠／祭壇／綠洲）平滑切換 3D 房間色調。
/// 4. 桌對面 Boss「墨」的中央眼球自動盯著玩家游標指向的卡牌，以及 6 條觸手搖曳。
/// </summary>
public class Table3DController : MonoBehaviour
{
    public enum RoomTheme
    {
        Battle,
        Shop,
        Blacksmith,
        Altar,
        Oasis
    }

    [Header("Camera Rig")]
    [SerializeField] private Transform cameraRig;
    [SerializeField] private float breathingAmplitude = 0.012f;
    [SerializeField] private float breathingFrequency = 1.15f;
    [SerializeField] private float parallaxYawDegrees = 3.2f;
    [SerializeField] private float parallaxPitchDegrees = 2.0f;
    [SerializeField] private float parallaxSmoothSpeed = 5f;

    [Header("Lighting")]
    [SerializeField] private Light overheadSpotLight;
    [SerializeField] private Light ambientFillLight;
    [SerializeField] private Light bossRimLight;
    [SerializeField] private float baseSpotIntensity = 9.5f;
    [SerializeField] private float flickerAmplitude = 0.35f;
    [SerializeField] private float themeLerpSpeed = 3.5f;

    [Header("Boss Ink Whitebox Animation")]
    [SerializeField] private Transform bossEyeTransform;
    [SerializeField] private Transform defaultEyeLookTarget;
    [SerializeField] private Transform[] bossTentacles;
    [SerializeField] private float eyeTurnSpeed = 7f;
    [SerializeField] private float tentacleSwayAngle = 7.5f;
    [SerializeField] private float tentacleSwaySpeed = 1.4f;

    private Vector3 cameraBaseLocalPos;
    private Quaternion cameraBaseLocalRot;
    private bool cameraBaseCaptured;

    private Quaternion[] tentacleBaseRots;
    private Transform hoveredCardTarget;

    private Color targetSpotColor = new Color(1.0f, 0.88f, 0.72f, 1f);
    private Color targetAmbientColor = new Color(0.20f, 0.17f, 0.28f, 1f);
    private Color targetRimColor = new Color(0.46f, 0.24f, 0.72f, 1f);
    private float targetAmbientIntensity = 1.6f;

    private Color pulseColor = Color.white;
    private float pulseTimer;
    private float pulseDuration = 0.65f;
    private float pulseStrength;
    private float tentacleFlareTimer;

    private void Start()
    {
        CaptureInitialPoses();
        SetRoomTheme(RoomTheme.Battle);
    }

    private void CaptureInitialPoses()
    {
        if (cameraRig != null && !cameraBaseCaptured)
        {
            cameraBaseLocalPos = cameraRig.localPosition;
            cameraBaseLocalRot = cameraRig.localRotation;
            cameraBaseCaptured = true;
        }

        if (bossTentacles != null && bossTentacles.Length > 0)
        {
            tentacleBaseRots = new Quaternion[bossTentacles.Length];
            for (int i = 0; i < bossTentacles.Length; i++)
            {
                if (bossTentacles[i] != null)
                {
                    tentacleBaseRots[i] = bossTentacles[i].localRotation;
                }
            }
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        float t = Time.time;

        UpdateCameraParallaxAndBreathing(dt, t);
        UpdateLighting(dt, t);
        UpdateBossEye(dt);
        UpdateBossTentacles(t);
    }

    public void SetHoveredCardTarget(Transform cardTransform)
    {
        hoveredCardTarget = cardTransform;
    }

    public void SetRoomTheme(LocationType locationType)
    {
        RoomTheme theme = locationType switch
        {
            LocationType.Shop => RoomTheme.Shop,
            LocationType.Blacksmith => RoomTheme.Blacksmith,
            LocationType.Altar => RoomTheme.Altar,
            LocationType.Oasis => RoomTheme.Oasis,
            LocationType.UnknownEvent => RoomTheme.Altar,
            _ => RoomTheme.Battle
        };

        SetRoomTheme(theme);
    }

    public void SetRoomTheme(RoomTheme theme)
    {
        switch (theme)
        {
            case RoomTheme.Shop:
                targetSpotColor = new Color(1.0f, 0.85f, 0.50f, 1f);
                targetAmbientColor = new Color(0.45f, 0.32f, 0.14f, 1f);
                targetRimColor = new Color(0.85f, 0.65f, 0.25f, 1f);
                targetAmbientIntensity = 2.4f;
                break;

            case RoomTheme.Blacksmith:
                targetSpotColor = new Color(1.0f, 0.58f, 0.30f, 1f);
                targetAmbientColor = new Color(0.52f, 0.18f, 0.10f, 1f);
                targetRimColor = new Color(0.95f, 0.38f, 0.16f, 1f);
                targetAmbientIntensity = 2.5f;
                break;

            case RoomTheme.Altar:
                targetSpotColor = new Color(0.92f, 0.34f, 0.64f, 1f);
                targetAmbientColor = new Color(0.36f, 0.10f, 0.30f, 1f);
                targetRimColor = new Color(0.82f, 0.18f, 0.45f, 1f);
                targetAmbientIntensity = 2.3f;
                break;

            case RoomTheme.Oasis:
                targetSpotColor = new Color(0.52f, 0.90f, 0.94f, 1f);
                targetAmbientColor = new Color(0.14f, 0.36f, 0.42f, 1f);
                targetRimColor = new Color(0.28f, 0.80f, 0.72f, 1f);
                targetAmbientIntensity = 2.4f;
                break;

            default: // Battle
                targetSpotColor = new Color(1.0f, 0.88f, 0.72f, 1f);
                targetAmbientColor = new Color(0.20f, 0.17f, 0.28f, 1f);
                targetRimColor = new Color(0.46f, 0.24f, 0.72f, 1f);
                targetAmbientIntensity = 1.6f;
                break;
        }
    }

    public void TriggerBossAbilityPulse()
    {
        pulseColor = new Color(0.62f, 0.26f, 0.95f, 1f);
        pulseDuration = 0.85f;
        pulseTimer = pulseDuration;
        pulseStrength = 0.85f;
        tentacleFlareTimer = 1.1f;
    }

    public void TriggerBossDamagePulse()
    {
        pulseColor = new Color(1.0f, 0.36f, 0.24f, 1f);
        pulseDuration = 0.65f;
        pulseTimer = pulseDuration;
        pulseStrength = 0.9f;
        tentacleFlareTimer = 0.8f;
    }

    public void TriggerPlayerDamagePulse()
    {
        pulseColor = new Color(0.85f, 0.12f, 0.15f, 1f);
        pulseDuration = 0.6f;
        pulseTimer = pulseDuration;
        pulseStrength = 0.75f;
    }

    private void UpdateCameraParallaxAndBreathing(float dt, float t)
    {
        if (cameraRig == null || !cameraBaseCaptured)
        {
            return;
        }

        Vector2 normMouse = GetNormalizedMouseOffset();
        float bobY = Mathf.Sin(t * breathingFrequency) * breathingAmplitude;
        Vector3 desiredPos = cameraBaseLocalPos + new Vector3(normMouse.x * 0.03f, bobY, 0f);
        Quaternion offsetRot = Quaternion.Euler(-normMouse.y * parallaxPitchDegrees, normMouse.x * parallaxYawDegrees, 0f);
        Quaternion desiredRot = cameraBaseLocalRot * offsetRot;

        float factor = 1f - Mathf.Exp(-parallaxSmoothSpeed * dt);
        cameraRig.localPosition = Vector3.Lerp(cameraRig.localPosition, desiredPos, factor);
        cameraRig.localRotation = Quaternion.Slerp(cameraRig.localRotation, desiredRot, factor);
    }

    private void UpdateLighting(float dt, float t)
    {
        float pulseWeight = 0f;
        if (pulseTimer > 0f)
        {
            pulseTimer = Mathf.Max(0f, pulseTimer - dt);
            float ratio = pulseDuration > 0f ? pulseTimer / pulseDuration : 0f;
            pulseWeight = Mathf.Sin(ratio * Mathf.PI) * pulseStrength;
        }

        float flicker = (Mathf.PerlinNoise(t * 2.3f, 0.42f) - 0.5f) * 2f * flickerAmplitude;
        float lerpFactor = 1f - Mathf.Exp(-themeLerpSpeed * dt);

        if (overheadSpotLight != null)
        {
            Color desiredSpot = Color.Lerp(targetSpotColor, pulseColor, pulseWeight * 0.65f);
            overheadSpotLight.color = Color.Lerp(overheadSpotLight.color, desiredSpot, lerpFactor);
            overheadSpotLight.intensity = Mathf.Max(1f, baseSpotIntensity + flicker + pulseWeight * 3.5f);
        }

        if (ambientFillLight != null)
        {
            Color desiredAmbient = Color.Lerp(targetAmbientColor, pulseColor, pulseWeight * 0.55f);
            ambientFillLight.color = Color.Lerp(ambientFillLight.color, desiredAmbient, lerpFactor);
            ambientFillLight.intensity = Mathf.Lerp(ambientFillLight.intensity, targetAmbientIntensity + pulseWeight * 1.4f, lerpFactor);
        }

        if (bossRimLight != null)
        {
            Color desiredRim = Color.Lerp(targetRimColor, pulseColor, pulseWeight * 0.8f);
            bossRimLight.color = Color.Lerp(bossRimLight.color, desiredRim, lerpFactor);
        }
    }

    private void UpdateBossEye(float dt)
    {
        if (bossEyeTransform == null)
        {
            return;
        }

        Transform target = hoveredCardTarget != null ? hoveredCardTarget : defaultEyeLookTarget;
        if (target == null)
        {
            return;
        }

        Vector3 dir = target.position - bossEyeTransform.position;
        if (dir.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Quaternion desiredRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        float factor = 1f - Mathf.Exp(-eyeTurnSpeed * dt);
        bossEyeTransform.rotation = Quaternion.Slerp(bossEyeTransform.rotation, desiredRot, factor);
    }

    private void UpdateBossTentacles(float t)
    {
        if (bossTentacles == null || tentacleBaseRots == null)
        {
            return;
        }

        float flareMultiplier = 1f;
        if (tentacleFlareTimer > 0f)
        {
            tentacleFlareTimer = Mathf.Max(0f, tentacleFlareTimer - Time.deltaTime);
            flareMultiplier = 1f + tentacleFlareTimer * 1.4f;
        }

        int count = Mathf.Min(bossTentacles.Length, tentacleBaseRots.Length);
        for (int i = 0; i < count; i++)
        {
            Transform tentacle = bossTentacles[i];
            if (tentacle == null)
            {
                continue;
            }

            float phase = i * 1.15f;
            float swayZ = Mathf.Sin(t * tentacleSwaySpeed + phase) * tentacleSwayAngle * flareMultiplier;
            float swayX = Mathf.Cos(t * (tentacleSwaySpeed * 0.8f) + phase) * (tentacleSwayAngle * 0.55f) * flareMultiplier;
            tentacle.localRotation = tentacleBaseRots[i] * Quaternion.Euler(swayX, 0f, swayZ);
        }
    }

    private static Vector2 GetNormalizedMouseOffset()
    {
        Vector2 screenPos = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            screenPos = Mouse.current.position.ReadValue();
        }
        else
        {
            return Vector2.zero;
        }
#else
        screenPos = Input.mousePosition;
#endif

        float w = Mathf.Max(1f, Screen.width);
        float h = Mathf.Max(1f, Screen.height);
        float nx = Mathf.Clamp((screenPos.x / w) * 2f - 1f, -1f, 1f);
        float ny = Mathf.Clamp((screenPos.y / h) * 2f - 1f, -1f, 1f);
        return new Vector2(nx, ny);
    }
}
