using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public sealed class EffectsVolumeControl : MonoBehaviour
{
    [SerializeField] Button audioButton, muteAudioButton;
    [SerializeField] bool music;
    const string MusicKey = "Audio.MusicVolume";
    public static float MusicVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
    Slider slider;
    float previous = 1f;

    void Awake()
    {
        slider = GetComponent<Slider>();
        slider.onValueChanged.AddListener(Change);
        audioButton.onClick.AddListener(() => Change(0f));
        muteAudioButton.onClick.AddListener(() => Change(previous));
    }

    void OnEnable() => Display(music ? MusicVolume : GameSounds.Volume);
    void OnDisable() => PlayerPrefs.Save();

    void Change(float value)
    {
        if (music)
        {
            PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value));
            GameMusic.RefreshVolume();
        }
        else GameSounds.SetVolume(value);
        Display(music ? MusicVolume : GameSounds.Volume);
    }

    void Display(float value)
    {
        if (value > 0) previous = value;
        slider.SetValueWithoutNotify(value);
        audioButton.gameObject.SetActive(value > 0);
        muteAudioButton.gameObject.SetActive(value <= 0);
    }
}
