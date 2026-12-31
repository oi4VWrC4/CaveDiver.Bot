using UnityEngine;

public enum SoundKind { Music, Cave, Effects }

[System.Serializable]
public class SoundEntry
{
    public string name;
    [Tooltip("One of these is picked at random, never the same twice in a row.")]
    public AudioClip[] clips;
    public SoundKind kind = SoundKind.Effects;
    [Range(0f, 1f)]
    public float volume = 0.5f;
    [Tooltip("How much higher or lower than normal it can be.")]
    public float pitchRange = 0.05f;
    [Tooltip("Seconds until it can play again.")]
    public float minDelay = 0.05f;
    [Tooltip("Also plays while the game is paused.")]
    public bool inMenus;
}

//All sounds of the game with their volumes. SoundPlayer loads the one in Resources.
[CreateAssetMenu(menuName = "Sound List")]
public class SoundList : ScriptableObject
{
    public SoundEntry[] sounds;
}
