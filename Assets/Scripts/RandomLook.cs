using UnityEngine;

//Gives each enemy one of several color versions when it spawns, so a group doesn't look like copies of one creature.
[RequireComponent(typeof(SimpleSpriteAnimation))]
public class RandomLook : MonoBehaviour
{
    [System.Serializable]
    public class Look
    {
        public Sprite[] frames;
    }

    [Tooltip("Extra versions. The frames in SimpleSpriteAnimation are always one of the options too.")]
    public Look[] extraLooks;

    //Awake runs before the animation shows its first frame.
    private void Awake()
    {
        int index = Random.Range(-1, extraLooks.Length);
        if (index >= 0)
        {
            Sprite[] frames = extraLooks[index].frames;
            GetComponent<SimpleSpriteAnimation>().frames = frames;
            GetComponent<SpriteRenderer>().sprite = frames[0];
        }
    }
}