using UnityEngine;

public class ChaserNPC : MonoBehaviour
{
    Rigidbody2D rbody;
    public Vector2 direction;
    public float speed;
    public SpriteRenderer srenderer;
    public Rigidbody2D playerRigidbody;


    private void Start()
    {
        rbody = GetComponent<Rigidbody2D>();
    }

    private void FixedUpdate()
    {

            direction = (playerRigidbody.position - rbody.position);
            Vector2 movement = direction.normalized * speed * Time.fixedDeltaTime;
            Vector2 nextPosition = rbody.position + movement;
            rbody.MovePosition(nextPosition);


    }
}
