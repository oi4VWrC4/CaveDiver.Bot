using UnityEngine;

//Closes off a tunnel until the player shoots it. It's at z = 1 like the real walls, so nobody can see through it.
//Pushing against it breaks it too, only slowly, so a player without energy can't get trapped.
[RequireComponent(typeof(SpriteRenderer), typeof(Destructible), typeof(BoxCollider2D))]
public class WaxWall : MonoBehaviour
{
    [Tooltip("Whole, cracked and broken.")]
    public Sprite[] stages;
    [Tooltip("Tunnels wider than this don't get one.")]
    public float longest = 3.4f;
    public float pushDistance = 0.65f;
    [Tooltip("Seconds of pushing until it cracks, and again until it breaks.")]
    public float pushTime = 1.8f;
    [Tooltip("How long the broken one stays on the ground.")]
    public float remainsTime = 6f;
    public Color textColor = new Color(1f, 0.8f, 0.4f);

    private Destructible body;
    private Collider2D blocker;
    private Inventory player;
    private float pushed;

    private void Start()
    {
        body = GetComponent<Destructible>();
        blocker = GetComponent<Collider2D>();
        player = FindAnyObjectByType<Inventory>();

        //Off for a moment, so it doesn't find itself.
        blocker.enabled = false;
        if (!CavePaths.Instance.FindNarrowest(transform.position, longest, out Vector2 middle, out Vector2 direction, out float width))
        {
            Destroy(gameObject);
            return;
        }
        blocker.enabled = true;
        transform.position = new Vector3(middle.x, middle.y, transform.position.z);
        transform.right = direction;
        //A bit into the rock on both sides.
        Vector3 size = transform.localScale;
        size.x = (width + 0.5f) / GetComponent<BoxCollider2D>().size.x;
        transform.localScale = size;

        body.Damaged += () =>
        {
            GetComponent<SpriteRenderer>().sprite = stages[1];
            SoundPlayer.PlayAt("wax_break", transform.position, 0.6f);
        };
        body.Destroyed += LeaveRemains;
    }

    private void Update()
    {
        if (player == null || player.IsGhost)
        {
            return;
        }
        Vector2 position = player.transform.position;
        if (Vector2.Distance(blocker.ClosestPoint(position), position) > pushDistance)
        {
            pushed = 0;
            return;
        }
        if (pushed == 0)
        {
            UpgradeHud.ShowMessage("The wax is soft. Shoot it, or keep pushing", 1.5f, textColor);
        }
        pushed += Time.deltaTime;
        if (pushed >= pushTime)
        {
            pushed = 0.01f;
            body.DealDamage(1);
        }
    }

    private void LeaveRemains()
    {
        SoundPlayer.PlayAt("wax_break", transform.position);
        SpriteRenderer picture = GetComponent<SpriteRenderer>();
        SpriteRenderer remains = new GameObject("Broken Wax").AddComponent<SpriteRenderer>();
        remains.transform.SetPositionAndRotation((Vector2)transform.position, transform.rotation);
        remains.transform.localScale = transform.localScale;
        remains.sprite = stages[2];
        remains.sharedMaterial = picture.sharedMaterial;
        remains.sortingOrder = -8;
        Destroy(remains.gameObject, remainsTime);
    }
}
