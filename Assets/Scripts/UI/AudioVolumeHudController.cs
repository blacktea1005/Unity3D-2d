using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 極簡音量調節浮窗控制器（供 SampleScene_3D 的 TopBar_HUD 與 StartMenuPanel 共用）：
/// - 控制背景音（BGM / Ambient）拉桿、音效（SFX）拉桿與一鍵靜音切換。
/// - 浮窗底板 raycastTarget = true，確保拖曳拉桿與點擊按鈕絕不穿透觸發底層 3D 牌桌 Raycast。
/// - 全部數值透過 AudioManager 與 PlayerPrefs 自動持久化。
/// </summary>
public class AudioVolumeHudController : MonoBehaviour
{
    [Header("Toggle Buttons (TopBar & StartMenu)")]
    [SerializeField] private Button[] togglePopupButtons = new Button[0];
    [SerializeField] private TMP_Text[] toggleButtonLabels = new TMP_Text[0];

    [Header("Floating Volume Popup")]
    [SerializeField] private GameObject popupRoot;
    [SerializeField] private Button closePopupButton;
    [SerializeField] private Slider bgmSlider;
    [SerializeField] private TMP_Text bgmValueText;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private TMP_Text sfxValueText;
    [SerializeField] private Button muteToggleButton;
    [SerializeField] private TMP_Text muteToggleLabel;
    [SerializeField] private Image muteToggleBg;

    private bool suppressCallbacks;

    private void Awake()
    {
        if (popupRoot != null)
        {
            popupRoot.SetActive(false);
        }

        if (togglePopupButtons != null)
        {
            for (int i = 0; i < togglePopupButtons.Length; i++)
            {
                if (togglePopupButtons[i] != null)
                {
                    togglePopupButtons[i].onClick.AddListener(TogglePopup);
                }
            }
        }

        if (closePopupButton != null)
        {
            closePopupButton.onClick.AddListener(HidePopup);
        }

        if (bgmSlider != null)
        {
            bgmSlider.minValue = 0f;
            bgmSlider.maxValue = 1f;
            bgmSlider.onValueChanged.AddListener(OnBgmSliderChanged);
        }

        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0f;
            sfxSlider.maxValue = 1f;
            sfxSlider.onValueChanged.AddListener(OnSfxSliderChanged);
        }

        if (muteToggleButton != null)
        {
            muteToggleButton.onClick.AddListener(OnMuteToggleClicked);
        }
    }

    private void Start()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.OnAudioSettingsChanged += RefreshUI;
        }
        RefreshUI();
    }

    private void OnDestroy()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.OnAudioSettingsChanged -= RefreshUI;
        }

        if (togglePopupButtons != null)
        {
            for (int i = 0; i < togglePopupButtons.Length; i++)
            {
                if (togglePopupButtons[i] != null)
                {
                    togglePopupButtons[i].onClick.RemoveListener(TogglePopup);
                }
            }
        }

        if (closePopupButton != null) closePopupButton.onClick.RemoveListener(HidePopup);
        if (bgmSlider != null) bgmSlider.onValueChanged.RemoveListener(OnBgmSliderChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(OnSfxSliderChanged);
        if (muteToggleButton != null) muteToggleButton.onClick.RemoveListener(OnMuteToggleClicked);
    }

    public void TogglePopup()
    {
        if (popupRoot == null) return;
        bool nextState = !popupRoot.activeSelf;
        popupRoot.SetActive(nextState);
        if (nextState)
        {
            popupRoot.transform.SetAsLastSibling();
            RefreshUI();
        }
    }

    public void HidePopup()
    {
        if (popupRoot != null && popupRoot.activeSelf)
        {
            popupRoot.SetActive(false);
        }
    }

    private void OnBgmSliderChanged(float value)
    {
        if (suppressCallbacks) return;
        AudioManager mgr = AudioManager.Instance;
        if (mgr != null)
        {
            if (mgr.IsMuted && value > 0.01f)
            {
                mgr.SetMuted(false);
            }
            mgr.SetBgmVolume(value);
        }
        else
        {
            UpdateValueLabels(value, sfxSlider != null ? sfxSlider.value : 0.85f, false);
        }
    }

    private void OnSfxSliderChanged(float value)
    {
        if (suppressCallbacks) return;
        AudioManager mgr = AudioManager.Instance;
        if (mgr != null)
        {
            if (mgr.IsMuted && value > 0.01f)
            {
                mgr.SetMuted(false);
            }
            mgr.SetSfxVolume(value);
        }
        else
        {
            UpdateValueLabels(bgmSlider != null ? bgmSlider.value : 0.45f, value, false);
        }
    }

    private void OnMuteToggleClicked()
    {
        AudioManager mgr = AudioManager.Instance;
        if (mgr != null)
        {
            mgr.ToggleMute();
        }
    }

    public void RefreshUI()
    {
        AudioManager mgr = AudioManager.Instance;
        float bgm = mgr != null ? mgr.BgmVolume : 0.45f;
        float sfx = mgr != null ? mgr.SfxVolume : 0.85f;
        bool muted = mgr != null && mgr.IsMuted;

        suppressCallbacks = true;
        if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(bgm);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfx);
        suppressCallbacks = false;

        UpdateValueLabels(bgm, sfx, muted);
    }

    private void UpdateValueLabels(float bgm, float sfx, bool muted)
    {
        if (bgmValueText != null)
        {
            bgmValueText.text = $"{Mathf.RoundToInt(bgm * 100f)}%";
        }

        if (sfxValueText != null)
        {
            sfxValueText.text = $"{Mathf.RoundToInt(sfx * 100f)}%";
        }

        if (muteToggleLabel != null)
        {
            muteToggleLabel.text = muted ? "已靜音（點擊取消）" : "一鍵靜音";
        }

        if (muteToggleBg != null)
        {
            muteToggleBg.color = muted
                ? new Color(0.55f, 0.16f, 0.18f, 0.96f)
                : new Color(0.20f, 0.18f, 0.17f, 0.95f);
        }

        if (toggleButtonLabels != null)
        {
            string shortLabel = muted ? "靜音" : "音量";
            for (int i = 0; i < toggleButtonLabels.Length; i++)
            {
                if (toggleButtonLabels[i] != null)
                {
                    toggleButtonLabels[i].text = shortLabel;
                }
            }
        }
    }
}
