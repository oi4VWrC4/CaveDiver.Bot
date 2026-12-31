using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Random = UnityEngine.Random;

//Makes the cave endless. Only the chunks close to the player are there. As soon as one is out of range it's thrown
//away, with everything in it. If the player has been inside, it has different walls and monsters when they come back.
//Nothing is ever saved.
[RequireComponent(typeof(CaveGenerator), typeof(CaveWalls), typeof(CaveDecorator))]
public class CaveChunks : MonoBehaviour
{
    [Tooltip("Chunks closer to the player than this many tiles are made.")]
    public float loadDistance = 20f;
    [Tooltip("Chunks further away than this are thrown away. A bit more than Load Distance, or walking back and forth would make the same one again and again.")]
    public float removeDistance = 25f;
    [Tooltip("If the player gets this close to a missing chunk it's made at once, even if the game stutters. Has to be more than the screen shows.")]
    public float urgentDistance = 12f;

    [Header("Burrower")]
    [Tooltip("Can break out of the ground when the player enters a new part of the cave.")]
    public GameObject burrowerPrefab;
    [Range(0f, 1f)]
    public float burrowerChance = 0.5f;
    public float burrowerDelay = 3f;
    public int maxBurrowers = 2;
    public float burrowerMinDistance = 4f;
    public float burrowerMaxDistance = 6f;

    //When the player comes to a chunk for the first time, or for the first time since it changed.
    public event Action<CaveChunk> Entered;
    //After a chunk was thrown away.
    public event Action<Vector2Int> Removed;
    //After one was thrown away that the player has been to, so it will be different.
    public event Action<Vector2Int> Changed;

    const int BlocksPerFrame = 2;
    const float CleanupDelay = 2f;
    //Milliseconds per frame for making a chunk without a background thread.
    const float CalmBudget = 1.5f;
    const float HurriedBudget = 4f;

    private CaveGenerator generator;
    private CaveWalls walls;
    private CaveDecorator decorator;
    private Transform player;
    private readonly Dictionary<Vector2Int, int> versions = new Dictionary<Vector2Int, int>();
    private readonly HashSet<Vector2Int> entered = new HashSet<Vector2Int> { Vector2Int.zero };
    //Loading or removing a chunk. Only one at a time.
    private bool isBusy;
    private float nextCleanup;

    private void Start()
    {
        generator = GetComponent<CaveGenerator>();
        walls = GetComponent<CaveWalls>();
        decorator = GetComponent<CaveDecorator>();
        Inventory inventory = FindAnyObjectByType<Inventory>();
        if (inventory == null)
        {
            Debug.LogWarning("CaveChunks needs a player.", this);
            enabled = false;
            return;
        }
        player = inventory.transform;
    }

    private void Update()
    {
        Vector2 position = player.position;
        Vector2Int here = CaveChunk.At(position);
        Vector2Int? nearestMissing = null;
        for (int x = here.x - 1; x <= here.x + 1; x++)
        {
            for (int y = here.y - 1; y <= here.y + 1; y++)
            {
                Vector2Int chunk = new Vector2Int(x, y);
                float distance = CaveChunk.DistanceTo(chunk, position);
                if (distance > loadDistance || generator.Map.GetChunk(chunk) != null)
                {
                    continue;
                }
                if (distance < urgentDistance)
                {
                    LoadNow(chunk);
                }
                else if (!nearestMissing.HasValue || distance < CaveChunk.DistanceTo(nearestMissing.Value, position))
                {
                    nearestMissing = chunk;
                }
            }
        }

        if (entered.Add(here))
        {
            Entered?.Invoke(generator.Map.GetChunk(here));
            bool isArena = generator.Layout.arena != null && generator.Layout.arena.chunk == here;
            if (!isArena && generator.BiomeAt(position).hasBurrowers && Random.value < burrowerChance)
            {
                StartCoroutine(SpawnBurrower());
            }
        }
        if (Time.time >= nextCleanup)
        {
            nextCleanup = Time.time + CleanupDelay;
            RemoveLostEnemies();
        }
        if (isBusy)
        {
            return;
        }
        if (nearestMissing.HasValue)
        {
            StartCoroutine(Load(nearestMissing.Value));
            return;
        }
        foreach (CaveChunk chunk in generator.Map.Chunks)
        {
            if (CaveChunk.DistanceTo(chunk.position, position) > removeDistance)
            {
                StartCoroutine(Remove(chunk.position));
                return;
            }
        }
    }

    //--- Making chunks ---

    private int VersionOf(Vector2Int position)
    {
        return versions.TryGetValue(position, out int version) ? version : 0;
    }

    private void LoadNow(Vector2Int position)
    {
        CaveChunk chunk = CaveChunk.Make(generator.Layout, position, VersionOf(position));
        CaveMap map = generator.Map.With(chunk);
        List<CaveWalls.BlockData> data = walls.Prepare(map, generator.UsedSeed, CaveWalls.UsesLinearColors,
            CaveWalls.FindBlocks(map, position), new[] { position });
        data.ForEach(walls.CreateBlock);
        generator.Map = map;
        walls.UseBlocks(data);
        generator.FillNow(chunk);
    }

    private IEnumerator Load(Vector2Int position)
    {
        isBusy = true;
        CaveMap oldMap = generator.Map;
        CaveChunk chunk = null;
        List<CaveWalls.BlockData> data = null;
        CaveLayout layout = generator.Layout;
        int seed = generator.UsedSeed;
        int version = VersionOf(position);
        //Everything that needs Unity's own functions is looked up first, because those only work on the main thread.
        bool linearColors = CaveWalls.UsesLinearColors;
        if (HasThreads)
        {
            Task task = Task.Run(() =>
            {
                chunk = CaveChunk.Make(layout, position, version);
                CaveMap map = oldMap.With(chunk);
                //More than one thread would make the game stutter. There is plenty of time.
                data = walls.Prepare(map, seed, linearColors, CaveWalls.FindBlocks(map, position), new[] { position }, 1);
            });
            while (!task.IsCompleted)
            {
                yield return null;
            }
            if (task.IsFaulted)
            {
                Debug.LogException(task.Exception, this);
                enabled = false;
                yield break;
            }
        }
        else
        {
            //A task would never even start in a browser. So it's done here instead, a tiny bit every frame.
            yield return Spread(CaveChunk.MakeInSteps(layout, position, version, made => chunk = made), position);
            CaveMap map = oldMap.With(chunk);
            data = new List<CaveWalls.BlockData>();
            yield return Spread(walls.PrepareInSteps(map, seed, linearColors, CaveWalls.FindBlocks(map, position), new[] { position }, data), position);
        }

        //A few blocks per frame, to keep it smooth. They stay invisible for now.
        for (int i = 0; i < data.Count; i++)
        {
            walls.CreateBlock(data[i]);
            if (!HasThreads || i % BlocksPerFrame == BlocksPerFrame - 1)
            {
                yield return null;
            }
        }

        //It can be there already if the player came too close, or not fit anymore if they dug next to it.
        if (generator.Map.GetChunk(position) != null || NeighborChanged(oldMap, position))
        {
            walls.DiscardBlocks(data);
        }
        else
        {
            //Enemies that wandered off the edge could end up inside a wall.
            RemoveAll<EnemyBrain>(position);
            //Turning on the colliders is a lot of work too. It's far enough away that nobody notices the missing ones.
            generator.Map = generator.Map.With(chunk);
            foreach (CaveWalls.BlockData block in data)
            {
                walls.UseBlock(block);
                yield return null;
            }
            yield return generator.Fill(chunk);
        }
        isBusy = false;
    }

    private static bool HasThreads => Application.platform != RuntimePlatform.WebGLPlayer;

    //Does as many steps every frame as fit into a short time. More if the player gets close, so it's done before
    //the chunk has to be made at once.
    private IEnumerator Spread(IEnumerable<object> steps, Vector2Int chunk)
    {
        Stopwatch watch = Stopwatch.StartNew();
        foreach (object step in steps)
        {
            bool isCalm = CaveChunk.DistanceTo(chunk, player.position) - urgentDistance > 2;
            //Slow computers have fewer frames until the player is there, so each of them has to do more.
            float share = Time.unscaledDeltaTime * 1000 * (isCalm ? 0.1f : 0.25f);
            if (watch.Elapsed.TotalMilliseconds >= Mathf.Max(isCalm ? CalmBudget : HurriedBudget, Mathf.Min(share, 25)))
            {
                yield return null;
                watch.Restart();
            }
        }
    }

    private bool NeighborChanged(CaveMap oldMap, Vector2Int position)
    {
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                Vector2Int neighbor = position + new Vector2Int(x, y);
                if (oldMap.GetChunk(neighbor) != generator.Map.GetChunk(neighbor))
                {
                    return true;
                }
            }
        }
        return false;
    }

    //--- Throwing chunks away ---

    private IEnumerator Remove(Vector2Int position)
    {
        isBusy = true;
        foreach (object step in RemoveThings(position))
        {
            //It would have to be made again right away if the player suddenly came back. Then finish at once.
            if (CaveChunk.DistanceTo(position, player.position) > loadDistance)
            {
                yield return step;
            }
        }
        //Some may have walked in since the first step.
        RemoveAll<EnemyBrain>(position);
        //Last, because until then nothing may be made in its place.
        if (entered.Remove(position))
        {
            versions[position] = VersionOf(position) + 1;
            Changed?.Invoke(position);
        }
        generator.Map = generator.Map.Without(position);
        Removed?.Invoke(position);
        isBusy = false;
    }

    //Every step is meant to be done in a different frame, to keep it smooth.
    private IEnumerable<object> RemoveThings(Vector2Int position)
    {
        RemoveAll<EnemyBrain>(position);
        yield return null;
        RemoveAll<CollectibleTreasure>(position);
        RemoveAll<CollectibleKeys>(position);
        RemoveAll<LootChest>(position);
        RemoveAll<UpgradePickup>(position);
        RemoveAll<GoldPickup>(position);
        yield return null;
        RemoveAll<HiddenLoot>(position);
        RemoveAll<PowerCore>(position);
        RemoveAll<Web>(position);
        RemoveAll<Tripwire>(position);
        yield return null;
        RemoveAll<Lure>(position);
        RemoveAll<HealingPatch>(position);
        RemoveAll<LavaPool>(position);
        decorator.RemoveChunk(position);
        yield return null;
        foreach (object step in walls.RemoveChunk(position))
        {
            yield return step;
        }
    }

    //Enemies can walk through an opening into a chunk that isn't there. That's always far away from the player.
    private void RemoveLostEnemies()
    {
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (!generator.Map.IsLoaded(enemy.transform.position))
            {
                Destroy(enemy.gameObject);
            }
        }
    }

    private static void RemoveAll<T>(Vector2Int chunk) where T : Component
    {
        foreach (T thing in FindObjectsByType<T>())
        {
            if (CaveChunk.At(thing.transform.position) == chunk)
            {
                Destroy(thing.gameObject);
            }
        }
    }

    //--- Burrowers ---

    private IEnumerator SpawnBurrower()
    {
        yield return new WaitForSeconds(burrowerDelay);
        if (burrowerPrefab == null || FindObjectsByType<BurrowerBrain>().Length >= maxBurrowers || !generator.BiomeAt(player.position).hasBurrowers)
        {
            yield break;
        }
        List<Vector2Int> spots = generator.Map.GetOpenSpots();
        spots.RemoveAll(spot =>
        {
            float distance = Vector2.Distance(CaveGenerator.SpotCenter(spot), player.position);
            return distance < burrowerMinDistance || distance > burrowerMaxDistance;
        });
        if (spots.Count > 0)
        {
            CaveFloors.SpawnMonster(burrowerPrefab, CaveGenerator.SpotCenter(spots[Random.Range(0, spots.Count)]));
        }
    }
}
