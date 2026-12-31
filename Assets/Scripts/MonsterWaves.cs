using UnityEngine;

//New monsters keep coming while the player is on a floor, faster with every core they take.
//They always appear out of sight. Nothing comes while the player is resting.
[RequireComponent(typeof(CaveGenerator), typeof(CavePaths))]
public class MonsterWaves : MonoBehaviour
{
    public float firstDelay = 25f;
    [Tooltip("Seconds between two monsters, when there are as many as normal.")]
    public float delay = 16f;
    [Tooltip("In tiles from the player. Has to be more than the screen shows.")]
    public float minDistance = 14f;
    public float maxDistance = 22f;
    [Tooltip("None come if there are already this many around the player. Goes up with the normal amount of monsters.")]
    public float nearbyLimit = 9f;
    [Tooltip("Never more than this in the whole cave, to keep it smooth. A swarm counts as one.")]
    public int totalLimit = 70;
    [Range(0f, 1f), Tooltip("How many of them know where the player is when they appear.")]
    public float hunterChance = 0.5f;

    [Tooltip("How many seconds longer than normal those keep looking, because it's a long way.")]
    public float hunterPatience = 12f;

    private CaveGenerator generator;
    private CavePaths paths;
    private Inventory player;
    private float nextTime;

    private void Start()
    {
        generator = GetComponent<CaveGenerator>();
        paths = GetComponent<CavePaths>();
        player = FindAnyObjectByType<Inventory>();
        nextTime = Time.time + firstDelay;
    }

    private void Update()
    {
        if (player == null || Time.time < nextTime)
        {
            return;
        }
        nextTime = Time.time + delay * Random.Range(0.7f, 1.3f) / CaveFloors.MonsterAmount;
        if (!player.IsGhost && !BossFight.IsFighting && generator.BiomeAt(player.transform.position).healPerSecond <= 0 && HasRoom())
        {
            Spawn();
        }
    }

    private bool HasRoom()
    {
        int total = 0;
        int nearby = 0;
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (enemy.IsExtra)
            {
                continue;
            }
            total++;
            nearby += Vector2.Distance(enemy.transform.position, player.transform.position) < maxDistance ? 1 : 0;
        }
        return total < totalLimit && nearby < nearbyLimit * CaveFloors.MonsterAmount;
    }

    //Returns null if there was no good place this time.
    public EnemyBrain Spawn()
    {
        Vector2 center = player.transform.position;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            Vector2 direction = Quaternion.Euler(0, 0, Random.Range(0f, 360f)) * Vector2.right;
            Vector2Int spot = Vector2Int.FloorToInt(center + direction * Random.Range(minDistance + 1, maxDistance - 1));
            Vector2 position = CaveGenerator.SpotCenter(spot);
            if (!generator.Map.IsOpenSpot(spot.x, spot.y) || LavaPool.IsNear(position, 0.6f) || paths.IsBlocked(position))
            {
                continue;
            }
            CaveBiome biome = generator.BiomeAt(position);
            if (biome.healPerSecond > 0 || biome.monsters.Length == 0)
            {
                continue;
            }
            EnemyBrain monster = CaveFloors.SpawnMonster(CaveFloors.PickMonster(biome), position).GetComponent<EnemyBrain>();
            //These wait for the player instead.
            bool waits = monster is AnglerBrain || monster is HuskBrain || monster is MimicBrain;
            if (!waits && Random.value < hunterChance)
            {
                monster.Alert(hunterPatience);
            }
            return monster;
        }
        return null;
    }
}
