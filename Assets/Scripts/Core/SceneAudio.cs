using UnityEngine;

[DefaultExecutionOrder(-500)]
[DisallowMultipleComponent]
public sealed class SceneAudio : MonoBehaviour
{
    [Header("Scene levels relative to player settings")]
    [Range(0, 1)] public float musicVolume = 1f;
    [Range(0, 1)] public float effectsVolume = 1f;

    [Header("Music")]
    [Min(.05f)] public float crossfadeSeconds = 2f;
    [Min(0)] public float startDelaySeconds;
    [Tooltip("One theme for a normal scene. In LevelPath use island order, Map_1 to Map_10.")]
    public AudioClip[] themes;

    static SceneAudio active;
    int index;
    float startAt;
    bool dirty;

    void OnEnable()
    {
        active = this;
        startAt = Time.unscaledTime + startDelaySeconds;
        Apply();
    }

    void OnDisable()
    {
        if (active != this) return;
        active = null;
        GameSounds.SetSceneVolume(1f);
        GameMusic.Configure(1f, 2f);
    }

    void OnValidate() => dirty = true;

    void Update()
    {
        if (dirty && active == this) Apply();
    }

    public static void SelectIsland(int zone)
    {
        if (!active) return;
        active.index = zone;
        active.Apply();
    }

    void Apply()
    {
        dirty = false;
        GameSounds.SetSceneVolume(effectsVolume);
        GameMusic.Configure(musicVolume, crossfadeSeconds);
        var clip = themes != null && index < themes.Length ? themes[index] : null;
        GameMusic.Request(clip, Mathf.Max(0, startAt - Time.unscaledTime));
    }
}
