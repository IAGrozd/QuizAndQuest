using UnityEngine;
// Ensures the inventory lives on the same persistent root as GameManager.
public static class QuizItemBootstrap
{
    public static QuizItemInventory Ensure()
    {
        if (QuizItemInventory.Instance != null) return QuizItemInventory.Instance;
        GameManager manager = GameManager.Instance;
        if (manager == null) return null;
        QuizItemInventory inventory = manager.GetComponent<QuizItemInventory>();
        if (inventory == null) inventory = manager.gameObject.AddComponent<QuizItemInventory>();
        if (manager.GetComponent<QuizItemAutoInstaller>() == null)
            manager.gameObject.AddComponent<QuizItemAutoInstaller>();
        return inventory;
    }
}
