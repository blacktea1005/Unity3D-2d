using UnityEngine;

/// <summary>
/// 階段 6/7 輕量微晃吊燈腳本（掛載於天花板吊鏈樞紐點）：
/// 讓吊鏈、燈罩、發光燈泡與 Overhead Spot Light 以極低頻小幅度自然微擺（±1.2°），
/// 在毛氈牌桌產生細微真實光影呼吸感，零額外耗能。
/// </summary>
public class PendantLampSway3D : MonoBehaviour
{
    [SerializeField] private float swayAmplitudeZ = 1.2f;
    [SerializeField] private float swayAmplitudeX = 0.55f;
    [SerializeField] private float swayFrequency = 0.58f;

    private Quaternion baseLocalRotation;
    private bool captured;

    private void Awake()
    {
        baseLocalRotation = transform.localRotation;
        captured = true;
    }

    private void Update()
    {
        if (!captured)
        {
            baseLocalRotation = transform.localRotation;
            captured = true;
        }

        float t = Time.time;
        float angleZ = Mathf.Sin(t * swayFrequency) * swayAmplitudeZ;
        float angleX = Mathf.Cos(t * swayFrequency * 0.73f + 0.6f) * swayAmplitudeX;
        transform.localRotation = baseLocalRotation * Quaternion.Euler(angleX, 0f, angleZ);
    }
}
