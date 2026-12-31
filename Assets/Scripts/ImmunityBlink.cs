using UnityEngine;

//Makes the player blink while nothing can hurt them.
public class ImmunityBlink : MonoBehaviour
{
    public float blinksPerSecond = 8f;
    [Range(0f, 1f)]
    public float blinkAlpha = 0.25f;

    private Inventory inventory;
    private SpriteRenderer sprite;

    private void Start()
    {
        inventory = GetComponent<Inventory>();
        sprite = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        bool isFaded = inventory.IsImmune && Mathf.Repeat(Time.time * blinksPerSecond, 1) < 0.5f;
        Color color = sprite.color;
        bool isHidden = PlayerUpgrades.Instance != null && PlayerUpgrades.Instance.IsHidden;
        color.a = isFaded || isHidden ? blinkAlpha : 1;
        sprite.color = color;
    }
}