using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//The first screen. The robot's light flickers now and then, and while it's out, something looks back.
public class HomeScreen : MonoBehaviour
{
    [Tooltip("The picture with the light on. It lies over the one with the light off.")]
    public Image litPicture;
    [Tooltip("Eyes that open and close in the dark parts of the picture.")]
    public CanvasGroup[] farEyes;
    [Tooltip("These only show while the light is out.")]
    public CanvasGroup[] closeEyes;
    [Tooltip("Black, over everything.")]
    public Image fade;
    public float fadeTime = 0.5f;

    [Header("Menu")]
    [Tooltip("Goes on with the saved game. Dark if there is none.")]
    public Button continueButton;
    public Button newGameButton;
    public Button helpButton;
    public Button quitButton;
    public GameObject helpPanel;
    public Button closeHelpButton;
    [Tooltip("Asks before a saved game is deleted.")]
    public GameObject question;
    public Button deleteButton;
    public Button keepButton;
    [Tooltip("Hidden until there is some gold.")]
    public GameObject goldPlate;
    public TextMeshProUGUI goldText;

    [Header("Light")]
    [Tooltip("Seconds between two times the light goes out, shortest and longest.")]
    public Vector2 flickerPause = new Vector2(5, 11);
    public Vector2 darkTime = new Vector2(0.5f, 1.3f);

    private float[] nextOpening;
    private bool isStarting;

    private void Start()
    {
        Time.timeScale = 1;
        //The game hides it.
        Cursor.visible = true;
        continueButton.onClick.AddListener(Continue);
        continueButton.interactable = SaveGame.Exists;
        continueButton.GetComponent<CanvasGroup>().alpha = SaveGame.Exists ? 1 : 0.35f;
        newGameButton.onClick.AddListener(PressNewGame);
        deleteButton.onClick.AddListener(StartNewGame);
        keepButton.onClick.AddListener(() => question.SetActive(false));
        question.SetActive(false);
        helpButton.onClick.AddListener(() => ShowHelp(true));
        closeHelpButton.onClick.AddListener(() => ShowHelp(false));
        quitButton.onClick.AddListener(Quit);
        ShowHelp(false);
        goldPlate.SetActive(RunProgress.Gold > 0);
        goldText.text = RunProgress.Gold.ToString();

        nextOpening = new float[farEyes.Length];
        for (int i = 0; i < farEyes.Length; i++)
        {
            nextOpening[i] = Time.time + Random.Range(1f, 9f);
            farEyes[i].alpha = 0;
        }
        SetLight(1);
        StartCoroutine(Flicker());
        StartCoroutine(Fade(1, 0));
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            ShowHelp(false);
            question.SetActive(false);
        }

        for (int i = 0; i < farEyes.Length; i++)
        {
            float open = Time.time - nextOpening[i];
            //Open for 3 seconds, with a blink in between.
            bool isOpen = open > 0 && open < 3 && Mathf.Abs(open - 1.7f) > 0.08f;
            farEyes[i].alpha = Mathf.MoveTowards(farEyes[i].alpha, isOpen ? 1 : 0, Time.deltaTime * 9);
            if (open > 3.3f)
            {
                nextOpening[i] = Time.time + Random.Range(3f, 12f);
            }
        }
    }

    public void ShowHelp(bool isVisible)
    {
        helpPanel.SetActive(isVisible);
    }

    private void Continue()
    {
        if (!isStarting)
        {
            SaveGame.Load();
            Play();
        }
    }

    private void PressNewGame()
    {
        if (SaveGame.IsWorthKeeping)
        {
            question.SetActive(true);
        }
        else
        {
            StartNewGame();
        }
    }

    private void StartNewGame()
    {
        if (!isStarting)
        {
            SaveGame.Delete();
            SaveGame.Data.needsTutorial = true;
            Play();
        }
    }

    private void Play()
    {
        if (!isStarting)
        {
            isStarting = true;
            StartCoroutine(StartGame());
        }
    }

    private IEnumerator StartGame()
    {
        yield return Fade(0, 1);
        SceneManager.LoadScene("Game");
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private IEnumerator Fade(float from, float to)
    {
        fade.raycastTarget = to > 0;
        for (float t = 0; t < 1; t += Time.deltaTime / fadeTime)
        {
            fade.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t));
            yield return null;
        }
        fade.color = new Color(0, 0, 0, to);
    }

    private IEnumerator Flicker()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(flickerPause.x, flickerPause.y));
            SoundPlayer.Play("flicker", 0.6f);
            for (int i = Random.Range(1, 4); i > 0; i--)
            {
                SetLight(Random.Range(0.1f, 0.5f));
                yield return new WaitForSeconds(Random.Range(0.03f, 0.09f));
                SetLight(1);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.16f));
            }
            SetLight(0);
            yield return new WaitForSeconds(Random.Range(darkTime.x, darkTime.y));
            SetLight(0.6f);
            yield return new WaitForSeconds(0.05f);
            SetLight(1);
        }
    }

    public void SetLight(float strength)
    {
        litPicture.color = new Color(1, 1, 1, strength);
        foreach (CanvasGroup eyes in closeEyes)
        {
            eyes.alpha = strength <= 0 ? 1 : 0;
        }
    }
}