using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

public class SettingsManager : MonoBehaviour {
    [Header("UI Elements")]
    public GameObject settingsPanel;
    public Slider musicSlider;
    public Slider sfxSlider;
    public Button openBtn;
    public Toggle fullscreenToggle;

    [Header("Audio")]
    public AudioMixer mixer;

    void Start() {
        settingsPanel.SetActive(false);

        float savedMusic = PlayerPrefs.GetFloat("MusicVol", 0.3f);
        float savedSFX = PlayerPrefs.GetFloat("SFXVol", 0.3f);
        
        musicSlider.value = savedMusic;
        sfxSlider.value = savedSFX;
        fullscreenToggle.isOn = Screen.fullScreen;

        SetMusicVolume(savedMusic);
        SetSFXVolume(savedSFX);

        musicSlider.onValueChanged.AddListener(SetMusicVolume);
        sfxSlider.onValueChanged.AddListener(SetSFXVolume);
        fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
        openBtn.onClick.AddListener(ToggleSettings);
    }

    public void SetMusicVolume(float sliderValue) {
        mixer.SetFloat("MusicVol", Mathf.Log10(sliderValue) * 20);
        PlayerPrefs.SetFloat("MusicVol", sliderValue);
    }

    public void SetSFXVolume(float sliderValue) {
        mixer.SetFloat("SFXVol", Mathf.Log10(sliderValue) * 20);
        PlayerPrefs.SetFloat("SFXVol", sliderValue);
    }

    public void SetFullscreen(bool isFullscreen) { Screen.fullScreen = isFullscreen; }

    public void ToggleSettings() {
        if(!settingsPanel.activeSelf) {
            settingsPanel.SetActive(true);
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        } else {
            settingsPanel.SetActive(false);
            PlayerPrefs.Save();
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}