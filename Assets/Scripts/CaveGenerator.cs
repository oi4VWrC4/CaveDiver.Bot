using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//Starts the endless cave: makes the first chunks before the game begins and puts the player in the middle.
//Also fills every new chunk with monsters, batteries and chests. CaveChunks makes the other chunks while playing.
//Runs before other scripts so it can turn off the old WalkerGenerator before that builds a map too.
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(CaveWalls), typeof(CaveDecorator))]
public class CaveGenerator : MonoBehaviour
{
    [Tooltip("0 makes a new cave every time. Any other number always gives the same one.")]
    public int seed = 0;
    public CaveSettings settings = new CaveSettings();

    [Header("Biomes")]
    [Tooltip("Only used without CaveFloors: where every run starts.")]
    public CaveBiome startBiome;
    [Tooltip("Only used without CaveFloors: all of these are in every run. Their Size and Min Distance decide how common they are, and where.")]
    public CaveBiome[] otherBiomes;

    [Header("Monsters")]
    [Tooltip("No monsters appear within this many tiles of the player.")]
    public float safeRadius = 8f;
    [Tooltip("Monsters appear at least this many tiles apart.")]
    public float monsterSpacing = 4f;
    [Tooltip("How many more monsters there are for every chunk away from the start. 0.08 is 8% more.")]
    public float moreMonstersPerChunk = 0.08f;
    [Tooltip("Never more than this many times the normal amount.")]
    public float mostMonsters = 2f;

    [Header("Batteries and chests")]
    public GameObject batteryPrefab;
    public float batteriesPerChunk = 2.7f;
    [Tooltip("Pieces of gold, and what one is worth on the first floor.")]
    public float goldPerChunk = 1.7f;
    public float goldAmount = 4f;
    public GameObject chestPrefab;
    public float chestsPerChunk = 0.9f;
    [Tooltip("Nothing lies within this many tiles of the player.")]
    public float itemStartDistance = 10f;
    [Tooltip("Batteries and chests lie at least this many tiles apart.")]
    public float itemSpacing = 8f;
    [Range(0f, 1f), Tooltip("How many of the chests in places to rest are left out.")]
    public float fewerWhereResting = 0.6f;
    [Range(0f, 1f), Tooltip("A place that changed after the player left has this much of the normal batteries and chests, so walking back and forth isn't worth it.")]
    public float lootAfterChange = 0.5f;

    //CaveChunks and CaveDigger replace this when the cave changes.
    public CaveMap Map { get; set; }
    public CaveLayout Layout { get; private set; }
    public int UsedSeed { get; private set; }
    //The region numbers in the cave are positions in this list.
    public List<CaveBiome> Biomes { get; private set; }

    private CaveWalls walls;
    private CaveDecorator decorator;
    private RunGoal goal;
    private Transform player;

    private void Awake()
    {
        WalkerGenerator oldGenerator = FindAnyObjectByType<WalkerGenerator>();
        if (oldGenerator != null)
        {
            Debug.Log("CaveGenerator is making the map, so " + oldGenerator.name + " was turned off. Disable the CaveGenerator object to use it again.", this);
            oldGenerator.gameObject.SetActive(false);
        }

        if (TryGetComponent(out Tutorial tutorial))
        {
            tutorial.Begin(this);
        }
        UsedSeed = Tutorial.Instance != null ? TutorialCave.Seed : seed != 0 ? seed : Random.Range(1, int.MaxValue / 2);
        Debug.Log("Cave seed: " + UsedSeed, this);

        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        walls = GetComponent<CaveWalls>();
        decorator = GetComponent<CaveDecorator>();
        goal = GetComponent<RunGoal>();
        List<CaveRegion> regions;
        if (TryGetComponent(out CaveFloors floors) && floors.enabled)
        {
            Biomes = floors.Begin(UsedSeed);
            regions = Biomes.ConvertAll(biome =>
                new CaveRegion { types = biome.caveTypes, size = biome == floors.restBiome ? floors.restSize : biome.size });
        }
        else
        {
            Biomes = new List<CaveBiome> { startBiome };
            Biomes.AddRange(otherBiomes);
            regions = Biomes.ConvertAll(biome =>
                new CaveRegion { types = biome.caveTypes, size = biome.size, minDistance = biome.minDistance });
        }
        Layout = new CaveLayout(settings, UsedSeed, regions) { tutorial = Tutorial.Instance != null ? new TutorialCave() : null };
        walls.SetBiomes(Biomes);

        Inventory inventory = FindAnyObjectByType<Inventory>();
        if (inventory != null)
        {
            player = inventory.transform;
            Vector3 startPosition = SpotCenter(CaveLayout.Start);
            startPosition.z = player.position.z;
            player.position = startPosition;
        }
        if (goal != null)
        {
            goal.Begin(this);
        }
        MakeFirstChunks();
    }

    private void MakeFirstChunks()
    {
        List<Vector2Int> positions = new List<Vector2Int>();
        float loadDistance = GetComponent<CaveChunks>().loadDistance;
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                Vector2Int position = new Vector2Int(x, y);
                if (Layout.tutorial == null && CaveChunk.DistanceTo(position, SpotCenter(CaveLayout.Start)) <= loadDistance)
                {
                    positions.Add(position);
                }
            }
        }
        if (Layout.tutorial != null)
        {
            //All of it, because no others are made later.
            positions = Layout.tutorial.GetChunks();
        }
        CaveChunk[] chunks = new CaveChunk[positions.Count];
        CaveWalls.ForAll(chunks.Length, -1, i => chunks[i] = CaveChunk.Make(Layout, positions[i], 0));
        Map = new CaveMap(chunks);

        List<Vector2Int> blocks = new List<Vector2Int>();
        foreach (Vector2Int position in positions)
        {
            foreach (Vector2Int block in CaveWalls.FindBlocks(Map, position))
            {
                if (!blocks.Contains(block))
                {
                    blocks.Add(block);
                }
            }
        }
        List<CaveWalls.BlockData> data = walls.Prepare(Map, UsedSeed, CaveWalls.UsesLinearColors, blocks, positions);
        data.ForEach(walls.CreateBlock);
        walls.UseBlocks(data);
        //So the tutorial has the same decorations every time. Everything after it stays random.
        Random.State state = Random.state;
        if (Layout.tutorial != null)
        {
            Random.InitState(TutorialCave.Seed);
        }
        foreach (CaveChunk chunk in chunks)
        {
            FillNow(chunk);
        }
        if (Layout.tutorial != null)
        {
            Random.state = state;
        }
    }

    public CaveBiome BiomeAt(Vector2 position)
    {
        int x = Mathf.FloorToInt(position.x);
        int y = Mathf.FloorToInt(position.y);
        CaveChunk chunk = Map.ChunkAt(x, y);
        return Biomes[chunk != null ? chunk.RegionAt(x, y) : Layout.RegionAt(x, y)];
    }

    //A spot is 2x2 tiles, so its center is one tile up and right from its bottom left corner.
    public static Vector2 SpotCenter(Vector2Int spot)
    {
        return new Vector2(spot.x + 1, spot.y + 1);
    }

    //--- Filling chunks ---

    //Everything in one frame.
    public void FillNow(CaveChunk chunk)
    {
        IEnumerator steps = Fill(chunk);
        while (steps.MoveNext())
        {
        }
    }

    //As a coroutine it's spread over several frames, to keep it smooth.
    public IEnumerator Fill(CaveChunk chunk)
    {
        foreach (object step in decorator.Decorate(chunk))
        {
            yield return step;
        }

        if (TryGetComponent(out BossFight boss) && boss.Fill(chunk))
        {
            yield break;
        }

        List<Vector2Int> spots = chunk.GetOpenSpots();
        if (goal != null)
        {
            goal.ChunkWasMade(chunk, spots);
        }
        if (Tutorial.Instance != null)
        {
            Tutorial.Instance.Fill(chunk);
            yield break;
        }
        yield return null;

        float loot = (chunk.version > 0 ? lootAfterChange : 1) * AverageLoot(chunk);
        List<Vector2> items = new List<Vector2>();
        int chestCount = RandomRound(chestsPerChunk * loot);
        PickItemPositions(chunk, spots, items, chestCount);
        for (int i = 0; i < items.Count; i++)
        {
            if (BiomeAt(items[i]).healPerSecond <= 0 || Random.value >= fewerWhereResting)
            {
                Instantiate(chestPrefab, items[i], Quaternion.identity);
            }
        }
        if (CaveFloors.Instance != null)
        {
            int firstGold = items.Count;
            PickItemPositions(chunk, spots, items, firstGold + RandomRound(goldPerChunk * loot));
            for (int i = firstGold; i < items.Count; i++)
            {
                CaveFloors.DropGold(items[i], goldAmount);
            }
        }
        int firstBattery = items.Count;
        PickItemPositions(chunk, spots, items, firstBattery + RandomRound(batteriesPerChunk * loot));
        for (int i = firstBattery; i < items.Count; i++)
        {
            Instantiate(batteryPrefab, items[i], Quaternion.identity);
        }
        yield return null;

        float amount = Mathf.Min(1 + chunk.position.magnitude * moreMonstersPerChunk, mostMonsters) * CaveFloors.MonsterAmount;
        List<Vector2> monsters = new List<Vector2>();
        for (int i = 0; i < Biomes.Count; i++)
        {
            CaveBiome biome = Biomes[i];
            int region = i;
            int floorTiles = CountFloor(chunk, region);
            if (floorTiles == 0 || biome.monsters == null || biome.monsters.Length == 0)
            {
                continue;
            }
            int first = monsters.Count;
            int count = RandomRound(floorTiles / Mathf.Max(biome.tilesPerMonster, 1) * amount);
            PickPositions(spots.FindAll(spot => chunk.RegionAt(spot.x, spot.y) == region), monsters, first + count, safeRadius, monsterSpacing);
            for (int j = first; j < monsters.Count; j++)
            {
                CaveFloors.SpawnMonster(CaveFloors.PickMonster(biome), monsters[j]);
                yield return null;
            }
        }
    }

    //Dead ends first, to reward exploring. Then anywhere, if there weren't enough of them.
    private void PickItemPositions(CaveChunk chunk, List<Vector2Int> spots, List<Vector2> positions, int count)
    {
        PickPositions(chunk.deadEnds, positions, count, itemStartDistance, itemSpacing);
        PickPositions(spots, positions, count, itemStartDistance, itemSpacing);
    }

    //Picks random spots from the list that are far enough from the player, and from the positions that are already used.
    private void PickPositions(List<Vector2Int> spots, List<Vector2> positions, int count, float playerDistance, float spacing)
    {
        spots = new List<Vector2Int>(spots);
        while (positions.Count < count && spots.Count > 0)
        {
            int index = Random.Range(0, spots.Count);
            Vector2 position = SpotCenter(spots[index]);
            spots.RemoveAt(index);

            bool tooClose = (player != null && Vector2.Distance(position, player.position) < playerDistance) || LavaPool.IsNear(position, 0.6f);
            foreach (Vector2 other in positions)
            {
                tooClose = tooClose || Vector2.Distance(position, other) < spacing;
            }
            if (!tooClose)
            {
                positions.Add(position);
            }
        }
    }

    //Some biomes have more loot than others, and a chunk can be in several of them.
    private float AverageLoot(CaveChunk chunk)
    {
        float total = 0;
        float loot = 0;
        for (int i = 0; i < Biomes.Count; i++)
        {
            int floorTiles = CountFloor(chunk, i);
            total += floorTiles;
            loot += floorTiles * Biomes[i].loot;
        }
        return total > 0 ? loot / total : 1;
    }

    private static int CountFloor(CaveChunk chunk, int region)
    {
        int count = 0;
        Vector2Int corner = chunk.Corner;
        for (int x = corner.x; x < corner.x + CaveChunk.Size; x++)
        {
            for (int y = corner.y; y < corner.y + CaveChunk.Size; y++)
            {
                if (!chunk.IsWall(x, y) && chunk.RegionAt(x, y) == region)
                {
                    count++;
                }
            }
        }
        return count;
    }

    //2.3 becomes 2 most of the time and sometimes 3, so small numbers still count.
    public static int RandomRound(float number)
    {
        return Mathf.FloorToInt(number + Random.value);
    }
}
