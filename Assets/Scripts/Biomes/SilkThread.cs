using UnityEngine;

//A thread across a tunnel. Touching it tells every spider around where the player is. It can be shot from a distance.
[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
public class SilkThread : MonoBehaviour
{
    public float alarmDistance = 22f;
    public float longest = 5f;
    public Color textColor = new Color(0.85f, 0.85f, 0.8f);

    private void Start()
    {
        //Reaches from wall to wall. If there is nothing to hang it between, there is no thread.
        if (!CavePaths.Instance.FindNarrowest(transform.position, longest, out Vector2 middle, out Vector2 direction, out float length))
        {
            Destroy(gameObject);
            return;
        }
        transform.position = middle;
        transform.right = direction;
        SpriteRenderer picture = GetComponent<SpriteRenderer>();
        picture.drawMode = SpriteDrawMode.Tiled;
        picture.size = new Vector2(length + 0.2f, picture.sprite.bounds.size.y);
        GetComponent<BoxCollider2D>().size = new Vector2(length, 0.15f);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.TryGetComponent(out Inventory player) || player.IsGhost)
        {
            return;
        }
        UpgradeHud.ShowMessage("The thread trembles", 1.5f, textColor);
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (enemy.isSpider && Vector2.Distance(enemy.transform.position, transform.position) < alarmDistance)
            {
                enemy.Alert();
            }
        }
        Destroy(gameObject);
    }
}
