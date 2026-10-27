using System;
using UnityEngine;

public sealed class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    public GameData Data { get; private set; }
    public GameState State { get; private set; }
    public bool IsReady { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Initialize();
    }

    public void Initialize()
    {
        IsReady = false;
        State = new GameState();
        try
        {
            Data = new DataManager().LoadAll();
            IsReady = true;
            Debug.Log($"[Quiz & Quest] Loaded {Data.Heroes.Count} heroes and {Data.Enemies.Count} enemies.");
        }
        catch (Exception exception)
        {
            Debug.LogError("[Quiz & Quest] Data initialization failed: " + exception);
        }
    }

    [ContextMenu("Reload Game XML")]
    public void ReloadGameXml() => Initialize();
}
