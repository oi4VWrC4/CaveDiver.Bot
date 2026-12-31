using UnityEngine;

//Flies to a target, lies there until its fuse runs out, and then explodes if it has a blast radius.
//With a Lure on it (turned off in the prefab) it attracts enemies while it lies there.
public class ThrownDevice : MonoBehaviour
{
    public float flySpeed = 14f;
    public float fuseTime = 0.5f;
    public float blastRadius = 2f;
    public float blastDamage = 3f;

    //Set by the ability that throws it.
    [HideInInspector] public Vector2 target;
    [HideInInspector] public bool alwaysDropsLoot;

    private bool hasLanded;
    private Lure lure;
    private float nextPulse;

    private void Start()
    {
        lure = GetComponent<Lure>();
    }

    private void Update()
    {
        if (!hasLanded)
        {
            transform.position = Vector3.MoveTowards(transform.position, new Vector3(target.x, target.y, transform.position.z), flySpeed * Time.deltaTime);
            transform.Rotate(0, 0, 700 * Time.deltaTime);
            hasLanded = Vector2.Distance(transform.position, target) < 0.01f;
            if (hasLanded && lure != null)
            {
                lure.enabled = true;
            }
            return;
        }

        if (lure != null && Time.time >= nextPulse)
        {
            nextPulse = Time.time + 0.6f;
            Effects.Ring(transform.position, 1.5f, new Color(0.9f, 0.6f, 1f), 0.5f);
        }
        fuseTime -= Time.deltaTime;
        if (fuseTime <= 0)
        {
            Explode();
        }
    }

    private void Explode()
    {
        if (blastRadius > 0)
        {
            Vector2 center = transform.position;
            Effects.Flash(center, blastRadius * 1.6f, new Color(1f, 0.6f, 0.25f), 0.4f);
            Effects.Ring(center, blastRadius, new Color(1f, 0.7f, 0.3f), 0.35f);
            foreach (EnemyBrain enemy in EnemyBrain.All)
            {
                if (Vector2.Distance(center, enemy.transform.position) < blastRadius && CavePaths.Instance.CanSee(center, enemy.transform.position))
                {
                    enemy.Hit(blastDamage, alwaysDropsLoot);
                }
            }
        }
        Destroy(gameObject);
    }
}
