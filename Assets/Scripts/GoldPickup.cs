using UnityEngine;

//Gold on the ground. Walking over it is enough. The shop uses it to sell upgrades.
[RequireComponent(typeof(SpriteRenderer))]
public class GoldPickup : MonoBehaviour
{
    [Tooltip("From little to much.")]
    public Sprite[] sprites;
    [Tooltip("From how much on the next sprite is used.")]
    public float[] sizes = { 8, 15 };
    public Color color = new Color(1f, 0.8f, 0.3f);

    public int Amount { get; set; } = 1;

    private bool isTaken;

    private void Start()
    {
        int size = 0;
        while (size < sizes.Length && size < sprites.Length - 1 && Amount >= sizes[size])
        {
            size++;
        }
        GetComponent<SpriteRenderer>().sprite = sprites[size];
        transform.rotation = Quaternion.Euler(0, 0, Random.Range(-20f, 20f));
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isTaken && collision.GetComponent<Inventory>() != null)
        {
            isTaken = true;
            RunProgress.AddGold(Amount);
            SoundPlayer.Play("gold");
            Effects.Ring(transform.position, 0.7f, color, 0.3f);
            Destroy(gameObject);
        }
    }
}
