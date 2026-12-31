using UnityEngine;

//A mushroom that blows out poisonous spores every few seconds. It swells up first.
//Frames: closed, swelling, blowing, fading.
[RequireComponent(typeof(SpriteRenderer))]
public class SporeVent : MonoBehaviour
{
    public Sprite[] frames;
    public float[] frameTimes = { 3.5f, 0.9f, 0.9f, 0.5f };
    public float radius = 1.2f;

    private SpriteRenderer picture;
    private Transform player;
    private int frame;
    private float nextFrame;

    private void Start()
    {
        picture = GetComponent<SpriteRenderer>();
        Inventory inventory = FindAnyObjectByType<Inventory>();
        player = inventory != null ? inventory.transform : null;
        nextFrame = Time.time + Random.Range(0f, frameTimes[0]);
    }

    private void Update()
    {
        if (Time.time >= nextFrame)
        {
            frame = (frame + 1) % frames.Length;
            nextFrame = Time.time + frameTimes[frame];
            picture.sprite = frames[frame];
        }
        if (frame == 2 && player != null && Vector2.Distance(player.position, transform.position) < radius
            && !player.GetComponent<Inventory>().IsGhost)
        {
            player.GetComponent<Poison>().StartPoison();
        }
    }
}
