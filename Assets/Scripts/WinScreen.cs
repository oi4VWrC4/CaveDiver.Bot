using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//After beating the boss: the robot is out of the cave. From here the player goes to the shop and into a new run, or home.
public class WinScreen : MonoBehaviour
{
    [Tooltip("Turned off in the scene. Opens before the next run, like after dying.")]
    public UpgradeChoice shop;
    public TextMeshProUGUI goldText;
    public Button againButton;
    public Button homeButton;
    [Tooltip("Everything except the picture. Comes a bit later.")]
    public CanvasGroup menu;
    [Tooltip("Black, over everything.")]
    public Image fade;
    public float fadeTime = 2f;
    public float menuTime = 1f;

    private bool isLeaving;

    private void Start()
    {
        Time.timeScale = 1;
        //The game hides it.
        Cursor.visible = true;
        goldText.text = RunProgress.Gold.ToString();
        againButton.onClick.AddListener(PressAgain);
        homeButton.onClick.AddListener(() => Leave("Start"));
        StartCoroutine(Appear());
    }

    //The buttons only work when they are visible, so a last shot in the cave doesn't press one.
    private IEnumerator Appear()
    {
        menu.alpha = 0;
        menu.interactable = false;
        yield return Fade(1, 0, fadeTime);
        for (float t = 0; t < 1; t += Time.deltaTime / menuTime)
        {
            menu.alpha = t;
            yield return null;
        }
        menu.alpha = 1;
        menu.interactable = true;
    }

    private void PressAgain()
    {
        if (isLeaving || shop.gameObject.activeSelf)
        {
            return;
        }
        if (!UpgradeProgress.ChoicePending)
        {
            Leave("Game");
            return;
        }
        shop.Closed += () => Leave("Game");
        shop.gameObject.SetActive(true);
    }

    private void Leave(string scene)
    {
        if (!isLeaving)
        {
            isLeaving = true;
            StartCoroutine(FadeAndLoad(scene));
        }
    }

    private IEnumerator FadeAndLoad(string scene)
    {
        yield return Fade(0, 1, 0.5f);
        SceneManager.LoadScene(scene);
    }

    private IEnumerator Fade(float from, float to, float seconds)
    {
        fade.raycastTarget = to > 0;
        for (float t = 0; t < 1; t += Time.deltaTime / seconds)
        {
            fade.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t));
            yield return null;
        }
        fade.color = new Color(0, 0, 0, to);
    }
}