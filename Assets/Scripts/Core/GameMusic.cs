using UnityEngine;


public sealed class GameMusic : MonoBehaviour
{
    // Menu followed by Map_1 through Map_10. Integrated loudness of the stereo WAVs.
    static readonly (string name, float lufs)[] Tracks =
    {
        ("Main-Menu", -18.87f),
        ("English-Island", -23.87f),
        ("Sport-Island", -17.96f),
        ("Geography-Island", -17.96f),
        ("History-Island", -17.96f),
        ("Art-Culture-Island", -18.04f),
        ("Biology-Island", -17.96f),
        ("Mathematics-Island", -18.01f),
        ("Logic-Island", -17.95f),
        ("Chemistry-Island", -17.95f),
        ("Physics-Island", -18.03f)
    };

    static GameMusic instance;
    float fadeSeconds = 2f, sceneVolume = 1f;
    float volume, holdUntil, blend;
    bool fading;
    AudioClip current, incoming, requested;
    AudioSource first, second;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (instance) return;
        var root = new GameObject("Game Music");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<GameMusic>();
        instance.first = instance.CreateSource();
        instance.second = instance.CreateSource();
        RefreshVolume();

    }

    AudioSource CreateSource()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.ignoreListenerPause = true;
        source.volume = 0f;
        return source;
    }

    public static void Configure(float level, float seconds)
    {
        if (!instance) return;
        instance.sceneVolume = level;
        instance.fadeSeconds = Mathf.Max(.05f, seconds);
        RefreshVolume();
    }

    public static void RefreshVolume()
    {
        if (!instance) return;
        instance.volume = EffectsVolumeControl.MusicVolume * instance.sceneVolume;
        instance.ApplyVolume();
    }

    public static void Request(AudioClip clip, float delay)
    {
        if (!instance) return;
        instance.requested = clip;
        instance.holdUntil = Time.unscaledTime + delay;
    }

    void Update()
    {
        if (Time.unscaledTime < holdUntil) return;
        if (!fading)
        {
            if (requested == current) return;
            fading = true;
            incoming = requested;
            second.clip = requested;
            if (incoming) second.Play();
            if (!current) blend = 1f;
        }
        // Reverse smoothly on backtracking. Fast browsing keeps only the latest request.
        float target = requested == current ? 0f : 1f;
        blend = Mathf.MoveTowards(blend, target, Time.unscaledDeltaTime / fadeSeconds);
        ApplyVolume();
        if (blend != target) return;
        if (blend == 1f)
        {
            (first, second) = (second, first);
            current = incoming;
        }
        second.Stop();
        second.clip = null;
        second.volume = 0f;
        fading = false;
        incoming = null;
        blend = 0f;
    }

    static float Gain(AudioClip clip)
    {
        string name = clip.name;
        foreach (var track in Tracks)
            if (name == "QuizAndQuest-" + track.name)
                return Mathf.Pow(10f, (-25f - track.lufs) / 20f);
        return .5f;
    }

    void ApplyVolume()
    {
        float angle = blend * Mathf.PI * .5f;
        if (current) first.volume = volume * Gain(current) * Mathf.Cos(angle);
        if (incoming) second.volume = volume * Gain(incoming) * Mathf.Sin(angle);
    }
}


