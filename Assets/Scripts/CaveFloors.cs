using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class Floor
{
    [Tooltip("Some of these are picked at random every time.")]
    public CaveBiome[] biomes;
    public int biomeCount = 3;
    [Tooltip("Does it have small places to rest?")]
    public bool hasRest = true;
    public int cores = 3;
    [Tooltip("The player has to beat it instead of finding cores. It's as far away as a core would be.")]
    public bool hasBoss = false;
    [Tooltip("How far the cores are from the lift, in chunks.")]
    public float minCoreDistance = 2.5f;
    public float maxCoreDistance = 3.5f;
    [Header("Compared to the first floor")]
    public float monsterAmount = 1f;
    [Tooltip("The health of monsters.")]
    public float strength = 1f;
    [Tooltip("Everything that hurts the player.")]
    public float damage = 1f;
    [Tooltip("How much the gold lying around and in chests is worth.")]
    public float gold = 1f;
    [Tooltip("How much of the gold on their prefab monsters drop. Low at the start, so the first shop isn't sold out right away.")]
    public float monsterGold = 1f;
    [Range(0f, 1f), Tooltip("How often the tougher one of two random monsters is taken.")]
    public float tougherChance = 0f;
}

//The floors of a run, one below the other. Every floor is its own endless cave in the same scene.
//If this is disabled, CaveGenerator makes one cave with all of its own biomes instead.
[RequireComponent(typeof(CaveGenerator))]
public class CaveFloors : MonoBehaviour
{
    public Floor[] floors;
    public CaveBiome restBiome;
    [Tooltip("How common places to rest are, compared to 1 for the other biomes.")]
    public float restSize = 0.08f;

    [Header("Every core the player takes")]
    [Tooltip("The first one is a gentle step. 0.1 is 10% more monsters.")]
    public float moreMonstersFirstCore = 0.1f;
    [Tooltip("For every core after the first one.")]
    public float moreMonstersPerCore = 0.15f;
    public float moreTougherPerCore = 0.03f;

    [Header("Gold")]
    public GoldPickup goldPrefab;

    //Null if there are no floors.
    public static CaveFloors Instance { get; private set; }

    public Floor Current => floors[Mathf.Clamp(RunProgress.Floor, 0, floors.Length - 1)];
    public bool IsLast => RunProgress.Floor >= floors.Length - 1;

    private RunGoal goal;

    //How many monsters there should be, compared to a first floor without any cores taken.
    public static float MonsterAmount => Instance != null ? Instance.Current.monsterAmount * (1 + Instance.MoreForCores) : 1;
    public static float Strength => Instance != null ? Instance.Current.strength : 1;

    public static float Damage => Instance != null ? Instance.Current.damage : 1;

    private int Cores => goal != null ? goal.Collected : 0;
    private float MoreForCores => Cores > 0 ? moreMonstersFirstCore + (Cores - 1) * moreMonstersPerCore : 0;

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    //Called by CaveGenerator before anything else. Returns the biomes of this floor. The first one is around the lift.
    public List<CaveBiome> Begin(int seed)
    {
        Instance = this;
        goal = GetComponent<RunGoal>();
        if (Tutorial.Instance != null)
        {
            return new List<CaveBiome> { Tutorial.Instance.biome };
        }
        RunProgress.Begin();

        System.Random random = new System.Random(seed + 11);
        List<CaveBiome> options = new List<CaveBiome>(Current.biomes);
        List<CaveBiome> picked = new List<CaveBiome>();
        while (picked.Count < Current.biomeCount && options.Count > 0)
        {
            int index = random.Next(options.Count);
            picked.Add(options[index]);
            options.RemoveAt(index);
        }
        //Never starts in the middle of the worst one.
        CaveBiome first = picked[0];
        foreach (CaveBiome biome in picked)
        {
            first = biome.minDistance < first.minDistance ? biome : first;
        }
        picked.Remove(first);
        picked.Insert(0, first);
        if (Current.hasRest)
        {
            picked.Add(restBiome);
        }
        return picked;
    }

    //After all upgrades are ready, because some change how much health there is.
    private void Start()
    {
        Inventory player = FindAnyObjectByType<Inventory>();
        if (player != null)
        {
            RunProgress.RestorePlayer(player, player.GetComponent<PlayerEnergy>());
        }
    }

    //--- Monsters ---

    public static GameObject PickMonster(CaveBiome biome)
    {
        GameObject monster = biome.monsters[Random.Range(0, biome.monsters.Length)];
        if (Instance != null && Random.value < Instance.Current.tougherChance + Instance.Cores * Instance.moreTougherPerCore)
        {
            GameObject other = biome.monsters[Random.Range(0, biome.monsters.Length)];
            if (other.GetComponent<Destructible>().health > monster.GetComponent<Destructible>().health)
            {
                monster = other;
            }
        }
        return monster;
    }

    //Use this for everything that attacks the player, so it's as strong as it should be on this floor.
    public static GameObject SpawnMonster(GameObject prefab, Vector2 position)
    {
        GameObject monster = Instantiate(prefab, position, Quaternion.identity);
        monster.GetComponent<Destructible>().health *= Strength;
        return monster;
    }

    //--- Gold ---

    //Gold that lies around is worth more on every floor.
    public static void DropGold(Vector2 position, float amount, bool growsWithFloor = true)
    {
        if (Instance != null && amount > 0)
        {
            float worth = growsWithFloor ? Instance.Current.gold : 1;
            GoldPickup gold = Instantiate(Instance.goldPrefab, position, Quaternion.identity);
            gold.Amount = Mathf.Max(CaveGenerator.RandomRound(amount * Random.Range(0.85f, 1.15f) * worth), 1);
        }
    }

    //For one of a swarm this can be less than 1. Then only some of them drop a coin.
    public static void DropMonsterGold(Vector2 position, float amount)
    {
        if (Instance != null)
        {
            int whole = CaveGenerator.RandomRound(amount * Random.Range(0.85f, 1.15f) * Instance.Current.monsterGold);
            if (whole > 0)
            {
                Instantiate(Instance.goldPrefab, position, Quaternion.identity).Amount = whole;
            }
        }
    }


}
