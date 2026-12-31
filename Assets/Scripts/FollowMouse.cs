using UnityEngine;
using UnityEngine.Rendering;

//After the camera has moved, but before the scripts that use the direction of the flashlight.
[DefaultExecutionOrder(-40)]
public class FollowMouse : MonoBehaviour
{
    void LateUpdate()
    {
        if (Time.timeScale == 0)
        {
            return;
        }
       Vector2 mousePosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
       Vector2 direction = mousePosition - (Vector2)transform.position;
       float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
       this.transform.rotation = Quaternion.Euler(0, 0, angle - 90);
    }
}
