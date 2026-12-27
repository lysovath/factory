using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Factory.UI
{
    // Attach to your Canvas in Unity Editor and drag your Pause / Settings UI objects into the Inspector.
    public class PauseSettingsUI : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject settingsPanel;

        [Header("Audio Sliders & Labels")]
        [SerializeField] private Slider masterSlider;
        [SerializeField] private Slider bgmSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private TMP_Text masterPercentText;
        [SerializeField] private TMP_Text bgmPercentText;
        [SerializeField] private TMP_Text sfxPercentText;
        [SerializeField] private AudioSource bgmSource;

        [Header("Mute & Fullscreen")]
        [SerializeField] private Image muteIcon;
        [SerializeField] private Sprite soundOnSprite;
        [SerializeField] private Sprite soundOffSprite;
        [SerializeField] private TMP_Text fullscreenText;

        private bool isMuted;
        private bool openedSettingsFromPause;

        public bool IsPauseOpen    => pausePanel != null && pausePanel.activeSelf;
        public bool IsSettingsOpen => settingsPanel != null && settingsPanel.activeSelf;
        public bool IsAnyMenuOpen  => IsPauseOpen || IsSettingsOpen;

        private void Start()
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);

            LoadSettings();
        }

        public void OpenPause()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(true);
            Time.timeScale = 0f;
        }

        public void ResumeGame()
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            Time.timeScale = 1f;
        }

        public void OpenSettings(bool fromPause)
        {
            openedSettingsFromPause = fromPause;
            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void OpenSettingsFromPause() => OpenSettings(fromPause: true);

        public void CloseSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (openedSettingsFromPause) OpenPause();
        }

        public void ToggleMute()
        {
            isMuted = !isMuted;
            if (muteIcon != null)
                muteIcon.sprite = isMuted ? soundOffSprite : soundOnSprite;
            ApplyAudio();
        }

        public void ToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
            if (fullscreenText != null)
                fullscreenText.text = Screen.fullScreen ? "Borderless" : "Windowed";
        }

        public void ApplyAudio()
        {
            float master = masterSlider != null ? masterSlider.value : 85f;
            float bgm    = bgmSlider != null ? bgmSlider.value : 70f;
            float sfx    = sfxSlider != null ? sfxSlider.value : 80f;

            if (masterPercentText != null) masterPercentText.text = $"{Mathf.RoundToInt(master)}%";
            if (bgmPercentText != null)    bgmPercentText.text    = $"{Mathf.RoundToInt(bgm)}%";
            if (sfxPercentText != null)    sfxPercentText.text    = $"{Mathf.RoundToInt(sfx)}%";

            AudioListener.volume = isMuted ? 0f : (master / 100f);
            if (bgmSource != null)
                bgmSource.volume = (bgm / 100f) * 0.45f;
        }

        public void ResetSettings()
        {
            if (masterSlider != null) masterSlider.value = 85f;
            if (bgmSlider != null)    bgmSlider.value = 70f;
            if (sfxSlider != null)    sfxSlider.value = 80f;
            ApplyAudio();
        }

        public void SaveSettings()
        {
            if (masterSlider != null) PlayerPrefs.SetFloat("VolMaster", masterSlider.value);
            if (bgmSlider != null)    PlayerPrefs.SetFloat("VolBgm", bgmSlider.value);
            if (sfxSlider != null)    PlayerPrefs.SetFloat("VolSfx", sfxSlider.value);
            PlayerPrefs.Save();
            CloseSettings();
        }

        public void QuitGame()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void LoadSettings()
        {
            if (masterSlider != null) masterSlider.value = PlayerPrefs.GetFloat("VolMaster", 85f);
            if (bgmSlider != null)    bgmSlider.value    = PlayerPrefs.GetFloat("VolBgm", 70f);
            if (sfxSlider != null)    sfxSlider.value    = PlayerPrefs.GetFloat("VolSfx", 80f);
            if (fullscreenText != null) fullscreenText.text = Screen.fullScreen ? "Borderless" : "Windowed";
            ApplyAudio();
        }
    }
}
