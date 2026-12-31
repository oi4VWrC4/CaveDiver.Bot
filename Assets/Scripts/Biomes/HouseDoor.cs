using UnityEngine;

//Opens by itself for the player and falls shut behind them. Enemies need a while to get it open.
//The part that blocks the way is at z = 1 like the walls, so a closed door also blocks the view.
public class HouseDoor : MonoBehaviour
{
    public Sprite closedSprite;
    public Sprite openSprite;
    public SpriteRenderer[] leaves;
    public Collider2D blocker;
    public float openDistance = 1.5f;
    public float closeDistance = 1.9f;
    [Tooltip("Seconds an enemy pushes against it until it opens.")]
    public float enemyDelay = 2.2f;
    public float closeDelay = 0.4f;

    public bool IsOpen { get; private set; }

    const float CheckDelay = 0.1f;

    private Inventory player;
    private float nextCheck;
    private float pushedTime;
    private float emptyTime;

    private void Start()
    {
        player = FindAnyObjectByType<Inventory>();
        nextCheck = Time.time + Random.Range(0f, CheckDelay);
        SetOpen(false);
    }

    private void Update()
    {
        if (player == null || Time.time < nextCheck)
        {
            return;
        }
        nextCheck = Time.time + CheckDelay;
        float playerDistance = Vector2.Distance(player.transform.position, transform.position);
        if (!IsOpen)
        {
            pushedTime = IsEnemyWithin(openDistance) ? pushedTime + CheckDelay : 0;
            if (playerDistance < openDistance || pushedTime >= enemyDelay)
            {
                SetOpen(true);
                SoundPlayer.PlayAt("door_open", transform.position);
            }
            return;
        }
        bool isEmpty = playerDistance > closeDistance && !IsEnemyWithin(1.3f);
        emptyTime = isEmpty ? emptyTime + CheckDelay : 0;
        if (emptyTime >= closeDelay)
        {
            SetOpen(false);
            SoundPlayer.PlayAt("door_close", transform.position);
        }
    }

    private bool IsEnemyWithin(float distance)
    {
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (Vector2.Distance(enemy.transform.position, transform.position) < distance)
            {
                return true;
            }
        }
        return false;
    }

    private void SetOpen(bool open)
    {
        IsOpen = open;
        pushedTime = 0;
        emptyTime = 0;
        blocker.enabled = !open;
        foreach (SpriteRenderer leaf in leaves)
        {
            leaf.sprite = open ? openSprite : closedSprite;
        }
    }
}
