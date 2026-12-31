using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

//Everything that's heard without the player doing something: music, the quiet background of the cave, and single sounds
//from the dark with long pauses in between. Silence is a part of it, so be careful with adding more.
public class Soundscape : MonoBehaviour
{
    const float CheckDelay = 0.2f;
    //Something that hunts the player from further away doesn't make it tense.
    const float TenseDistance = 13f;
    //So the background doesn't change all the time at the border of two biomes.
    const float TintDelay = 4f;
    const float ShortestSilence = 20f;
    const float LongestSilence = 60f;
    const float ShiftDelay = 60f;

    private class Loop
    {
        public SoundEntry entry;
        public AudioSource source;
        public float fadeIn;
        public float fadeOut;
        public bool keepsTime;

        public float target;
        public float level;
        //How loud it is where it comes from. Changes at once.
        public float strength = 1;
        public bool isOn;
    }

    private static readonly string[] tints = { "ice", "mine", "wet", "fire" };

    private readonly Dictionary<string, Loop> loops = new Dictionary<string, Loop>();
    private Inventory player;
    private CaveGenerator generator;
    private RunGoal goal;
    private string sceneName;
    private float nextCheck;
    private bool isHunted;

    private string tint = "";
    private string nextTint = "";
    private float tintTime;

    private float nextDarkSound;
    private float nextShift;
    private float nextDraft;
    private string lastDarkSound;

    private Vector2 lastPosition;
    private float speed;

    private void Awake()
    {
        AddLoop("home", 2, 1.5f);
        AddLoop("shop", 4, 1.5f);
        AddLoop("boss", 1.5f, 3);
        //All of these fit together, so they stay in step.
        AddLoop("cave_base", 6, 3, true);
        AddLoop("cave_tension", 3, 8, true);
        AddLoop("gut", 6, 3, true);
        foreach (string name in tints)
        {
            AddLoop("tint_" + name, 5, 5, true);
        }
        AddLoop("treads", 0.12f, 0.2f);
        AddLoop("swarm", 0.6f, 0.8f);
        AddLoop("core_hum", 0.6f, 0.6f);
        AddLoop("heart_open_beat", 0.3f, 0.6f);
        SceneManager.sceneLoaded += SceneWasLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneWasLoaded;
    }

    private void AddLoop(string soundName, float fadeIn, float fadeOut, bool keepsTime = false)
    {
        SoundEntry entry = SoundPlayer.Find(soundName);
        if (entry == null || entry.clips.Length == 0)
        {
            Debug.LogWarning("There is no loop called " + soundName);
            return;
        }
        //The effects stop in the pause menu. The rest goes on, so the player hears what the sliders do.
        Loop loop = new Loop { entry = entry, fadeIn = fadeIn, fadeOut = fadeOut, keepsTime = keepsTime };
        loop.source = SoundPlayer.CreateSource(gameObject, entry.kind != SoundKind.Effects);
        loop.source.clip = entry.clips[0];
        loop.source.loop = true;
        loops[soundName] = loop;
    }

    private void SceneWasLoaded(Scene scene, LoadSceneMode mode)
    {
        AudioListener.pause = false;
        sceneName = scene.name;
        player = FindAnyObjectByType<Inventory>();
        generator = FindAnyObjectByType<CaveGenerator>();
        goal = FindAnyObjectByType<RunGoal>();
        SoundPlayer.Ear = player != null ? player.transform : null;
        if (generator != null && generator.TryGetComponent(out CaveChunks chunks))
        {
            chunks.Changed += CaveChanged;
        }
        isHunted = false;
        speed = 0;
        lastPosition = player != null ? (Vector2)player.transform.position : Vector2.zero;
        nextDarkSound = Time.time + Random.Range(12f, 30f);
        nextShift = 0;
        nextDraft = Time.time + Random.Range(120f, 300f);
        nextCheck = 0;
    }

    private void Update()
    {
        UpdateTreads();
        if (Time.unscaledTime >= nextCheck)
        {
            nextCheck = Time.unscaledTime + CheckDelay;
            ChooseLoops();
        }
        foreach (Loop loop in loops.Values)
        {
            UpdateLoop(loop);
        }
        if (Time.timeScale > 0 && Time.time >= nextDarkSound)
        {
            //Tries again a bit later if this isn't a good moment.
            nextDarkSound = Time.time + (IsQuiet ? Random.Range(ShortestSilence, LongestSilence) : 8);
            if (IsQuiet)
            {
                PlayDarkSound();
            }
        }
    }

    private static void UpdateLoop(Loop loop)
    {
        //Loading a scene takes long, and shouldn't make it jump.
        float passed = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        loop.level = Mathf.MoveTowards(loop.level, loop.target, passed / (loop.target > loop.level ? loop.fadeIn : loop.fadeOut));
        loop.source.volume = loop.level * loop.strength * loop.entry.volume * SoundPlayer.Gain(loop.entry.kind);
        bool shouldBeOn = loop.level > 0;
        if (shouldBeOn == loop.isOn)
        {
            return;
        }
        loop.isOn = shouldBeOn;
        if (shouldBeOn)
        {
            loop.source.time = loop.keepsTime ? Mathf.Repeat(Time.unscaledTime, loop.source.clip.length - 0.01f) : 0;
            loop.source.Play();
        }
        else
        {
            loop.source.Stop();
        }
    }

    private void Set(string soundName, float target)
    {
        if (loops.TryGetValue(soundName, out Loop loop))
        {
            loop.target = target;
        }
    }

    private void SetPlace(string soundName, Vector2? position, float volume = 1)
    {
        if (!loops.TryGetValue(soundName, out Loop loop))
        {
            return;
        }
        loop.target = position.HasValue ? 1 : 0;
        if (position.HasValue)
        {
            loop.strength = SoundPlayer.Loudness(position.Value) * volume;
            loop.source.panStereo = SoundPlayer.Side(position.Value);
        }
    }

    //--- Loops ---

    private void ChooseLoops()
    {
        bool isInCave = player != null && generator != null;
        bool isShopping = UpgradeChoice.IsOpen;
        bool isAlive = isInCave && !isShopping && player.health > 0;
        BossFight boss = goal != null ? goal.Boss : null;
        bool isFighting = isAlive && BossFight.IsFighting;
        //After the heart has stopped there is only silence.
        bool isPlaying = isAlive && !isFighting && !(boss != null && boss.IsBeaten);
        isHunted = isPlaying && IsAnyoneHunting();

        Set("home", sceneName == "Start" ? 1 : 0);
        //The Win screen shares the calm music of the shop, which opens from there.
        Set("shop", isShopping || sceneName == "Win" ? 1 : 0);
        Set("cave_base", isPlaying && boss == null ? 1 : 0);
        Set("gut", isPlaying && boss != null ? 1 : 0);
        Set("cave_tension", isHunted ? 1 : 0);
        bool heartIsOpen = isFighting && boss != null && boss.Heart != null && boss.Heart.IsOpen;
        Set("boss", isFighting ? heartIsOpen ? 0.4f : 1 : 0);
        Set("heart_open_beat", heartIsOpen ? 1 : 0);

        ChooseTint(isPlaying ? generator.BiomeAt(player.transform.position).tint : "");
        foreach (string name in tints)
        {
            Set("tint_" + name, tint == name ? 1 : 0);
        }
        FindSwarm(isAlive);
        FindCore(isPlaying);
    }

    private void ChooseTint(string wanted)
    {
        if (wanted != nextTint)
        {
            nextTint = wanted;
            tintTime = Time.unscaledTime + (wanted == "" ? 0 : TintDelay);
        }
        if (Time.unscaledTime >= tintTime)
        {
            tint = nextTint;
        }
    }

    private bool IsAnyoneHunting()
    {
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (!(enemy is BossEye) && !(enemy is BossHeart) && enemy.IsHunting
                && Vector2.Distance(enemy.transform.position, player.transform.position) < TenseDistance)
            {
                return true;
            }
        }
        return false;
    }

    //One sound for all of them, from the closest one.
    private void FindSwarm(bool canBeHeard)
    {
        MiteBrain closest = null;
        float distance = 12;
        foreach (EnemyBrain enemy in canBeHeard ? EnemyBrain.All : new List<EnemyBrain>())
        {
            float other = Vector2.Distance(enemy.transform.position, player.transform.position);
            if (enemy is MiteBrain mite && other < distance)
            {
                closest = mite;
                distance = other;
            }
        }
        SetPlace("swarm", closest != null ? closest.transform.position : (Vector2?)null, closest != null && closest.IsHunting ? 1 : 0.5f);
    }

    private void FindCore(bool canBeHeard)
    {
        Vector2? closest = null;
        float distance = 9;
        foreach (PowerCore core in canBeHeard ? FindObjectsByType<PowerCore>() : new PowerCore[0])
        {
            float other = Vector2.Distance(core.transform.position, player.transform.position);
            if (other < distance)
            {
                closest = core.transform.position;
                distance = other;
            }
        }
        //Fades to nothing at the edge.
        SetPlace("core_hum", closest, 1 - distance / 9);
    }

    private void UpdateTreads()
    {
        if (!loops.TryGetValue("treads", out Loop treads))
        {
            return;
        }
        if (player == null || Time.timeScale == 0 || Time.deltaTime <= 0)
        {
            treads.target = 0;
            return;
        }
        Vector2 position = player.transform.position;
        float newSpeed = Vector2.Distance(position, lastPosition) / Time.deltaTime;
        lastPosition = position;
        speed = Mathf.Lerp(speed, Mathf.Min(newSpeed, 6), Time.deltaTime * 12);
        treads.target = speed > 0.4f && !player.IsGhost ? 1 : 0;
        treads.source.pitch = Mathf.Lerp(1, 1.5f, Mathf.InverseLerp(2.5f, 4.5f, speed));
    }

    //--- Single sounds from the dark ---

    private bool IsQuiet => player != null && generator != null && !isHunted && !UpgradeChoice.IsOpen && !BossFight.IsFighting
        && player.health > 0 && !(goal != null && goal.Boss != null && goal.Boss.IsBeaten);

    private Vector2 RandomPlace(float distance)
    {
        return (Vector2)player.transform.position + (Vector2)(Quaternion.Euler(0, 0, Random.Range(0f, 360f)) * Vector2.right) * distance;
    }

    private void PlayDarkSound()
    {
        CaveBiome biome = generator.BiomeAt(player.transform.position);
        bool isResting = biome.healPerSecond > 0;
        List<(string name, float weight)> options = new List<(string, float)>
        {
            ("drip", biome.tint == "wet" ? 8 : 4),
            ("pebbles", 2),
            ("settle", 1.5f),
            ("creak", 1.5f),
            ("groan", biome.tint == "mine" ? 2 : 0.4f),
            //Nothing threatening where the player should feel safe.
            ("call", isResting ? 0 : 0.7f),
            ("breath", isResting ? 0 : 0.3f),
            ("draft", Time.time >= nextDraft ? 1 : 0)
        };
        //Hearing the same thing again would give away that it's random. Drips are allowed to.
        options.RemoveAll(option => option.name == lastDarkSound && option.name != "drip");
        float total = 0;
        options.ForEach(option => total += option.weight);
        float pick = Random.value * total;
        string chosen = "drip";
        foreach ((string name, float weight) in options)
        {
            pick -= weight;
            if (weight > 0 && pick <= 0)
            {
                chosen = name;
                break;
            }
        }
        lastDarkSound = chosen;
        if (chosen == "draft")
        {
            nextDraft = Time.time + 300;
        }
        SoundPlayer.PlayFrom(chosen, RandomPlace(Random.Range(5f, 15f)), Random.Range(0.6f, 1));
    }

    //A part of the cave the player has been to is different now. They never see it, but they can hear it.
    private void CaveChanged(Vector2Int chunk)
    {
        if (IsQuiet && Time.time >= nextShift)
        {
            nextShift = Time.time + ShiftDelay;
            nextDarkSound = Mathf.Max(nextDarkSound, Time.time + 15);
            SoundPlayer.PlayFrom("cave_shift", (chunk + Vector2.one * 0.5f) * CaveChunk.Size);
        }
    }
}
