using UnityEngine;

public class DemoScript : MonoBehaviour
{
    public int hitpoints = 10;
    float height = 1.8f;
    string characterName = "Light Bot";
    bool isCute = true;
    public Vector2 position;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Debug.Log("Hello World, game is starting.");
    }

    // Update is called once per frame
    void Update()
    {
        Debug.Log("Hello World, game is running.");
    }

    //Called once per physics update
    void FixedUpdate()
    {
        
    }
}
