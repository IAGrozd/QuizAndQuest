using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class GameSounds : MonoBehaviour
{
    public static SoundBank Bank { get; private set; }
    static GameSounds instance;
    const string VolumeKey = "Audio.EffectsVolume";
    public static float Volume { get; private set; } = 1f;
    readonly Dictionary<AudioSource, float> voices = new();
    float targetUntil;
    readonly Dictionary<SoundBank.Sound, (float next, float pitch, float gain)> history = new();
    readonly System.Random random = new();
    Selectable[] controls = new Selectable[128];
    float scanAt;
    int clickFrame = -1, actionFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (instance) return;
        Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        Bank = Resources.Load<SoundBank>("GameSounds");
        if (!Bank) { Debug.LogError("Missing GameSounds asset"); return; }
        var root = new GameObject("Game Sounds");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<GameSounds>();
    }

    public static void Click()
    {
        if (instance) instance.clickFrame = Time.frameCount;
    }

    public static void SetVolume(float value)
    {
        Volume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(VolumeKey, Volume);
        SetSceneVolume(sceneVolume);
    }

    static float sceneVolume = 1f;

    public static void SetSceneVolume(float level)
    {
        sceneVolume = level;
        if (!instance) return;
        foreach (var voice in instance.voices)
            voice.Key.volume = voice.Value * Bank.masterVolume * Volume * sceneVolume;
    }

    // Let action feedback replace the button click on the same frame.
    void LateUpdate()
    {
        if (clickFrame < 0) return;
        if (actionFrame < clickFrame) Play(Bank.Click);
        clickFrame = -1;
    }

    public static void Play(SoundBank.Sound sound)
    {
        if (instance && sound != null && sound.clip) instance.PlaySound(sound);
    }

    float Vary(float low, float high, float previous)
    {
        float width = high - low;
        float value = Mathf.Lerp(low, high, (float)random.NextDouble());
        if (Mathf.Abs(previous - value) < width * .15f)
            value += (value < (low + high) / 2 ? .5f : -.5f) * width;
        return value;
    }

    void PlaySound(SoundBank.Sound sound)
    {
        bool ui = sound == Bank.Click;
        if (!ui && AudioListener.pause) return;
        if (sound == Bank.Target) targetUntil = Time.unscaledTime + .18f;
        if (sound == Bank.Question && Time.unscaledTime < targetUntil) return;
        actionFrame = Time.frameCount;
        history.TryGetValue(sound, out var last);
        if (Time.unscaledTime < last.next || sound.volume * Bank.masterVolume * Volume * sceneVolume <= 0) return;
        float low = Mathf.Min(sound.minPitch, sound.maxPitch);
        float high = Mathf.Max(sound.minPitch, sound.maxPitch);
        float pitch = Vary(low, high, last.pitch);
        float spread = sound.volume * sound.volumeVariationPercent * .01f;
        float gain = Vary(sound.volume - spread, Mathf.Min(1f, sound.volume + spread), last.gain);
        history[sound] = (Time.unscaledTime + .055f, pitch, gain);

        AudioSource source = null;
        foreach (var voice in voices.Keys)
            if (!voice.isPlaying && voice.ignoreListenerPause == ui) { source = voice; break; }
        if (!source)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.ignoreListenerPause = ui;
        }
        voices[source] = gain;
        source.pitch = pitch;
        source.volume = gain * Bank.masterVolume * Volume * sceneVolume;
        source.clip = sound.clip;
        source.Play();
    }

    // Dynamic menus replace their onClick listeners at runtime.
    void Update()
    {
        if (Time.unscaledTime < scanAt) return;
        scanAt = Time.unscaledTime + .1f;
        if (Selectable.allSelectableCount > controls.Length)
            controls = new Selectable[Selectable.allSelectableCount * 2];
        int count = Selectable.AllSelectablesNoAlloc(controls);
        for (int i = 0; i < count; i++)
        {
            if (controls[i] is Button b && !b.TryGetComponent<ButtonClickSound>(out _))
                b.gameObject.AddComponent<ButtonClickSound>();
            controls[i] = null;
        }
    }
}

