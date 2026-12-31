using TMPro;
using UnityEngine;

//The sign with the current hint, and the line that says how to skip the tutorial.
public class TutorialPanel : MonoBehaviour
{
    public CanvasGroup sign;
    public TextMeshProUGUI hint;
    public TextMeshProUGUI skip;
    public float fadeSpeed = 5f;

    private string wanted = "";

    //Fades the old one out first.
    public void Show(string text)
    {
        wanted = text;
    }

    private void Update()
    {
        bool isRight = hint.text == wanted;
        sign.alpha = Mathf.MoveTowards(sign.alpha, isRight ? 1 : 0, fadeSpeed * Time.deltaTime);
        if (!isRight && sign.alpha <= 0)
        {
            hint.text = wanted;
        }
    }
}