using UnityEngine;

public class BouncingNPC : MonoBehaviour
{
    Rigidbody2D rbody;
    public Vector2 direction;
    public float speed;
    public SpriteRenderer srenderer;

    private void Start()
    {
        rbody = GetComponent<Rigidbody2D>();
    }

    private void FixedUpdate()
    {
            Vector2 movement = direction * speed * Time.fixedDeltaTime;
            Vector2 nextPosition = rbody.position + movement;
            rbody.MovePosition(nextPosition);


    }
    private void OnCollisionEnter2D(Collision2D collision)
    {
        direction *= -1;
        if (srenderer != null)
        {
            srenderer.flipY = direction.x < 0;
        }
    }
}
