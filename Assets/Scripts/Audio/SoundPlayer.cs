using System.Collections.Generic;
using UnityEngine;

//Plays all sounds by their name in the SoundList. It makes itself when the game starts and stays between scenes.
//The game is flat, so instead of 3D sound it works out the volume and the side from where the player is.
public class SoundPlayer : MonoBehaviour
{
    const int VoiceCount = 24;
    const int MenuVoiceCount = 4;
    //Closer than this everything is at full volume, and further away than Silence it can't be heard.
    const float FullDistance = 3f;
    const float Silence = 22f;
    //Where the sliders are at the start. There, everything is as loud as the list says.
    const float NormalVolume = 0.75f;

    private static SoundPlayer instance;

    private readonly Dictionary<string, SoundEntry> entries = new Dictionary<string, SoundEntry>();
    private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    private readonly Dictionary<string, int> lastClip = new Dictionary<string, int>();
    private readonly List<AudioSource> voices = new List<AudioSource>();
    private readonly List<AudioSource> menuVoices = new List<AudioSource>();
    private readonly float[] volumes = new float[3];
    private int nextVoice;

    //The player, or null in a menu.
    public static Transform Ear { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        SoundList list = Resources.Load<SoundList>("SoundList");
        if (list == null)
        {
            return;
        }
        GameObject player = new GameObject("Sounds");
        DontDestroyOnLoad(player);
        instance = player.AddComponent<SoundPlayer>();
        instance.Prepare(list);
        player.AddComponent<Soundscape>();
    }

    private void Prepare(SoundList list)
    {
        AudioListener.pause = false;
        foreach (SoundEntry entry in list.sounds)
        {
            entries[entry.name] = entry;
        }
        for (int i = 0; i < volumes.Length; i++)
        {
            volumes[i] = PlayerPrefs.GetFloat("Volume" + (SoundKind)i, NormalVolume);
        }
        for (int i = 0; i < VoiceCount + MenuVoiceCount; i++)
        {
            bool isMenu = i >= VoiceCount;
            (isMenu ? menuVoices : voices).Add(CreateSource(gameObject, isMenu));
        }
    }

    public static AudioSource CreateSource(GameObject owner, bool playsInMenus)
    {
        AudioSource source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        source.ignoreListenerPause = playsInMenus;
        return source;
    }

    //--- Settings ---

    //From 0 to 1.
    public static float GetVolume(SoundKind kind)
    {
        return instance != null ? instance.volumes[(int)kind] : NormalVolume;
    }

    public static void SetVolume(SoundKind kind, float volume)
    {
        if (instance != null)
        {
            instance.volumes[(int)kind] = volume;
            PlayerPrefs.SetFloat("Volume" + kind, volume);
        }
    }

    public static float Gain(SoundKind kind)
    {
        return GetVolume(kind) / NormalVolume;
    }

    //--- Playing ---

    public static SoundEntry Find(string name)
    {
        return instance != null && instance.entries.TryGetValue(name, out SoundEntry entry) ? entry : null;
    }

    //For everything the player does, and for menus.
    public static void Play(string name, float volume = 1, float delay = 0)
    {
        if (instance != null)
        {
            instance.PlayEntry(name, volume, 0, delay);
        }
    }

    //For things in the cave. Quieter further away.
    public static void PlayAt(string name, Vector2 position, float volume = 1)
    {
        if (instance != null)
        {
            instance.PlayEntry(name, volume * Loudness(position), Side(position), 0);
        }
    }

    //Only comes from that side, no matter how far away. For sounds that are already recorded from a distance.
    public static void PlayFrom(string name, Vector2 position, float volume = 1)
    {
        if (instance != null)
        {
            instance.PlayEntry(name, volume, Side(position), 0);
        }
    }

    public static float Loudness(Vector2 position)
    {
        if (Ear == null)
        {
            return 1;
        }
        float distance = Vector2.Distance(Ear.position, position);
        float closeness = Mathf.Clamp01(1 - (distance - FullDistance) / (Silence - FullDistance));
        return closeness * closeness;
    }

    public static float Side(Vector2 position)
    {
        return Ear == null ? 0 : Mathf.Clamp((position.x - Ear.position.x) / 12, -0.75f, 0.75f);
    }

    private void PlayEntry(string soundName, float volume, float side, float delay)
    {
        if (!entries.TryGetValue(soundName, out SoundEntry entry))
        {
            Debug.LogWarning("There is no sound called " + soundName);
            return;
        }
        if (volume < 0.01f || entry.clips.Length == 0)
        {
            return;
        }
        if (lastPlayed.TryGetValue(soundName, out float last) && Time.unscaledTime < last + entry.minDelay)
        {
            return;
        }
        lastPlayed[soundName] = Time.unscaledTime;

        AudioSource source = PickVoice(entry.inMenus ? menuVoices : voices);
        source.Stop();
        source.clip = PickClip(entry);
        source.volume = entry.volume * volume * Gain(entry.kind);
        source.pitch = 1 + Random.Range(-entry.pitchRange, entry.pitchRange);
        source.panStereo = side;
        if (delay > 0)
        {
            source.PlayDelayed(delay);
        }
        else
        {
            source.Play();
        }
    }

    private AudioClip PickClip(SoundEntry entry)
    {
        int index = Random.Range(0, entry.clips.Length);
        if (entry.clips.Length > 1 && lastClip.TryGetValue(entry.name, out int last) && index == last)
        {
            index = (index + 1) % entry.clips.Length;
        }
        lastClip[entry.name] = index;
        return entry.clips[index];
    }

    //A free one, or else the next in the row.
    private AudioSource PickVoice(List<AudioSource> options)
    {
        AudioSource free = options.Find(source => !source.isPlaying);
        if (free != null)
        {
            return free;
        }
        nextVoice++;
        return options[nextVoice % options.Count];
    }
}
