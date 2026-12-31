using UnityEngine;

public class FollowerNPC : MonoBehaviour
{
    Rigidbody2D rbody;
    public Vector2 direction;
    public float speed;
    public SpriteRenderer srenderer;
    public Rigidbody2D playerRigidbody;
    public float minDistance = 0.5f;
    public float maxDistance = 3.0f;
    

    private void Start()
    {
        rbody = GetComponent<Rigidbody2D>();
    }

    private void FixedUpdate()
    {

        direction = (playerRigidbody.position - rbody.position);
        float distance = direction.magnitude;
        if (distance < minDistance)
        {
            direction *= -1;
        } else if (distance > maxDistance)
        {
            direction *= 1;
        } else
        {
            direction *= 0;
        }
        Vector2 movement = direction.normalized * speed * Time.fixedDeltaTime;
        Vector2 nextPosition = rbody.position + movement;
        rbody.MovePosition(nextPosition);
    }
}
