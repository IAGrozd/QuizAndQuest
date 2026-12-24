using UnityEngine;

public sealed class SoundBank : ScriptableObject
{
    [System.Serializable]
    public class Sound
    {
        public AudioClip clip;
        [Range(0, 1)] public float volume;
        [Tooltip("Random variation above and below Volume, in percent. Zero keeps volume fixed.")]
        [Range(0, 20)] public float volumeVariationPercent = 6f;
        [Range(.5f, 1.5f)] public float minPitch, maxPitch;
    }

    [Range(0, 1)] public float masterVolume = 1f;
    [Header("Interface and quiz")]
    public Sound Click, Question, Correct, Wrong;
    public Sound Equip, Unequip, Play, Level, Target;
    [Header("Main menu heroes")]
    public Sound HeroSpawn, HeroDespawn;
    [Header("Combat")]
    public Sound Hit, Glance, Dodge, Heal, Item;
    public Sound Attack, Counter;
    [Header("Rewards and results")]
    public Sound Chest, Reward, Victory, Defeat;
}
