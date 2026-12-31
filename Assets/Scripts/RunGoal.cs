using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

//What the player has to do on every floor: find the power cores, in different biomes if possible, and bring them to
//the lift where they started. It goes down to the next floor, or out after the last one. An arrow around the player
//shows the way every few seconds. At the lift the player can also give up.
public class RunGoal : MonoBehaviour
{
    public PowerCore corePrefab;
    [Tooltip("CaveFloors sets this and the distances for every floor.")]
    public int coreCount = 3;
    [Tooltip("In chunks from the start.")]
    public float minCoreDistance = 2.5f;
    public float maxCoreDistance = 3.5f;

    [Header("Lift")]
    public Sprite liftSprite;
    public Sprite poweredLiftSprite;
    public Material litMaterial;
    [Tooltip("Compared to where the player starts.")]
    public Vector2 liftOffset = new Vector2(0, 1.2f);
    public float useDistance = 1.5f;
    public KeyCode giveUpKey = KeyCode.X;
    [Tooltip("Has to be held this long, so nobody gives up by accident.")]
    public float giveUpTime = 1.5f;
    [Tooltip("Opens between two floors, and after dying or giving up.")]
    public UpgradeChoice shopPrefab;
    [Tooltip("Seconds everything stands still after dying, before the shop opens.")]
    public float deathPause = 0.9f;

    [Header("Arrow")]
    public Color color = new Color(0.78f, 0.5f, 1f);
    [Tooltip("Seconds between two pulses of the arrow, far away and close by.")]
    public float slowPulse = 5f;
    public float fastPulse = 1.5f;
    public float pulseTime = 1.2f;
    [Tooltip("In front of the darkness.")]
    public int arrowOrder = 150;

    public int Collected { get; private set; }
    public bool HasAll => Boss != null ? Boss.IsBeaten : Collected >= coreCount;
    //Null on floors without one.
    public BossFight Boss { get; private set; }
    public Vector2 LiftPosition { get; private set; }

    private class Core
    {
        public Vector2Int chunk;
        public int region;
        public bool isCollected;
        public PowerCore thing;

        //Until its chunk is there, the exact place isn't known.
        public Vector2 Position => thing != null ? (Vector2)thing.transform.position : (chunk + Vector2.one * 0.5f) * CaveChunk.Size;
    }

    private readonly List<Core> cores = new List<Core>();
    private Inventory player;
    private SpriteRenderer lift;
    private Light2D liftLight;
    private LineRenderer arrow;
    private float pulseStart;
    private float giveUpHeld;
    private bool isLeaving;

    private bool GoesDown => CaveFloors.Instance != null && !CaveFloors.Instance.IsLast;

    //Called by CaveGenerator before there are any chunks.
    public void Begin(CaveGenerator generator)
    {
        if (CaveFloors.Instance != null)
        {
            Floor floor = CaveFloors.Instance.Current;
            coreCount = floor.cores;
            minCoreDistance = floor.minCoreDistance;
            maxCoreDistance = floor.maxCoreDistance;
        }
        System.Random random = new System.Random(generator.UsedSeed + 5);
        float firstAngle = (float)random.NextDouble() * 360;
        if (CaveFloors.Instance != null && CaveFloors.Instance.Current.hasBoss && TryGetComponent(out BossFight boss))
        {
            Boss = boss;
            coreCount = 0;
            Boss.Begin(generator, PickPlace(generator, random, firstAngle).chunk);
        }
        if (Tutorial.Instance != null)
        {
            coreCount = 1;
            cores.Add(new Core { chunk = CaveChunk.At(TutorialCave.Core) });
        }
        for (int i = cores.Count; i < coreCount; i++)
        {
            cores.Add(PickPlace(generator, random, firstAngle + i * 360f / coreCount));
        }

        LiftPosition = Tutorial.Instance != null ? TutorialCave.Lift : CaveGenerator.SpotCenter(CaveLayout.Start) + liftOffset;
        lift = new GameObject("Lift").AddComponent<SpriteRenderer>();
        lift.transform.position = LiftPosition;
        lift.sprite = liftSprite;
        lift.sharedMaterial = litMaterial;
        lift.sortingOrder = -7;
    }

    //In roughly the given direction, and in a biome that has no core yet if possible.
    private Core PickPlace(CaveGenerator generator, System.Random random, float angle)
    {
        Core best = null;
        int bestScore = -1;
        const int attempts = 200;
        const int bestPossible = 7;
        for (int attempt = 0; attempt < attempts && bestScore < bestPossible; attempt++)
        {
            //Searches further and further around if there is no good place.
            float widening = (float)attempt / attempts;
            float spread = Mathf.Lerp(40, 100, widening);
            float direction = (angle + Mathf.Lerp(-spread, spread, (float)random.NextDouble())) * Mathf.Deg2Rad;
            float distance = Mathf.Lerp(minCoreDistance, maxCoreDistance + widening, (float)random.NextDouble());
            Vector2Int chunk = Vector2Int.RoundToInt(new Vector2(Mathf.Cos(direction), Mathf.Sin(direction)) * distance);
            Vector2Int middle = chunk * CaveChunk.Size + Vector2Int.one * (CaveChunk.Size / 2);
            int region = generator.Layout.RegionAt(middle.x, middle.y);
            if (cores.Exists(core => core.chunk == chunk))
            {
                continue;
            }
            int score = 0;
            score += generator.Biomes[region].healPerSecond <= 0 ? 4 : 0;
            score += cores.Exists(core => core.region == region) ? 0 : 2;
            score += region != 0 ? 1 : 0;
            if (score > bestScore)
            {
                bestScore = score;
                best = new Core { chunk = chunk, region = region };
            }
        }
        return best;
    }

    private void Start()
    {
        player = FindAnyObjectByType<Inventory>();
        arrow = Effects.CreateArrow(color, arrowOrder);
        liftLight = Effects.CreateLight("Lift Light", LiftPosition, 2.5f, new Color(1f, 0.75f, 0.45f), 0.35f);
        pulseStart = Time.time + 6;
        if (Tutorial.Instance != null)
        {
            return;
        }
        SoundPlayer.Play("lift_arrive");
        string floorName = CaveFloors.Instance == null ? "" : GoesDown ? "FLOOR " + (RunProgress.Floor + 1) + "\n" : "THE LAST FLOOR\n";
        string what = coreCount == 1 ? "the power core and bring it" : coreCount + " power cores and bring them";
        UpgradeHud.ShowMessage(floorName + (Boss != null ? "Follow the arrow to the heart of the cave" : "Find " + what + " back to the lift"), 6, color);
    }

    //Called by CaveGenerator. A core that wasn't taken is there again after its chunk changed.
    public void ChunkWasMade(CaveChunk chunk, List<Vector2Int> spots)
    {
        for (int i = 0; i < cores.Count; i++)
        {
            Core core = cores[i];
            if (core.isCollected || core.chunk != chunk.position)
            {
                continue;
            }
            List<Vector2Int> options = chunk.deadEnds.FindAll(spot => IsGood(chunk, core, spot));
            if (options.Count == 0)
            {
                options = spots.FindAll(spot => IsGood(chunk, core, spot));
            }
            if (options.Count == 0)
            {
                options = spots;
            }
            Vector2 place = Tutorial.Instance != null ? TutorialCave.Core : CaveGenerator.SpotCenter(options[Random.Range(0, options.Count)]);
            core.thing = Instantiate(corePrefab, place, Quaternion.identity);
            core.thing.Index = i;
        }
    }

    private static bool IsGood(CaveChunk chunk, Core core, Vector2Int spot)
    {
        return chunk.RegionAt(spot.x, spot.y) == core.region && !LavaPool.IsNear(CaveGenerator.SpotCenter(spot), 0.6f);
    }

    private void Update()
    {
        if (player == null || isLeaving || Time.timeScale == 0)
        {
            return;
        }
        Vector2 position = player.transform.position;
        foreach (Core core in cores)
        {
            if (core.thing != null && Vector2.Distance(core.thing.transform.position, position) < 1.2f)
            {
                UpgradeHud.ShowMessage("Hold C to take the power core", 0.2f, color);
                if (Input.GetKey(KeyCode.C))
                {
                    Take(core);
                }
            }
        }
        if (Vector2.Distance(LiftPosition, position) < useDistance)
        {
            UseLift();
        }
        else
        {
            giveUpHeld = 0;
        }
        UpdateArrow(position);
    }

    private void UseLift()
    {
        string missing = Boss != null ? "Something down here holds the lift" : "The lift needs " + (coreCount - Collected) + " more";
        string first = HasAll ? "Press E to " + (GoesDown ? "go down" : "escape") : missing;
        if (Tutorial.Instance != null)
        {
            //Holding the key skips the tutorial instead, everywhere.
            UpgradeHud.ShowMessage(first, 0.2f, color);
            if (HasAll && Input.GetKeyDown(KeyCode.E))
            {
                Leave();
            }
            return;
        }
        string second = "Hold " + giveUpKey + " to give up";
        giveUpHeld = Input.GetKey(giveUpKey) ? giveUpHeld + Time.deltaTime : 0;
        if (giveUpHeld > 0)
        {
            second = "Giving up" + new string('.', 1 + (int)(giveUpHeld / giveUpTime * 3));
        }
        UpgradeHud.ShowMessage(first + "\n" + second, 0.2f, color);
        if (giveUpHeld >= giveUpTime)
        {
            isLeaving = true;
            player.GiveUp();
        }
        else if (HasAll && Input.GetKeyDown(KeyCode.E))
        {
            Leave();
        }
    }

    //Down to the next floor, or out if this was the last one.
    public void Leave()
    {
        if (isLeaving)
        {
            return;
        }
        isLeaving = true;
        SoundPlayer.Play("lift_down");
        if (!GoesDown)
        {
            player.Escape();
            return;
        }
        if (Tutorial.Instance != null)
        {
            RunProgress.FinishTutorial();
        }
        else
        {
            RunProgress.FinishFloor(player, player.GetComponent<PlayerEnergy>());
        }
        UpgradeProgress.OpenShop();
        OpenShop(false);
    }

    //Opens the shop over the cave. After it, the scene starts again with the next floor or a new run.
    public void OpenShop(bool afterDeath)
    {
        isLeaving = true;
        //Everything stands still behind the shop, and the keys only work there.
        Time.timeScale = 0;
        StartCoroutine(ShowShop(afterDeath ? deathPause : 0));
    }

    private IEnumerator ShowShop(float delay)
    {
        if (delay > 0)
        {
            yield return new WaitForSecondsRealtime(delay);
        }
        foreach (Canvas canvas in FindObjectsByType<Canvas>())
        {
            canvas.enabled = false;
        }
        Instantiate(shopPrefab).Closed += () =>
        {
            Time.timeScale = 1;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        };
    }

    //For CreativeMode.
    public void TakeAll()
    {
        cores.ForEach(Take);
        if (Boss != null)
        {
            Boss.Skip();
        }
    }

    //The way out after the boss is a lift right where it was.
    public void OpenExit(Vector2 position)
    {
        LiftPosition = position;
        lift.transform.position = position;
        liftLight.transform.position = position;
        PowerLift();
        UpgradeHud.ShowMessage("The cave is dead. Take the lift up", 6, color);
    }

    private void PowerLift()
    {
        lift.sprite = poweredLiftSprite;
        //After the sound of the core.
        SoundPlayer.Play("lift_ready", 1, 1.6f);
        liftLight.color = color;
        liftLight.intensity = 1.1f;
    }

    public void Take(PowerCore thing)
    {
        Take(cores[thing.Index]);
    }

    private void Take(Core core)
    {
        if (core.isCollected)
        {
            return;
        }
        core.isCollected = true;
        Collected++;
        SoundPlayer.Play("core_taken");
        Effects.Ring(core.Position, 2f, color, 0.6f);
        if (core.thing != null)
        {
            Destroy(core.thing.gameObject);
            core.thing = null;
        }
        if (HasAll)
        {
            PowerLift();
        }
        if (Tutorial.Instance == null)
        {
            UpgradeHud.ShowMessage(HasAll ? "That's all of them. Get back to the lift" : Collected + " of " + coreCount + " power cores", 4, color);
        }
        pulseStart = Time.time + 1;
    }

    //The closest core, or the lift when there are none left.
    public Vector2 NextTarget(Vector2 from)
    {
        if (Tutorial.Instance != null)
        {
            return Tutorial.Instance.Target;
        }
        if (Boss != null && !Boss.IsBeaten)
        {
            return Boss.Target;
        }
        Vector2 nearest = LiftPosition;
        float nearestDistance = float.MaxValue;
        foreach (Core core in cores)
        {
            float distance = Vector2.Distance(core.Position, from);
            if (!core.isCollected && distance < nearestDistance)
            {
                nearest = core.Position;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    private void UpdateArrow(Vector2 position)
    {
        Vector2 target = NextTarget(position);
        float distance = Vector2.Distance(target, position);
        float passed = Time.time - pulseStart;
        arrow.enabled = passed >= 0 && passed < pulseTime && distance > 2.5f && !BossFight.IsFighting;
        if (arrow.enabled)
        {
            Color faded = color;
            faded.a = Mathf.Sin(passed / pulseTime * Mathf.PI);
            arrow.startColor = arrow.endColor = faded;
            Effects.PointArrow(arrow, position, target, 1.9f);
        }
        if (passed >= Mathf.Lerp(fastPulse, slowPulse, distance / 60))
        {
            pulseStart = Time.time;
        }
    }
}
