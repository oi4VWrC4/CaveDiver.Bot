using UnityEngine;

//Hatches when the player comes close. Shooting it from a distance prevents that.
[RequireComponent(typeof(SpriteRenderer), typeof(Destructible))]
public class EggSac : MonoBehaviour
{
    [Tooltip("Whole, moving and hatched.")]
    public Sprite[] stages;
    public MiteBrain spiderlingPrefab;
    public float hatchDistance = 2.6f;
    public float hatchTime = 1.1f;

    private Inventory player;
    private SpriteRenderer picture;
    private float hatchAt = float.PositiveInfinity;
    private bool isHatched;

    private void Start()
    {
        player = FindAnyObjectByType<Inventory>();
        picture = GetComponent<SpriteRenderer>();
        GetComponent<Destructible>().Destroyed += () => SoundPlayer.PlayAt("egg_burst", transform.position);
    }

    private void Update()
    {
        if (isHatched || player == null)
        {
            return;
        }
        if (hatchAt == float.PositiveInfinity)
        {
            //Something stirs inside now and then.
            picture.sprite = stages[Mathf.PerlinNoise(Time.time * 0.8f, transform.position.x) > 0.68f ? 1 : 0];
            if (!player.IsGhost && Vector2.Distance(player.transform.position, transform.position) < hatchDistance)
            {
                hatchAt = Time.time + hatchTime;
            }
            return;
        }
        picture.sprite = stages[(int)(Time.time * 12) % 2];
        if (Time.time >= hatchAt)
        {
            isHatched = true;
            SoundPlayer.PlayAt("egg_burst", transform.position);
            picture.sprite = stages[2];
            GetComponent<Collider2D>().enabled = false;
            //It brings the rest of its swarm.
            CaveFloors.SpawnMonster(spiderlingPrefab.gameObject, transform.position).GetComponent<EnemyBrain>().Alert();
        }
    }
}
