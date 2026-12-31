using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

//The end of the game: the cave itself is alive, and this is its heart. It's closed as long as there are eyes in the walls.
//The eyes shut in the light, so they have to be shot in the dark. A single one on the way in teaches that.
//It has three phases, one for every third of its health:
//1. Rings of bile, and mites.
//2. The eyes crawl along the wall, and tentacles come out of the floor.
//3. The heart can't close anymore, but the walls move in. This is the only place where the player may see the cave change.
//Only used on a floor with hasBoss.
[RequireComponent(typeof(CaveGenerator), typeof(CaveDigger))]
public class BossFight : MonoBehaviour
{
    private enum State { Waiting, GateOpen, Fighting, Beaten }

    public BossEye eyePrefab;
    public BossHeart heartPrefab;
    public Bile bilePrefab;
    public GameObject mitePrefab;
    public BossBar barPrefab;
    public BossTentacle tentaclePrefab;

    [Header("Rounds")]
    public int eyeCount = 3;
    [Tooltip("The heart has health for this many rounds.")]
    public int rounds = 3;
    public float openTime = 10f;
    [Tooltip("The gate closes when the player is this close to the heart.")]
    public float startDistance = 9f;

    [Header("Bile")]
    [Tooltip("Seconds between two rings, at the start and at the end of the fight.")]
    public float firstRingDelay = 5f;
    public float lastRingDelay = 3.2f;
    public float ringWarning = 1f;
    public int dropsPerRing = 26;
    [Tooltip("How many drops are missing in each of the two gaps.")]
    public int gapSize = 4;
    public float bileSpeed = 2.7f;

    [Header("Mites")]
    [Tooltip("Seconds between two swarms.")]
    public float miteDelay = 16f;
    [Tooltip("No new swarm while there are still this many monsters.")]
    public int mostMites = 3;

    [Header("Second phase")]
    [Tooltip("Tiles per second along the wall.")]
    public float eyeSpeed = 1.2f;
    [Tooltip("Seconds between two tentacles.")]
    public float tentacleDelay = 4f;

    [Header("Third phase")]
    [Tooltip("The walls stop at this distance from the heart. The pillars still need room to walk around them on the inside.")]
    public float smallestRadius = 9f;
    public float closeStep = 0.5f;
    [Tooltip("Seconds between two steps.")]
    public float closeDelay = 4f;
    [Tooltip("Seconds from the sound until the walls move.")]
    public float closeWarning = 1.2f;

    [Header("Help")]
    [Tooltip("With less energy than this, and no battery around, a new one appears.")]
    public float lowEnergy = 15f;
    public float batteryDelay = 4f;
    [Tooltip("After lighting up this many eyes without hitting one, the player gets a hint.")]
    public int litBeforeHint = 4;
    public int gateBatteries = 2;

    [Header("Reward")]
    public int goldPiles = 10;
    public float goldPerPile = 13f;
    public Color color = new Color(1f, 0.35f, 0.35f);

    //Nothing else may attack or appear meanwhile.
    public static bool IsFighting { get; private set; }

    public bool IsBeaten => state == State.Beaten;
    public CaveArena Arena { get; private set; }
    public BossHeart Heart { get; private set; }
    //From 1 to 3, or 0 before the fight.
    public int Phase { get; private set; }
    //How far away the walls are from the heart.
    public float WallRadius { get; private set; } = CaveArena.Radius;
    public List<BossEye> Eyes => eyes.FindAll(eye => eye != null && !eye.IsDead);

    private State state;
    private CaveGenerator generator;
    private RunGoal goal;
    private Inventory player;
    private PlayerEnergy energy;
    private BossEye gateEye;
    private BossBar bar;
    private Light2D pulse;
    private float fullHealth;
    private readonly List<BossEye> eyes = new List<BossEye>();

    private float nextRing;
    private float nextMites;
    private float nextTentacle;
    private int crawlDirection = 1;
    private float batteryTime;
    private float nextBlockedFlare;
    private int litCount;

    //Called by RunGoal before there are any chunks.
    public void Begin(CaveGenerator newGenerator, Vector2Int chunk)
    {
        generator = newGenerator;
        goal = GetComponent<RunGoal>();
        Arena = new CaveArena(chunk);
        generator.Layout.arena = Arena;
        enabled = true;
    }

    private void Awake()
    {
        IsFighting = false;
        //Begin turns it on.
        enabled = Arena != null;
    }

    private void OnDestroy()
    {
        IsFighting = false;
    }

    private void Start()
    {
        player = FindAnyObjectByType<Inventory>();
        energy = player.GetComponent<PlayerEnergy>();
        pulse = Effects.CreateLight("Heartbeat", player.transform.position, 7, color, 0);
    }

    //From 0 to 1: two quick beats, then a pause.
    public static float Beat(float time, float seconds)
    {
        float place = Mathf.Repeat(time / seconds, 1);
        float first = Mathf.Clamp01(1 - Mathf.Abs(place - 0.1f) / 0.1f);
        float second = Mathf.Clamp01(1 - Mathf.Abs(place - 0.32f) / 0.12f) * 0.7f;
        return Mathf.Max(first, second);
    }

    //Where the arrow should point.
    public Vector2 Target => state == State.Waiting ? Arena.BeforeGate : Arena.Center;

    //Called by CaveGenerator. Returns false if it's not the arena, so it should be filled like any other chunk.
    public bool Fill(CaveChunk chunk)
    {
        if (Arena == null || chunk.position != Arena.chunk)
        {
            return false;
        }
        //The gate is closed again if the player went far away in the meantime.
        state = State.Waiting;
        Heart = Instantiate(heartPrefab, Arena.Center, Quaternion.identity);
        fullHealth = Heart.GetComponent<Destructible>().health;
        Heart.WasBlocked += ShowEyes;

        Vector2 outward = Arena.gateSide;
        Vector2 side = new Vector2(outward.y, outward.x);
        gateEye = CreateEye(Arena.GateFront + outward * 0.3f);
        gateEye.GetComponent<Destructible>().Destroyed += OpenGate;
        Instantiate(generator.chestPrefab, Arena.BeforeGate + side * 5, Quaternion.identity);
        for (int i = 0; i < gateBatteries; i++)
        {
            Instantiate(generator.batteryPrefab, Arena.BeforeGate - side * (4 + i * 1.5f), Quaternion.identity);
        }
        return true;
    }

    private BossEye CreateEye(Vector2 position)
    {
        BossEye eye = Instantiate(eyePrefab, position, Quaternion.identity);
        eye.WasLit += () =>
        {
            litCount++;
            if (litCount >= litBeforeHint)
            {
                litCount = 0;
                UpgradeHud.ShowMessage("They only open in the dark", 4, color);
            }
        };
        eye.WasHurt += () => litCount = 0;
        return eye;
    }

    private void OpenGate()
    {
        if (state == State.Waiting)
        {
            state = State.GateOpen;
            SoundPlayer.PlayAt("gate_open", Arena.GateFront);
            CaveDigger.Instance.ChangeWalls(Arena.GetGateTiles(), new List<Vector2Int>());
            Effects.Ring(Arena.GateFront, 3, color, 0.6f);
        }
    }

    private void Update()
    {
        if (Time.timeScale == 0 || player == null)
        {
            return;
        }
        float distance = Vector2.Distance(player.transform.position, Arena.Center);
        pulse.transform.position = player.transform.position;
        //Faster and stronger the closer the player gets.
        float closeness = Mathf.Clamp01(1 - (distance - CaveArena.Radius) / 60);
        pulse.intensity = state == State.Beaten || player.IsGhost ? 0 : Beat(Time.time, Mathf.Lerp(2.6f, 1.3f, closeness)) * Mathf.Lerp(0.06f, 0.2f, closeness);

        if (state == State.GateOpen && distance < startDistance && !player.IsGhost && Heart != null)
        {
            StartCoroutine(Fight());
        }
        if (state == State.Fighting)
        {
            bar.Show(Heart.Health / fullHealth);
        }
    }

    //--- The fight ---

    private IEnumerator Fight()
    {
        state = State.Fighting;
        IsFighting = true;
        SoundPlayer.PlayFrom("gate_close", Arena.GateFront);
        CaveDigger.Instance.ChangeWalls(new List<Vector2Int>(), Arena.GetGateTiles());
        if (player.TryGetComponent(out PlayerAbilities abilities))
        {
            abilities.RemoveDecoyOutside(Arena.Center, CaveArena.Radius);
        }
        bar = Instantiate(barPrefab);
        UpgradeHud.ShowMessage("The cave is awake", 4, color);
        nextRing = Time.time + 5;
        nextMites = Time.time + miteDelay;
        yield return new WaitForSeconds(1.5f);

        while (!Heart.IsDead)
        {
            StartPhase(Heart.Health > fullHealth * 2 / 3 + 0.01f ? 1 : Heart.Health > fullHealth / 3 + 0.01f ? 2 : 3);
            GrowEyes();
            while (Eyes.Count > 0 && !Heart.IsDead)
            {
                Attack();
                MoveEyes();
                yield return null;
            }
            if (Heart.IsDead)
            {
                break;
            }
            foreach (BossTentacle tentacle in FindObjectsByType<BossTentacle>())
            {
                tentacle.Leave();
            }
            Heart.Open(fullHealth / rounds);
            Effects.Ring(Arena.Center, 4, color, 0.6f);
            //Drops that are already in the air stay, but there are no new ones. This is the player's turn.
            for (float passed = 0; passed < openTime && Heart.IsOpen; passed += Time.deltaTime)
            {
                HelpWithEnergy();
                yield return null;
            }
            Heart.Close();
            nextRing = Mathf.Max(nextRing, Time.time + 2);
        }
        yield return Die();
    }

    private void StartPhase(int newPhase)
    {
        if (newPhase <= Phase)
        {
            return;
        }
        Phase = newPhase;
        if (Phase == 1)
        {
            return;
        }
        Effects.Ring(Arena.Center, WallRadius, color, 1);
        SoundPlayer.PlayAt("heart_swell", Arena.Center);
        nextTentacle = Time.time + 2.5f;
        if (Phase == 2)
        {
            UpgradeHud.ShowMessage("Something moves under the floor", 4, color);
        }
        else
        {
            UpgradeHud.ShowMessage("The walls are closing in", 4, color);
            Heart.IsHalfOpen = true;
            StartCoroutine(CloseIn());
        }
    }

    //In the wall all around, not too close to each other.
    private void GrowEyes()
    {
        eyes.RemoveAll(eye => eye == null);
        float first = Random.Range(0f, 360f);
        crawlDirection = Random.value < 0.5f ? -1 : 1;
        for (int i = 0; i < eyeCount; i++)
        {
            float angle = first + (i + Random.Range(-0.25f, 0.25f)) * 360 / eyeCount;
            BossEye eye = CreateEye(WallPosition(angle));
            eye.Angle = angle;
            eyes.Add(eye);
        }
    }

    private Vector2 WallPosition(float angle)
    {
        Vector2 direction = Quaternion.Euler(0, 0, angle) * Vector2.right;
        //From behind the pillars.
        Vector2 start = Arena.Center + direction * (WallRadius - 1);
        return CavePaths.Instance.FindWall(start, direction, 4, out Vector2 point, out Vector2 normal) && normal != Vector2.zero && Vector2.Distance(point, start) > 0.05f
            ? point + normal * 0.3f
            : Arena.Center + direction * (WallRadius - 0.3f);
    }

    //All in the same direction, so they stay apart.
    private void MoveEyes()
    {
        if (Phase < 2)
        {
            return;
        }
        foreach (BossEye eye in Eyes)
        {
            if (eye.CanCrawl)
            {
                eye.Angle += crawlDirection * eyeSpeed / WallRadius * Mathf.Rad2Deg * Time.deltaTime;
            }
            eye.transform.position = Vector2.MoveTowards(eye.transform.position, WallPosition(eye.Angle), 3 * Time.deltaTime);
        }
    }

    //--- The walls move in ---

    private IEnumerator CloseIn()
    {
        while (!Heart.IsDead && WallRadius > smallestRadius + 0.01f)
        {
            yield return new WaitForSeconds(closeDelay);
            if (Heart.IsDead)
            {
                yield break;
            }
            SoundPlayer.PlayAt("walls_close", Arena.Center);
            StartCoroutine(ShowWalls(closeWarning + 1));
            yield return new WaitForSeconds(closeWarning);

            WallRadius -= closeStep;
            //A part of the circle at a time. That looks alive, and isn't too much work for one frame.
            List<Vector2Int> tiles = Arena.GetTilesOutside(WallRadius, generator.Map);
            const int parts = 10;
            for (int i = 0; i < parts; i++)
            {
                int from = tiles.Count * i / parts;
                int to = tiles.Count * (i + 1) / parts;
                if (to > from)
                {
                    CaveDigger.Instance.ChangeWalls(new List<Vector2Int>(), tiles.GetRange(from, to - from));
                    yield return null;
                    MoveInside(player.transform);
                }
                yield return new WaitForSeconds(0.06f);
            }
            foreach (CollectibleTreasure battery in FindObjectsByType<CollectibleTreasure>())
            {
                MoveInside(battery.transform);
            }
            foreach (GoldPickup gold in FindObjectsByType<GoldPickup>())
            {
                MoveInside(gold.transform);
            }
            foreach (EnemyBrain monster in GetMonsters())
            {
                MoveInside(monster.transform);
            }
        }
    }

    //Red light everywhere for a moment, so the player sees them move.
    private IEnumerator ShowWalls(float seconds)
    {
        Light2D light = Effects.CreateLight("Wall Light", Arena.Center, WallRadius + 4, color, 0);
        light.pointLightInnerRadius = WallRadius;
        for (float passed = 0; passed < seconds; passed += Time.deltaTime)
        {
            light.intensity = Mathf.Sin(passed / seconds * Mathf.PI) * 0.4f;
            yield return null;
        }
        Destroy(light.gameObject);
    }

    //The walls push along what is in their way.
    private void MoveInside(Transform thing)
    {
        Vector2 position = thing.position;
        if (Vector2.Distance(position, Arena.Center) > CaveArena.Radius + 0.5f || IsFree(position))
        {
            return;
        }
        for (float distance = 0.15f; distance < 5; distance += 0.15f)
        {
            for (int angle = 0; angle < 360; angle += 20)
            {
                Vector2 place = position + (Vector2)(Quaternion.Euler(0, 0, angle) * Vector2.right) * distance;
                if (Vector2.Distance(place, Arena.Center) > 2.2f && IsFree(place))
                {
                    thing.position = new Vector3(place.x, place.y, thing.position.z);
                    if (thing.TryGetComponent(out Rigidbody2D body))
                    {
                        body.position = place;
                    }
                    return;
                }
            }
        }
    }

    //Also not in a gap behind a pillar that is too narrow to get out of.
    private bool IsFree(Vector2 position)
    {
        return Vector2.Distance(position, Arena.Center) < WallRadius && !CavePaths.Instance.IsBlocked(position)
            && CavePaths.Instance.FindPath(position, Arena.Center).Count > 0;
    }

    private void Attack()
    {
        HelpWithEnergy();
        if (Time.time >= nextRing)
        {
            nextRing = Time.time + Mathf.Lerp(lastRingDelay, firstRingDelay, Heart.Health / fullHealth);
            StartCoroutine(SpitRing());
        }
        if (Phase >= 2 && Time.time >= nextTentacle)
        {
            nextTentacle = Time.time + tentacleDelay;
            SendTentacle();
        }
        if (Time.time >= nextMites)
        {
            nextMites = Time.time + miteDelay;
            if (GetMonsters().Count < mostMites)
            {
                //It brings the rest of its swarm.
                Vector2 position = Arena.Center + (Vector2)(Quaternion.Euler(0, 0, Random.Range(0f, 360f)) * Vector2.right) * 2.2f;
                CaveFloors.SpawnMonster(mitePrefab, position);
                Effects.Ring(position, 0.8f, color, 0.4f);
            }
        }
    }

    private void SendTentacle()
    {
        Vector2 offset = (Vector2)player.transform.position - Arena.Center;
        //Not inside the heart.
        Vector2 position = Arena.Center + (offset.magnitude < 2.6f ? offset.normalized * 2.6f : offset);
        if (!player.IsGhost && !CavePaths.Instance.IsBlocked(position))
        {
            Instantiate(tentaclePrefab, position, Quaternion.identity);
        }
    }

    //Everything else that's in the arena.
    private List<EnemyBrain> GetMonsters()
    {
        return EnemyBrain.All.FindAll(enemy => !(enemy is BossEye) && !(enemy is BossHeart) && !(enemy is BossTentacle)
            && Vector2.Distance(enemy.transform.position, Arena.Center) < CaveArena.Radius);
    }

    private IEnumerator SpitRing()
    {
        Heart.Swell(ringWarning);
        SoundPlayer.PlayAt("heart_swell", Arena.Center);
        yield return new WaitForSeconds(ringWarning);
        //It can have opened or died in the meantime.
        if (Heart.IsOpen || Heart.IsDead)
        {
            yield break;
        }
        SoundPlayer.PlayAt("bile_burst", Arena.Center);
        int firstGap = Random.Range(0, dropsPerRing);
        int secondGap = firstGap + dropsPerRing / 2 + Random.Range(-3, 4);
        for (int i = 0; i < dropsPerRing; i++)
        {
            if (Mathf.Repeat(i - firstGap, dropsPerRing) < gapSize || Mathf.Repeat(i - secondGap, dropsPerRing) < gapSize)
            {
                continue;
            }
            Vector2 direction = Quaternion.Euler(0, 0, i * 360f / dropsPerRing) * Vector2.right;
            Instantiate(bilePrefab, Arena.Center + direction * 1.4f, Quaternion.identity).Launch(direction * bileSpeed, player);
        }
    }

    //Without energy there would be no way to win.
    private void HelpWithEnergy()
    {
        if (energy.Energy >= lowEnergy || energy.Spares > 0 || HasBattery())
        {
            batteryTime = Time.time + batteryDelay;
        }
        else if (Time.time >= batteryTime)
        {
            Vector2 position = CavePaths.Instance.RandomPosition(player.transform.position, 5);
            Instantiate(generator.batteryPrefab, position, Quaternion.identity);
            Effects.Ring(position, 1.2f, new Color(1f, 0.85f, 0.4f), 0.6f);
        }
    }

    private bool HasBattery()
    {
        foreach (CollectibleTreasure battery in FindObjectsByType<CollectibleTreasure>())
        {
            if (Vector2.Distance(battery.transform.position, Arena.Center) < CaveArena.Radius)
            {
                return true;
            }
        }
        return false;
    }

    //Hitting the closed heart shows what keeps it closed.
    private void ShowEyes()
    {
        if (Time.time >= nextBlockedFlare)
        {
            nextBlockedFlare = Time.time + 1;
            Eyes.ForEach(eye => eye.Flare());
        }
    }

    private IEnumerator Die()
    {
        SoundPlayer.PlayFrom("heart_death", Arena.Center);
        IsFighting = false;
        bar.Show(0);
        foreach (Bile drop in FindObjectsByType<Bile>())
        {
            Destroy(drop.gameObject);
        }
        foreach (EnemyBrain monster in GetMonsters())
        {
            Destroy(monster.gameObject);
        }
        foreach (BossTentacle tentacle in FindObjectsByType<BossTentacle>())
        {
            Destroy(tentacle.gameObject);
        }
        Eyes.ForEach(eye => Destroy(eye.gameObject));
        for (int i = 0; i < 5; i++)
        {
            Heart.Swell(0.4f);
            Effects.Ring(Arena.Center, 3 + i * 2, color, 0.5f);
            yield return new WaitForSeconds(0.45f);
        }
        Destroy(Heart.gameObject);
        Destroy(bar.gameObject);
        for (int i = 0; i < goldPiles; i++)
        {
            Vector2 direction = Quaternion.Euler(0, 0, i * 360f / goldPiles) * Vector2.right;
            CaveFloors.DropGold(Arena.Center + direction * Random.Range(2f, 3f), goldPerPile, false);
        }
        state = State.Beaten;
        goal.OpenExit(Arena.Center);

        //For the first time the player sees all of it.
        Light2D light = Effects.CreateLight("Last Light", Arena.Center, CaveArena.Radius + 4, new Color(1f, 0.8f, 0.65f), 0);
        light.pointLightInnerRadius = CaveArena.Radius;
        for (float passed = 0; passed < 1.5f; passed += Time.deltaTime)
        {
            light.intensity = passed / 1.5f * 0.9f;
            yield return null;
        }
    }

    //For CreativeMode.
    public void Skip()
    {
        if (state != State.Fighting)
        {
            state = State.Beaten;
        }
    }
}