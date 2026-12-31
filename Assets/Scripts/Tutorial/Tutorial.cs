using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

//Every new game starts here: the people who built the bot let it practice before it goes down. They write the hints.
//It's a small old mine that is always the same (TutorialCave), without monster waves and without anything changing. One hint at a time, and each one stays until the player has done it or walked on.
//Dying only takes the player back a bit. Afterwards the first real run starts.
//On the cave prefab, and does nothing unless the saved game needs it.
public class Tutorial : MonoBehaviour
{
    public TutorialPanel panelPrefab;
    public GameObject monsterPrefab;
    public GameObject waxPrefab;
    [Tooltip("The machines of the people who built the bot. They only give light here.")]
    public Generator generatorPrefab;
    public CaveBiome biome;
    [Tooltip("So the first battery fits, and the next one becomes a spare.")]
    public float energyAtStart = 55f;
    [Tooltip("In the chest. Enough for one upgrade in the first shop.")]
    public int chestGold = 20;
    [Tooltip("Has to be held this long.")]
    public float skipTime = 1.2f;
    [Tooltip("How close the player has to be to the place of a later hint to go straight to it.")]
    public float skipAheadDistance = 3.5f;
    public Color keyColor = new Color(1f, 0.85f, 0.45f);

    //Null outside the tutorial.
    public static Tutorial Instance { get; private set; }

    //Where the arrow points.
    public Vector2 Target => steps[current].target;
    public int StepNumber => current;
    public int StepCount => steps.Count;

    private class Step
    {
        public string text;
        public Vector2 target;
        public Func<bool> isDone;
        //Walking here is enough to get to this step. The ones at the end have to be done in order.
        public Vector2? place;
    }

    private readonly List<Step> steps = new List<Step>();
    private readonly List<GameObject> batteries = new List<GameObject>();
    private CaveGenerator generator;
    private RunGoal goal;
    private Inventory player;
    private PlayerEnergy energy;
    private PlayerMove movement;
    private TutorialPanel panel;
    private GameObject wax;
    private GameObject firstMonster;
    private GameObject lurker;
    private LootChest chest;
    private int current;
    private float stepStart;
    private float hasSprinted;
    private float skipHeld;
    private Vector2 respawnPlace = TutorialCave.Start;
    private bool isOver;

    //Called by CaveGenerator before anything else.
    public void Begin(CaveGenerator cave)
    {
        if (!enabled || !RunProgress.NeedsTutorial)
        {
            return;
        }
        Instance = this;
        generator = cave;
        goal = GetComponent<RunGoal>();
        //Nothing is ever added, removed or changed here.
        GetComponent<CaveChunks>().enabled = false;
        GetComponent<MonsterWaves>().enabled = false;
        RunProgress.BeginTutorial();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    //Called by CaveGenerator for every chunk.
    public void Fill(CaveChunk chunk)
    {
        if (IsIn(chunk, TutorialCave.Wax))
        {
            //At z = 1 like the rock.
            wax = Instantiate(waxPrefab, new Vector3(TutorialCave.Wax.x, TutorialCave.Wax.y, 1), Quaternion.identity);
        }
        foreach (Vector2 position in TutorialCave.Batteries)
        {
            if (IsIn(chunk, position))
            {
                batteries.Add(Instantiate(generator.batteryPrefab, position, Quaternion.identity));
            }
        }
        foreach (Vector2 position in TutorialCave.Generators)
        {
            if (IsIn(chunk, position))
            {
                Generator machine = Instantiate(generatorPrefab, position, Quaternion.identity);
                machine.recharge = 0;
                machine.KeepRunning();
            }
        }
        if (IsIn(chunk, TutorialCave.Fight))
        {
            firstMonster = SpawnMonster(TutorialCave.Fight, 7);
        }
        if (IsIn(chunk, TutorialCave.Lurker))
        {
            //Not as far as the entrance, so there is time to read the hint.
            lurker = SpawnMonster(TutorialCave.Lurker, 8);
        }
        if (IsIn(chunk, TutorialCave.Chest))
        {
            chest = Instantiate(generator.chestPrefab, TutorialCave.Chest, Quaternion.identity).GetComponent<LootChest>();
            chest.upgradeChance = 1;
            chest.goldAmount = chestGold / CaveFloors.Instance.Current.gold;
        }
    }

    private static bool IsIn(CaveChunk chunk, Vector2 position)
    {
        return CaveChunk.At(position) == chunk.position;
    }

    //They wait where they are.
    private static GameObject SpawnMonster(Vector2 position, float sight)
    {
        EnemyBrain monster = CaveFloors.SpawnMonster(Instance.monsterPrefab, position).GetComponent<EnemyBrain>();
        monster.wanderSpeed = 0;
        monster.sightInLight = sight;
        monster.sightInDark = 2.5f;
        return monster.gameObject;
    }

    private void Start()
    {
        if (Instance != this)
        {
            enabled = false;
            return;
        }
        player = FindAnyObjectByType<Inventory>();
        energy = player.GetComponent<PlayerEnergy>();
        movement = player.GetComponent<PlayerMove>();
        energy.Drain(energy.Energy - energyAtStart);
        MakeSteps();
        panel = Instantiate(panelPrefab);
        GoTo(0);
    }

    //--- The hints ---

    private void MakeSteps()
    {
        Add("Practice first, CaveDiver. " + Key("W A S D") + " to walk.\nPoint your light with the mouse.", new Vector2(27, 20), null,
            () => DistanceTo(TutorialCave.Start) > 5);
        Add("Your motors sound good.\nHold " + Key("Shift") + " to run.", new Vector2(45, 12), new Vector2(26, 20),
            () => hasSprinted > 0.6f);
        Add("We closed this tunnel with wax for you.\n" + Key("Left click") + " to shoot it open.", TutorialCave.Wax, new Vector2(42, 12.6f),
            () => wax == null);
        Add("Your light and your shots use energy.\nHold " + Key("C") + " on a battery to take it.", TutorialCave.Batteries[0], new Vector2(53, 13),
            () => BatteriesLeft() < TutorialCave.Batteries.Length);
        Add("What doesn't fit anymore becomes a spare.\nTake another one.", TutorialCave.Batteries[1], null,
            () => energy.Spares > 0 || BatteriesLeft() == 0);
        Add("Good. Out there you will need every one of them.\nPress " + Key("R") + " to use a spare when your energy gets low.", new Vector2(60, 22), null,
            () => StepTime > 7 || energy.IsSwapping);
        Add("We caught one of them for you. Shoot before it bites.\nTap " + Key("Space") + " twice while walking to dash away.", TutorialCave.Fight, new Vector2(59.5f, 21),
            () => firstMonster == null);
        Add("They all have gold in them. Walk over it.\nBring it to us, and we sell you upgrades.", TutorialCave.Fight, null,
            () => RunProgress.Gold > 0 || StepTime > 12);
        Add("The next one sees your light from far away.\nPress " + Key("F") + " to turn it off, and sneak past.", new Vector2(87, 14), new Vector2(73, 24),
            () => lurker == null);
        Add("Press " + Key("F") + " to turn your light back on.", new Vector2(87, 12), new Vector2(87, 14),
            () => energy.LightIsOn);
        Add("Other bots left their things in dead ends.\nHold " + Key("C") + " at the chest to open it.", TutorialCave.Chest, null,
            () => chest.IsOpen);
        Add("Parts you find are cyan. Hold " + Key("C") + " to take it.\nThey only last until your run ends.", TutorialCave.Chest, null,
            () => UpgradeProgress.GetFound().Count > 0 || StepTime > 12);
        Add("This lift goes down to the real cave.\nIt needs a power core. Follow the violet arrow.", TutorialCave.Core, new Vector2(91.5f, 14),
            () => DistanceTo(TutorialCave.Core) < 4 || goal.HasAll);
        Add("Hold " + Key("C") + " to take the power core.", TutorialCave.Core, null,
            () => goal.HasAll);
        Add("Bring it back to the lift.\nThat is your job down there, on every floor.", TutorialCave.Lift, null,
            () => DistanceTo(TutorialCave.Lift) < 2.5f);
        Add("Practice is over. " + Key("E") + " to go down.\nThe real cave changes behind your back.", TutorialCave.Lift, null,
            () => false);
    }

    private void Add(string text, Vector2 target, Vector2? place, Func<bool> isDone)
    {
        steps.Add(new Step { text = text, target = target, place = place, isDone = isDone });
    }

    private string Key(string name)
    {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(keyColor) + ">" + name + "</color>";
    }

    private float StepTime => Time.time - stepStart;

    private float DistanceTo(Vector2 position)
    {
        return Vector2.Distance(player.transform.position, position);
    }

    private int BatteriesLeft()
    {
        return batteries.FindAll(battery => battery != null).Count;
    }

    private void GoTo(int step)
    {
        current = step;
        stepStart = Time.time;
        respawnPlace = steps[step].place ?? respawnPlace;
        panel.Show(steps[step].text);
    }

    private void Update()
    {
        if (isOver || player == null || Time.timeScale == 0)
        {
            return;
        }
        UpdateSkipping();
        hasSprinted += movement.IsSprinting ? Time.deltaTime : 0;
        //Someone who already knows it just walks on.
        for (int i = steps.Count - 1; i > current; i--)
        {
            if (steps[i].place.HasValue && DistanceTo(steps[i].place.Value) < skipAheadDistance)
            {
                GoTo(i);
                return;
            }
        }
        if (steps[current].isDone())
        {
            GoTo(current + 1);
        }
    }

    //--- Getting out ---

    private void UpdateSkipping()
    {
        skipHeld = Input.GetKey(goal.giveUpKey) ? skipHeld + Time.deltaTime : 0;
        panel.skip.text = skipHeld > 0
            ? "Skipping" + new string('.', 1 + (int)(skipHeld / skipTime * 3))
            : "Hold " + Key(goal.giveUpKey.ToString()) + " to skip the practice";
        if (skipHeld >= skipTime)
        {
            Skip();
        }
    }

    //Straight to the first run.
    public void Skip()
    {
        if (!isOver)
        {
            isOver = true;
            RunProgress.FinishTutorial();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    //Called by Inventory instead of ending the run.
    public void Revive()
    {
        player.health = player.maxHealth;
        player.GiveImmunity(3);
        energy.Recharge(energyAtStart - Mathf.Min(energy.Energy, energyAtStart));
        player.transform.position = new Vector3(respawnPlace.x, respawnPlace.y, player.transform.position.z);
        player.GetComponent<Rigidbody2D>().position = respawnPlace;
        UpgradeHud.ShowMessage("We put you back together. Down there, nobody does", 4);
    }
}