using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

//Upgrades for the player's lights: Night Vision, Focused Beam, Prism, Afterglow and Halo.
//Arrays with a value per level start with level 0, which is not having the upgrade.
[RequireComponent(typeof(PlayerEnergy), typeof(Inventory))]
public class LightUpgrades : MonoBehaviour
{
    //Null in scenes without the player.
    public static LightUpgrades Instance { get; private set; }

    [Tooltip("The small light that is always around the player.")]
    public Light2D closeLight;

    [Header("Night Vision")]
    public float[] nightRadius = { 0, 3.5f, 6, 6 };
    public Color nightColor = new Color(0.45f, 0.8f, 0.75f);
    public float nightIntensity = 0.35f;
    [Tooltip("At level 3 the shapes of enemies show up to this far away.")]
    public float shapeDistance = 10f;
    public Color shapeColor = new Color(0.45f, 1f, 0.7f, 0.5f);

    [Header("Focused Beam")]
    public float[] beamLength = { 1, 1.3f, 1.3f, 1.3f };
    public float beamSlow = 0.6f;
    [Tooltip("Damage per second at level 3.")]
    public float beamBurn = 0.5f;

    [Header("Overcharge")]
    [Tooltip("The beam at level 3 with more than 100% energy.")]
    public float overchargedLength = 1.25f;

    [Header("Prism")]
    public float litShotDamage = 1.5f;
    public float homingDistance = 5f;
    [Tooltip("How long the reflection of the beam is at level 3.")]
    public float reflectionLength = 6f;

    [Header("Afterglow")]
    public float[] glowTime = { 0, 4, 8, 8 };
    public float glowRadius = 2.6f;
    public float glowIntensity = 0.55f;
    public float glowSpacing = 1.7f;
    public int maxGlows = 24;
    public float glowSlow = 0.6f;

    [Header("Halo")]
    public float[] haloSize = { 1, 1.8f, 2.4f, 2.4f };
    public float haloPushDistance = 2f;
    public float haloPush = 5f;
    public float blockRecharge = 25f;
    public Color readyColor = new Color(1f, 0.88f, 0.6f);

    private class Glow
    {
        public Light2D light;
        public float end;
    }

    private PlayerEnergy energy;
    private Inventory inventory;
    private FlashlightBeam flashlight;
    private Light2D beam;
    private Light2D nightLight;
    private Light2D reflection;
    private float normalRadius;
    private Color normalColor;
    private float nextBlock;
    private float nextBurn;
    private float nextCheck;
    private readonly List<Glow> glows = new List<Glow>();
    private readonly Dictionary<EnemyBrain, SpriteRenderer> shapes = new Dictionary<EnemyBrain, SpriteRenderer>();

    private Vector2 Position => transform.position;

    private void Awake()
    {
        Instance = this;
        energy = GetComponent<PlayerEnergy>();
        inventory = GetComponent<Inventory>();
        flashlight = GetComponentInChildren<FlashlightBeam>();
        beam = flashlight.GetComponent<Light2D>();
        normalRadius = closeLight.pointLightOuterRadius;
        normalColor = closeLight.color;
    }

    private void Update()
    {
        UpdateHalo();
        UpdateBeam();
        UpdateNightVision();
        UpdateGlows();
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.1f;
            AffectEnemies();
            LeaveGlow();
        }
    }

    //After the flashlight has turned.
    private void LateUpdate()
    {
        UpdateReflection();
        UpdateShapes();
    }

    private void AffectEnemies()
    {
        int focused = UpgradeProgress.Level(UpgradeId.FocusedBeam);
        bool glowSlows = UpgradeProgress.Level(UpgradeId.Afterglow) >= 3;
        bool haloPushes = UpgradeProgress.Level(UpgradeId.Halo) >= 2;
        if (focused < 2 && !glowSlows && !haloPushes)
        {
            return;
        }
        bool burnsNow = focused >= 3 && Time.time >= nextBurn;
        if (burnsNow)
        {
            nextBurn = Time.time + 0.5f;
        }
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            Vector2 position = enemy.transform.position;
            if (haloPushes && (enemy is MiteBrain || enemy is MothBrain) && Vector2.Distance(position, Position) < haloPushDistance)
            {
                enemy.Push((position - Position).normalized * haloPush, 0.2f, 0);
            }
            if (glowSlows && glows.Exists(glow => Vector2.Distance(glow.light.transform.position, position) < glowRadius * 0.8f))
            {
                enemy.Slow(glowSlow, 0.25f);
            }
            if (focused >= 2 && IsLit(position))
            {
                enemy.Slow(beamSlow, 0.25f);
                if (burnsNow)
                {
                    enemy.Hit(beamBurn * 0.5f);
                }
            }
        }
    }

    //Is the player's beam, or its reflection, shining on this position?
    public bool IsLit(Vector2 position)
    {
        return (flashlight.Illuminates(position) && CavePaths.Instance.CanSee(Position, position)) || IsInReflection(position);
    }

    //--- Focused Beam and Overcharge ---

    private void UpdateBeam()
    {
        bool isOvercharged = UpgradeProgress.Level(UpgradeId.Overcharge) >= 3 && energy.Energy > energy.maxEnergy;
        flashlight.LengthMultiplier = beamLength[UpgradeProgress.Level(UpgradeId.FocusedBeam)] * (isOvercharged ? overchargedLength : 1);
    }

    //--- Prism ---

    public float ShotDamageAt(Vector2 position)
    {
        return UpgradeProgress.Level(UpgradeId.Prism) >= 1 && IsLit(position) ? litShotDamage : 1;
    }

    //Shots turn towards enemies in the light. Null if there is none in front of the shot.
    public EnemyBrain FindTarget(Vector2 position, Vector2 direction)
    {
        if (UpgradeProgress.Level(UpgradeId.Prism) < 2)
        {
            return null;
        }
        EnemyBrain target = null;
        float nearest = homingDistance;
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            Vector2 offset = (Vector2)enemy.transform.position - position;
            if (offset.magnitude < nearest && Vector2.Angle(direction, offset) < 60 && IsLit(enemy.transform.position))
            {
                target = enemy;
                nearest = offset.magnitude;
            }
        }
        return target;
    }

    private void UpdateReflection()
    {
        bool isVisible = false;
        bool bounces = UpgradeProgress.Level(UpgradeId.Prism) >= 3 || (BiomeEffects.Instance != null && BiomeEffects.Instance.BouncesLight);
        if (bounces && beam.enabled)
        {
            Vector2 direction = flashlight.transform.up;
            if (CavePaths.Instance.FindWall(flashlight.transform.position, direction, beam.pointLightOuterRadius * 0.9f, out Vector2 point, out Vector2 normal))
            {
                isVisible = true;
                if (reflection == null)
                {
                    reflection = Effects.CreateLight("Reflection", point, reflectionLength, beam.color, beam.intensity * 0.8f);
                    reflection.pointLightInnerAngle = beam.pointLightInnerAngle;
                    reflection.pointLightOuterAngle = beam.pointLightOuterAngle * 1.2f;
                }
                reflection.transform.position = point + normal * 0.1f;
                reflection.transform.up = Vector2.Reflect(direction, normal);
            }
        }
        if (reflection != null)
        {
            reflection.enabled = isVisible;
        }
    }

    public bool IsInReflection(Vector2 position)
    {
        if (reflection == null || !reflection.enabled)
        {
            return false;
        }
        Vector2 offset = position - (Vector2)reflection.transform.position;
        return offset.magnitude < reflectionLength * 0.85f
            && Vector2.Angle(reflection.transform.up, offset) < reflection.pointLightOuterAngle / 2
            && CavePaths.Instance.CanSee(reflection.transform.position, position);
    }

    //--- Night Vision ---

    private void UpdateNightVision()
    {
        int level = UpgradeProgress.Level(UpgradeId.NightVision);
        bool isVisible = level > 0 && !energy.LightIsOn;
        if (isVisible && nightLight == null)
        {
            nightLight = Effects.CreateLight("Night Vision", Position, 1, nightColor, nightIntensity);
            nightLight.transform.SetParent(transform, true);
        }
        if (nightLight != null)
        {
            nightLight.enabled = isVisible;
            nightLight.pointLightOuterRadius = nightRadius[level];
            nightLight.pointLightInnerRadius = nightRadius[level] * 0.4f;
        }
    }

    //A glowing copy of each enemy's sprite. The darkness behind walls still covers it.
    private void UpdateShapes()
    {
        bool showsShapes = UpgradeProgress.Level(UpgradeId.NightVision) >= 3 && !energy.LightIsOn;
        if (!showsShapes && shapes.Count == 0)
        {
            return;
        }
        List<EnemyBrain> enemies = EnemyBrain.All;
        if (!showsShapes)
        {
            enemies.Clear();
        }
        foreach (EnemyBrain enemy in new List<EnemyBrain>(shapes.Keys))
        {
            if (!enemies.Contains(enemy) || Vector2.Distance(enemy.transform.position, Position) > shapeDistance)
            {
                if (shapes[enemy] != null)
                {
                    Destroy(shapes[enemy].gameObject);
                }
                shapes.Remove(enemy);
            }
        }
        foreach (EnemyBrain enemy in enemies)
        {
            if (Vector2.Distance(enemy.transform.position, Position) > shapeDistance)
            {
                continue;
            }
            if (!shapes.TryGetValue(enemy, out SpriteRenderer shape))
            {
                shape = new GameObject("Shape").AddComponent<SpriteRenderer>();
                shape.transform.SetParent(enemy.transform, false);
                shape.sharedMaterial = Effects.GlowMaterial;
                shape.color = shapeColor;
                shape.sortingOrder = 9;
                shapes[enemy] = shape;
            }
            SpriteRenderer original = enemy.GetComponent<SpriteRenderer>();
            shape.sprite = original.sprite;
            shape.flipX = original.flipX;
            shape.flipY = original.flipY;
        }
    }

    //--- Afterglow ---

    private void LeaveGlow()
    {
        int level = UpgradeProgress.Level(UpgradeId.Afterglow);
        if (level == 0 || !beam.enabled)
        {
            return;
        }
        Vector2 direction = flashlight.transform.up;
        float length = CavePaths.Instance.DistanceToWall(Position, direction, beam.pointLightOuterRadius * 0.8f);
        for (float distance = 1.5f; distance <= length; distance += glowSpacing)
        {
            Vector2 position = Position + direction * distance;
            Glow glow = glows.Find(other => Vector2.Distance(other.light.transform.position, position) < glowSpacing);
            if (glow == null)
            {
                if (glows.Count >= maxGlows)
                {
                    //The one that would be gone first makes room.
                    glow = glows[0];
                    foreach (Glow other in glows)
                    {
                        glow = other.end < glow.end ? other : glow;
                    }
                    glow.light.transform.position = position;
                }
                else
                {
                    glow = new Glow { light = Effects.CreateLight("Afterglow", position, glowRadius, new Color(1f, 0.93f, 0.75f), glowIntensity) };
                    glows.Add(glow);
                }
            }
            glow.end = Time.time + glowTime[level];
        }
    }

    private void UpdateGlows()
    {
        for (int i = glows.Count - 1; i >= 0; i--)
        {
            float timeLeft = glows[i].end - Time.time;
            glows[i].light.intensity = glowIntensity * Mathf.Clamp01(timeLeft / 1.5f);
            if (timeLeft <= 0)
            {
                Destroy(glows[i].light.gameObject);
                glows.RemoveAt(i);
            }
        }
    }

    //--- Halo ---

    private bool CanBlock => UpgradeProgress.Level(UpgradeId.Halo) >= 3 && Time.time >= nextBlock;

    private void UpdateHalo()
    {
        closeLight.pointLightOuterRadius = normalRadius * haloSize[UpgradeProgress.Level(UpgradeId.Halo)];
        //Golden while it can block a hit.
        closeLight.color = CanBlock ? readyColor : normalColor;
    }

    //Returns true if the halo takes the hit instead of the player.
    public bool BlockHit()
    {
        if (!CanBlock)
        {
            return false;
        }
        nextBlock = Time.time + blockRecharge;
        inventory.GiveImmunity(0.7f);
        Effects.Ring(Position, 1.4f, readyColor, 0.4f);
        Effects.Flash(Position, 3, readyColor, 0.3f);
        return true;
    }
}
