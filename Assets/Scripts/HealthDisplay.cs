using UnityEngine;
using UnityEngine.UI;

//Shows the player's health as a bar. It turns green while the player is poisoned.
public class HealthDisplay : MonoBehaviour
{
    public Inventory inventory;
    [Tooltip("Its right side moves to show how much health is left.")]
    public Image fill;
    public Color normalColor = new Color(0.75f, 0.12f, 0.12f);
    public Color poisonColor = new Color(0.45f, 0.7f, 0.15f);
    [Tooltip("With more health than the maximum.")]
    public Color extraColor = new Color(0.95f, 0.35f, 0.55f);

    [Header("Getting hurt")]
    [Tooltip("Behind the bar. Stays for a moment to show how much was just lost.")]
    public Image lostFill;
    public float lostDelay = 0.5f;
    [Tooltip("The edges of the screen, red after a hit and while there is little health left.")]
    public Image edges;
    [Tooltip("Health that counts as little.")]
    public float lowHealth = 30f;

    private Poison poison;
    private float shownLost;
    private float lastHealth;
    private float hurtTime = float.NegativeInfinity;
    private float hurtStrength;

    private void Start()
    {
        poison = inventory.GetComponent<Poison>();
        lastHealth = inventory.health;
        shownLost = Part(inventory.health);
    }

    private float Part(float health)
    {
        return Mathf.Clamp01(health / inventory.maxHealth);
    }

    private void Update()
    {
        float part = Part(inventory.health);
        bool isPoisoned = poison != null && poison.IsPoisoned;
        fill.rectTransform.anchorMax = new Vector2(part, 1);
        Color healthyColor = inventory.health > inventory.maxHealth ? extraColor : normalColor;
        fill.color = isPoisoned ? poisonColor : healthyColor;

        float lost = lastHealth - inventory.health;
        //Poison and other slow damage only takes a little at a time.
        if (lost > 1)
        {
            hurtTime = Time.time;
            hurtStrength = Mathf.Clamp(lost / 40f, 0.2f, 0.5f);
        }
        lastHealth = inventory.health;

        if (lostFill != null)
        {
            if (Time.time > hurtTime + lostDelay || shownLost < part)
            {
                shownLost = Mathf.Max(part, Mathf.MoveTowards(shownLost, part, Time.deltaTime * 0.6f));
            }
            lostFill.rectTransform.anchorMax = new Vector2(shownLost, 1);
        }
        if (edges != null)
        {
            float hit = hurtStrength * Mathf.Clamp01(1 - (Time.time - hurtTime) / 0.6f);
            float low = Mathf.Clamp01(1 - inventory.health / lowHealth) * (0.3f + 0.1f * Mathf.Sin(Time.time * 4));
            Color color = isPoisoned ? poisonColor : normalColor;
            color.a = Mathf.Max(hit, low);
            edges.color = color;
            edges.enabled = color.a > 0.01f;
        }
    }
}