using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

//For looking around while making the game: fly through walls, see everything, and get ignored by enemies.
//Only works in the Editor and in development builds, never in the finished game.
public class CreativeMode : MonoBehaviour
{
    public KeyCode toggleKey = KeyCode.G;
    [Tooltip("How much faster the player moves.")]
    public float speedMultiplier = 2.5f;
    [Tooltip("Brightness of the whole cave.")]
    public float lightIntensity = 0.9f;
    [Tooltip("The mouse wheel zooms out up to this size. 54 shows the chunks around the player.")]
    public float furthestZoom = 54f;

    public bool IsOn { get; private set; }

    private Inventory inventory;
    private PlayerEnergy energy;
    private PlayerMove movement;
    private LineOfSight lineOfSight;
    private Collider2D body;
    private Light2D globalLight;
    private Camera view;
    private float normalLight;
    private float normalZoom;

    private void Start()
    {
        if (!Debug.isDebugBuild)
        {
            enabled = false;
            return;
        }
        inventory = GetComponent<Inventory>();
        energy = GetComponent<PlayerEnergy>();
        movement = GetComponent<PlayerMove>();
        lineOfSight = GetComponent<LineOfSight>();
        body = GetComponent<Collider2D>();
        view = Camera.main;
        normalZoom = view.orthographicSize;
        foreach (Light2D light in FindObjectsByType<Light2D>())
        {
            if (light.lightType == Light2D.LightType.Global)
            {
                globalLight = light;
                normalLight = light.intensity;
            }
        }
    }

    private void Update()
    {
        if (Time.timeScale == 0)
        {
            return;
        }
        if (Input.GetKeyDown(toggleKey))
        {
            SetOn(!IsOn);
        }
        if (IsOn && Input.mouseScrollDelta.y != 0)
        {
            Zoom(Input.mouseScrollDelta.y);
        }
    }

    public void Zoom(float steps)
    {
        float size = view.orthographicSize * Mathf.Pow(0.85f, steps);
        view.orthographicSize = Mathf.Clamp(size, normalZoom, Mathf.Max(furthestZoom, normalZoom));
    }

    public void SetOn(bool on)
    {
        IsOn = on;
        inventory.IsGhost = on;
        energy.IsUnlimited = on;
        movement.ghostSpeed = on ? speedMultiplier : 0;
        lineOfSight.enabled = !on;
        //Triggers pass through walls and enemies, but can still pick up batteries.
        body.isTrigger = on;
        if (globalLight != null)
        {
            globalLight.intensity = on ? lightIntensity : normalLight;
        }
        if (!on)
        {
            view.orthographicSize = normalZoom;
            LeaveWall();
        }
    }

    //Turning it off inside a wall would leave the player stuck there.
    private void LeaveWall()
    {
        CavePaths paths = CavePaths.Instance;
        if (paths == null || !paths.IsBlocked(transform.position))
        {
            return;
        }
        List<Vector2Int> spots = paths.Map.GetOpenSpots();
        Vector2 nearest = CaveGenerator.SpotCenter(spots[0]);
        foreach (Vector2Int spot in spots)
        {
            Vector2 center = CaveGenerator.SpotCenter(spot);
            if (Vector2.Distance(center, transform.position) < Vector2.Distance(nearest, transform.position))
            {
                nearest = center;
            }
        }
        transform.position = new Vector3(nearest.x, nearest.y, transform.position.z);
        GetComponent<Rigidbody2D>().position = nearest;
    }

    private void OnGUI()
    {
        if (Time.timeScale == 0)
        {
            return;
        }
        if (IsOn)
        {
            GUI.Label(new Rect(10, 10, 500, 25), "CREATIVE MODE - " + toggleKey + " to turn off, mouse wheel to zoom");
            DrawUpgradeButtons();
            DrawBiomeButtons();
        }
    }

    private void DrawBiomeButtons()
    {
        CaveGenerator generator = CavePaths.Instance != null ? CavePaths.Instance.GetComponent<CaveGenerator>() : null;
        if (generator == null)
        {
            return;
        }
        float left = Screen.width - 170;
        GUI.Label(new Rect(left, 35, 160, 25), "Go to the nearest:");
        float top = 60;
        for (int i = 0; i < generator.Biomes.Count; i++)
        {
            if (GUI.Button(new Rect(left, top, 160, 22), generator.Biomes[i].name))
            {
                GoTo(generator, i);
            }
            top += 24;
        }
        if (CaveFloors.Instance == null)
        {
            return;
        }

        GUI.Label(new Rect(left, top + 10, 160, 25), "Go to a floor:");
        top += 35;
        for (int i = 0; i < CaveFloors.Instance.floors.Length; i++)
        {
            if (GUI.Button(new Rect(left + i * 40, top, 38, 22), (i == RunProgress.Floor ? "*" : "") + (i + 1)))
            {
                RunProgress.JumpTo(i);
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }
        if (GUI.Button(new Rect(left, top + 30, 160, 22), "Go to the lift"))
        {
            Vector2 lift = generator.GetComponent<RunGoal>().LiftPosition + Vector2.down;
            transform.position = new Vector3(lift.x, lift.y, transform.position.z);
            GetComponent<Rigidbody2D>().position = lift;
        }
        if (GUI.Button(new Rect(left, top + 54, 160, 22), "Take all cores"))
        {
            generator.GetComponent<RunGoal>().TakeAll();
        }
        BossFight boss = generator.GetComponent<RunGoal>().Boss;
        if (boss != null && GUI.Button(new Rect(left, top + 102, 160, 22), "Go to the boss"))
        {
            Vector2 gate = boss.Arena.BeforeGate;
            transform.position = new Vector3(gate.x, gate.y, transform.position.z);
            GetComponent<Rigidbody2D>().position = gate;
        }
        if (GUI.Button(new Rect(left, top + 78, 160, 22), "100 gold"))
        {
            RunProgress.AddGold(100);
        }
    }

    //Looks further and further away until it finds the middle of a part of this biome.
    public bool GoTo(CaveGenerator generator, int region)
    {
        Vector2Int here = Vector2Int.FloorToInt(transform.position);
        for (int distance = 12; distance < 600; distance += 6)
        {
            for (int angle = 0; angle < 360; angle += 10)
            {
                Vector2Int tile = here + Vector2Int.RoundToInt(Quaternion.Euler(0, 0, angle) * Vector2.right * distance);
                bool isInside = true;
                foreach (Vector2Int side in new[] { Vector2Int.zero, Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    isInside = isInside && generator.Layout.RegionAt(tile.x + side.x * 8, tile.y + side.y * 8) == region;
                }
                if (isInside)
                {
                    transform.position = new Vector3(tile.x, tile.y, transform.position.z);
                    GetComponent<Rigidbody2D>().position = tile;
                    return true;
                }
            }
        }
        return false;
    }

    //To try out upgrades. They stay for the rest of the run, also after turning creative mode off.
    private void DrawUpgradeButtons()
    {
        GUI.Label(new Rect(10, 35, 300, 25), "Click to change the level for this run:");
        const int rows = 14;
        for (int i = 0; i < UpgradeList.All.Count; i++)
        {
            Upgrade upgrade = UpgradeList.All[i];
            int level = UpgradeProgress.Level(upgrade.id);
            Rect place = new Rect(10 + i / rows * 165, 60 + i % rows * 24, 160, 22);
            if (GUI.Button(place, (upgrade.isAbility ? "* " : "") + upgrade.title + ": " + level))
            {
                UpgradeProgress.SetTestLevel(upgrade.id, (level + 1) % (UpgradeProgress.MaxLevel + 1));
            }
        }
        if (GUI.Button(new Rect(10, 70 + rows * 24, 190, 22), "Delete upgrades and gold"))
        {
            UpgradeProgress.ForgetEverything();
            RunProgress.ForgetGold();
        }
    }
}