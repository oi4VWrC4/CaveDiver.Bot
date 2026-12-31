using UnityEngine;

//Something valuable inside the rock, for players with Ore Sense. It shines through the darkness when they are close.
//CaveUpgrades places these, and opens them when the rock around them is gone.
public class HiddenLoot : MonoBehaviour
{
    //Set by CaveUpgrades.
    [HideInInspector] public float visibleDistance;

    private Transform player;
    private SpriteRenderer sprite;

    private void Start()
    {
        sprite = GetComponent<SpriteRenderer>();
        player = FindAnyObjectByType<Inventory>().transform;
    }

    private void Update()
    {
        float distance = Vector2.Distance(player.position, transform.position);
        Color color = sprite.color;
        //Fades in over the last few tiles, and glints a little.
        color.a = Mathf.Clamp01((visibleDistance - distance) / 2) * (0.75f + 0.25f * Mathf.Sin(Time.time * 3 + transform.position.x));
        sprite.color = color;
        sprite.enabled = color.a > 0;
    }
}
