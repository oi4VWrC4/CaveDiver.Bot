using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//Upgrades that have to do with the cave itself: Sniffer, Ore Sense, Seismic Sense, Shrapnel and Collapse.
//Arrays with a value per level start with level 0, which is not having the upgrade.
[RequireComponent(typeof(PlayerEnergy))]
public class CaveUpgrades : MonoBehaviour
{
    //In front of the darkness, because these things are sensed through the walls.
    const int SenseOrder = 150;

    [Header("Sniffer")]
    public float sniffDistance = 12f;
    public float sniffDelay = 1.6f;
    [Tooltip("How far away the battery can be that the arrow points to.")]
    public float arrowDistance = 35f;
    public Color batteryColor = new Color(1f, 0.85f, 0.35f);
    public Color mimicColor = new Color(1f, 0.25f, 0.2f);

    [Header("Ore Sense")]
    public HiddenLoot hiddenLootPrefab;
    public GameObject batteryPrefab;
    public UpgradePickup upgradePrefab;
    public float hiddenLootPerChunk = 1.4f;
    public float hiddenLootSpacing = 8f;
    [Tooltip("Never further than this many tiles from the closest tunnel.")]
    public int hiddenLootDepth = 4;
    public float[] lootDistance = { 0, 7, 11, 11 };
    public int[] lootBatteries = { 1, 1, 2, 2 };
    [Range(0f, 1f), Tooltip("Chance for an upgrade at level 3.")]
    public float lootUpgradeChance = 0.35f;

    [Header("Seismic Sense")]
    public Color seismicColor = new Color(1f, 0.5f, 0.2f);
    [Tooltip("How long enemies in a new part of the cave show through the rock.")]
    public float seismicTime = 5f;
    [Tooltip("Energy for every new part of the cave from level 2 on.")]
    public float seismicEnergy = 10f;
    [Tooltip("How long enemies there are stunned at level 3.")]
    public float seismicStun = 3f;

    [Header("Shrapnel")]
    public float[] shrapnelDistance = { 0, 2.5f, 4, 4 };
    public float[] shrapnelDamage = { 0, 0.5f, 1, 1 };
    [Tooltip("How far pieces bounce to another enemy at level 3.")]
    public float shrapnelBounce = 3.5f;

    [Header("Collapse")]
    [Tooltip("Seconds until a tunnel caves in.")]
    public float collapseDelay = 4f;
    [Tooltip("Never this close to the player.")]
    public float collapseDistance = 2.4f;
    public float crushDamage = 10f;
    public float collapseStunRadius = 4f;
    public float collapseStun = 2f;
    public Sprite rubbleSprite;
    public Material rubbleMaterial;

    //One step of a tunnel, with the tiles that were rock before.
    private class TunnelPart
    {
        public List<Vector2Int> tiles;
        public float time;
    }

    private readonly List<TunnelPart> tunnel = new List<TunnelPart>();
    private readonly List<HiddenLoot> hiddenLoot = new List<HiddenLoot>();
    //The version of every chunk that already has its hidden loot.
    private readonly Dictionary<Vector2Int, int> lootVersions = new Dictionary<Vector2Int, int>();
    private PlayerEnergy energy;
    private LineRenderer batteryArrow;
    private float nextSniff;
    private float nextCheck;
    private float nextCollapse;

    private Vector2 Position => transform.position;
    private static CavePaths Paths => CavePaths.Instance;

    private void Start()
    {
        energy = GetComponent<PlayerEnergy>();
        if (Paths == null || CaveDigger.Instance == null)
        {
            enabled = false;
            return;
        }
        CaveDigger.Instance.Dug += RockWasDug;
        CaveChunks chunks = Paths.GetComponent<CaveChunks>();
        chunks.Entered += EnteredChunk;
        chunks.Removed += ChunkWasRemoved;
        batteryArrow = Effects.CreateArrow(batteryColor, SenseOrder);
    }

    private void Update()
    {
        UpdateSniffer();
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.2f;
            UpdateHiddenLoot();
        }
        if (Time.time >= nextCollapse && tunnel.Count > 0)
        {
            nextCollapse = Time.time + 0.3f;
            CollapseTunnel();
        }
    }

    private void RockWasDug(List<Vector2Int> tiles)
    {
        ThrowShrapnel(Middle(tiles));
        if (UpgradeProgress.Level(UpgradeId.Collapse) > 0)
        {
            tunnel.Add(new TunnelPart { tiles = tiles, time = Time.time });
        }
    }

    private static Vector2 Middle(List<Vector2Int> tiles)
    {
        Vector2 sum = Vector2.zero;
        foreach (Vector2Int tile in tiles)
        {
            sum += tile + Vector2.one * 0.5f;
        }
        return sum / tiles.Count;
    }

    //The tunnel is gone together with the chunk it was in, and there can be a new way through that place later.
    private void ChunkWasRemoved(Vector2Int chunk)
    {
        tunnel.RemoveAll(part => part.tiles.Exists(tile => CaveChunk.At(tile.x, tile.y) == chunk));
    }

    //--- Sniffer ---

    private void UpdateSniffer()
    {
        int level = UpgradeProgress.Level(UpgradeId.Sniffer);
        if (level == 0)
        {
            batteryArrow.enabled = false;
            return;
        }
        if (Time.time < nextSniff && level < 2)
        {
            return;
        }

        bool pulses = Time.time >= nextSniff;
        if (pulses)
        {
            nextSniff = Time.time + sniffDelay;
        }
        Vector2? nearest = null;
        foreach (CollectibleTreasure battery in FindObjectsByType<CollectibleTreasure>())
        {
            Sniff(battery.transform.position, batteryColor, pulses, ref nearest);
        }
        foreach (MimicBrain mimic in FindObjectsByType<MimicBrain>())
        {
            if (!mimic.IsDisguised)
            {
                continue;
            }
            //Below level 3 it smells just like a real battery.
            if (level < 3)
            {
                Sniff(mimic.transform.position, batteryColor, pulses, ref nearest);
            }
            else if (pulses && Vector2.Distance(mimic.transform.position, Position) < sniffDistance)
            {
                Effects.Ring(mimic.transform.position, 0.9f, mimicColor, 1f, SenseOrder);
            }
        }

        batteryArrow.enabled = false;
        if (level >= 2 && nearest.HasValue && Vector2.Distance(nearest.Value, Position) is var distance && distance > 1.5f && distance < arrowDistance)
        {
            Effects.PointArrow(batteryArrow, Position, nearest.Value, 1.2f);
        }
    }

    private void Sniff(Vector2 position, Color color, bool pulses, ref Vector2? nearest)
    {
        if (pulses && Vector2.Distance(position, Position) < sniffDistance)
        {
            Effects.Ring(position, 0.7f, color, 1f, SenseOrder);
        }
        if (!nearest.HasValue || Vector2.Distance(position, Position) < Vector2.Distance(nearest.Value, Position))
        {
            nearest = position;
        }
    }

    //--- Ore Sense ---

    private void UpdateHiddenLoot()
    {
        int level = UpgradeProgress.Level(UpgradeId.OreSense);
        if (level > 0)
        {
            foreach (CaveChunk chunk in Paths.Map.Chunks)
            {
                if (!lootVersions.TryGetValue(chunk.position, out int version) || version != chunk.version)
                {
                    lootVersions[chunk.position] = chunk.version;
                    PlaceHiddenLoot(chunk);
                }
            }
        }
        //Some disappear together with their chunk.
        hiddenLoot.RemoveAll(loot => loot == null);
        for (int i = hiddenLoot.Count - 1; i >= 0; i--)
        {
            HiddenLoot loot = hiddenLoot[i];
            loot.visibleDistance = lootDistance[level];
            Vector2 position = loot.transform.position;
            if (IsRock(Paths.Map, position))
            {
                continue;
            }
            hiddenLoot.RemoveAt(i);
            Destroy(loot.gameObject);
            for (int j = 0; j < lootBatteries[level]; j++)
            {
                Instantiate(batteryPrefab, position + new Vector2((j - (lootBatteries[level] - 1) / 2f) * 0.5f, 0), Quaternion.identity);
            }
            if (level >= 3 && Random.value < lootUpgradeChance)
            {
                UpgradePickup.Drop(upgradePrefab, position + Vector2.up * 0.3f);
            }
        }
    }

    private static bool IsRock(CaveMap map, Vector2 position)
    {
        return map.IsWall(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));
    }

    private void PlaceHiddenLoot(CaveChunk chunk)
    {
        int left = CaveGenerator.RandomRound(hiddenLootPerChunk);
        for (int attempt = 0; attempt < 150 && left > 0; attempt++)
        {
            //Not at the edge, because the next chunk may not be there yet.
            int margin = hiddenLootDepth + 1;
            Vector2Int spot = chunk.Corner + new Vector2Int(Random.Range(margin, CaveChunk.Size - margin - 1), Random.Range(margin, CaveChunk.Size - margin - 1));
            Vector2 position = CaveGenerator.SpotCenter(spot);
            if (IsDeepInRock(Paths.Map, spot) && !hiddenLoot.Exists(other => other != null && Vector2.Distance(other.transform.position, position) < hiddenLootSpacing))
            {
                hiddenLoot.Add(Instantiate(hiddenLootPrefab, position, Quaternion.Euler(0, 0, Random.Range(0f, 360f))));
                left--;
            }
        }
    }

    //Rock all around it, but not too far from a tunnel.
    private bool IsDeepInRock(CaveMap map, Vector2Int spot)
    {
        bool isNearTunnel = false;
        for (int x = -hiddenLootDepth; x <= hiddenLootDepth + 1; x++)
        {
            for (int y = -hiddenLootDepth; y <= hiddenLootDepth + 1; y++)
            {
                Vector2Int tile = spot + new Vector2Int(x, y);
                if (map.IsWall(tile.x, tile.y))
                {
                    continue;
                }
                if (x >= -1 && x <= 2 && y >= -1 && y <= 2)
                {
                    return false;
                }
                isNearTunnel = true;
            }
        }
        return isNearTunnel;
    }

    //--- Seismic Sense ---

    private void EnteredChunk(CaveChunk chunk)
    {
        int level = UpgradeProgress.Level(UpgradeId.SeismicSense);
        if (level == 0)
        {
            return;
        }
        Effects.Ring(Position, 3f, seismicColor, 0.8f, SenseOrder);
        if (level >= 2)
        {
            energy.Recharge(seismicEnergy);
        }
        List<EnemyBrain> enemies = EnemyBrain.All.FindAll(enemy => CaveChunk.At(enemy.transform.position) == chunk.position);
        if (level >= 3)
        {
            enemies.ForEach(enemy => enemy.Stun(seismicStun));
        }
        StartCoroutine(ShowThroughRock(enemies));
    }

    private IEnumerator ShowThroughRock(List<EnemyBrain> enemies)
    {
        for (float passed = 0; passed < seismicTime; passed += 0.8f)
        {
            foreach (EnemyBrain enemy in enemies)
            {
                if (enemy != null)
                {
                    Effects.Ring(enemy.transform.position, 0.7f, seismicColor, 0.8f, SenseOrder);
                }
            }
            yield return new WaitForSeconds(0.8f);
        }
    }

    //--- Shrapnel ---

    private void ThrowShrapnel(Vector2 from)
    {
        int level = UpgradeProgress.Level(UpgradeId.Shrapnel);
        if (level == 0)
        {
            return;
        }
        List<EnemyBrain> hit = new List<EnemyBrain>();
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            Vector2 position = enemy.transform.position;
            //Seen from the player, because the middle of the rock can still be covered by its old edge.
            if (Vector2.Distance(from, position) > shrapnelDistance[level] || !Paths.CanSee(Position, position) || hit.Contains(enemy))
            {
                continue;
            }
            HitWithShrapnel(enemy, from, level, hit);
            if (level >= 3)
            {
                EnemyBrain second = EnemyBrain.All.Find(other => !hit.Contains(other)
                    && Vector2.Distance(other.transform.position, position) < shrapnelBounce && Paths.CanSee(position, other.transform.position));
                if (second != null)
                {
                    HitWithShrapnel(second, position, level, hit);
                }
            }
        }
    }

    private void HitWithShrapnel(EnemyBrain enemy, Vector2 from, int level, List<EnemyBrain> hit)
    {
        Effects.Line(from, enemy.transform.position, new Color(0.75f, 0.65f, 0.55f), 0.07f, 0.2f);
        hit.Add(enemy);
        enemy.Hit(shrapnelDamage[level]);
    }

    //--- Collapse ---

    //The oldest parts first, so what's left of a tunnel always stays in one piece.
    private void CollapseTunnel()
    {
        List<Vector2Int> tiles = new List<Vector2Int>();
        int count = 0;
        while (count < tunnel.Count && Time.time >= tunnel[count].time + collapseDelay && CanCollapse(tunnel[count]))
        {
            tiles.AddRange(tunnel[count].tiles);
            count++;
        }
        if (count == 0)
        {
            return;
        }

        //Being closed in is fine with a drill. There is always enough energy for that, because it slowly comes back.
        bool canDigOut = UpgradeProgress.GetAbilities().Exists(ability => ability.id == UpgradeId.Drill);
        if (!CaveDigger.Instance.Refill(tiles, Position, canDigOut))
        {
            //It became the only way to somewhere. Then it stays.
            if (Time.time > tunnel[0].time + collapseDelay + 15)
            {
                tunnel.RemoveRange(0, count);
            }
            return;
        }
        tunnel.RemoveRange(0, count);
        SoundPlayer.PlayFrom("settle", Middle(tiles));

        int level = UpgradeProgress.Level(UpgradeId.Collapse);
        Vector2 middle = Middle(tiles);
        CaveMap map = Paths.Map;
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (IsRock(map, enemy.transform.position))
            {
                enemy.Hit(crushDamage);
                MoveToFloor(map, enemy.transform);
            }
            else if (level >= 3 && Vector2.Distance(enemy.transform.position, middle) < collapseStunRadius)
            {
                enemy.Stun(collapseStun);
            }
        }
        foreach (CollectibleTreasure battery in FindObjectsByType<CollectibleTreasure>())
        {
            MoveToFloor(map, battery.transform);
        }
        foreach (UpgradePickup pickup in FindObjectsByType<UpgradePickup>())
        {
            MoveToFloor(map, pickup.transform);
        }

        Effects.Ring(middle, level >= 3 ? collapseStunRadius : 1.5f, new Color(0.7f, 0.6f, 0.5f), 0.5f);
        LeaveRubble(map, middle);
    }

    private bool CanCollapse(TunnelPart part)
    {
        bool crushes = UpgradeProgress.Level(UpgradeId.Collapse) >= 2;
        List<EnemyBrain> enemies = EnemyBrain.All;
        foreach (Vector2Int tile in part.tiles)
        {
            Vector2 center = tile + Vector2.one * 0.5f;
            if (Vector2.Distance(center, Position) < collapseDistance
                || (!crushes && enemies.Exists(enemy => Vector2.Distance(center, enemy.transform.position) < 1)))
            {
                return false;
            }
        }
        return true;
    }

    private static void MoveToFloor(CaveMap map, Transform thing)
    {
        if (!IsRock(map, thing.position))
        {
            return;
        }
        Vector2 nearest = Vector2.zero;
        float nearestDistance = float.MaxValue;
        foreach (Vector2Int spot in map.GetOpenSpots())
        {
            float distance = Vector2.Distance(CaveGenerator.SpotCenter(spot), thing.position);
            if (distance < nearestDistance)
            {
                nearest = CaveGenerator.SpotCenter(spot);
                nearestDistance = distance;
            }
        }
        thing.position = new Vector3(nearest.x, nearest.y, thing.position.z);
        if (thing.TryGetComponent(out Rigidbody2D body))
        {
            body.position = nearest;
        }
    }

    //A few loose rocks next to where it caved in.
    private void LeaveRubble(CaveMap map, Vector2 middle)
    {
        if (rubbleSprite == null)
        {
            return;
        }
        for (int i = 0; i < 12; i++)
        {
            Vector2 position = middle + Random.insideUnitCircle * 2.5f;
            if (!IsRock(map, position) && !Paths.IsBlocked(position))
            {
                SpriteRenderer rubble = new GameObject("Rubble").AddComponent<SpriteRenderer>();
                rubble.sprite = rubbleSprite;
                rubble.sharedMaterial = rubbleMaterial;
                rubble.sortingOrder = -9;
                rubble.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 0, Random.Range(0f, 360f)));
                Destroy(rubble.gameObject, 20);
                return;
            }
        }
    }
}
