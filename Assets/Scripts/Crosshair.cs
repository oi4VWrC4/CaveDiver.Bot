using UnityEngine;

//The crosshair in the cave. Its middle is where shots go. In menus the normal mouse pointer takes over.
[RequireComponent(typeof(SpriteRenderer))]
public class Crosshair : MonoBehaviour
{
    [Tooltip("Compared to the height of the screen, no matter how far the camera is zoomed out.")]
    public float size = 0.043f;

    private SpriteRenderer sprite;

    //Gives the normal mouse pointer the same style, in every scene.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ChangePointer()
    {
        Cursor.SetCursor(Resources.Load<Texture2D>("Pointer"), new Vector2(2, 2), CursorMode.Auto);
    }

    private void Start()
    {
        sprite = GetComponent<SpriteRenderer>();
        Cursor.visible = false;
    }

    private void OnDestroy()
    {
        Cursor.lockState = CursorLockMode.None;
    }

    //After the camera has moved.
    private void LateUpdate()
    {
        //The pause menu and the shop show the pointer.
        sprite.enabled = !Cursor.visible;
        //With several monitors a click could otherwise land next to the game. In the Editor that would only be annoying.
        if (!Application.isEditor)
        {
            CursorLockMode wanted = Cursor.visible ? CursorLockMode.None : CursorLockMode.Confined;
            if (Cursor.lockState != wanted)
            {
                Cursor.lockState = wanted;
            }
        }
        Camera view = Camera.main;
        transform.position = (Vector2)view.ScreenToWorldPoint(Input.mousePosition);
        transform.localScale = Vector3.one * (view.orthographicSize * 2 * size / sprite.sprite.bounds.size.y);
    }
}