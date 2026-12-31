using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//Escape stops the game and shows this menu. While Time.timeScale is 0, scripts that read keys do nothing.
public class PauseMenu : MonoBehaviour
{
    public KeyCode key = KeyCode.Escape;
    public GameObject panel;
    [Tooltip("The normal buttons. Hidden while one of the other two is open.")]
    public GameObject menu;
    public TextMeshProUGUI info;
    public Button resumeButton;
    public Button helpButton;
    public Button homeButton;

    [Header("How to play")]
    public GameObject helpPanel;
    public Button closeHelpButton;

    [Header("Really go home?")]
    public GameObject question;
    public TextMeshProUGUI questionText;
    public Button leaveButton;
    public Button stayButton;

    public bool IsPaused { get; private set; }

    private bool cursorWasVisible;

    private void Awake()
    {
        resumeButton.onClick.AddListener(Resume);
        helpButton.onClick.AddListener(() => Show(helpPanel));
        closeHelpButton.onClick.AddListener(() => Show(menu));
        homeButton.onClick.AddListener(() => Show(question));
        stayButton.onClick.AddListener(() => Show(menu));
        leaveButton.onClick.AddListener(GoHome);
        panel.SetActive(false);
    }

    private void Update()
    {
        if (Input.GetKeyDown(key))
        {
            PressKey();
        }
    }

    public void PressKey()
    {
        if (!IsPaused)
        {
            Pause();
        }
        else if (menu.activeSelf)
        {
            Resume();
        }
        else
        {
            Show(menu);
        }
    }

    public void Pause()
    {
        //Something else already stopped the game, like the shop.
        if (IsPaused || Time.timeScale == 0)
        {
            return;
        }
        IsPaused = true;
        Time.timeScale = 0;
        AudioListener.pause = true;
        SoundPlayer.Play("pause");
        cursorWasVisible = Cursor.visible;
        Cursor.visible = true;
        string floor = Tutorial.Instance != null ? "Practice - " : CaveFloors.Instance == null ? "" : CaveFloors.Instance.IsLast ? "Last floor - " : "Floor " + (RunProgress.Floor + 1) + " - ";
        info.text = floor + RunProgress.Gold + " gold";
        questionText.text = Tutorial.Instance != null
            ? "The practice starts again when you continue."
            : "This ends your run. You keep your gold and your upgrades.";
        panel.SetActive(true);
        Show(menu);
    }

    public void Resume()
    {
        if (!IsPaused)
        {
            return;
        }
        IsPaused = false;
        Time.timeScale = 1;
        AudioListener.pause = false;
        SoundPlayer.Play("resume");
        Cursor.visible = cursorWasVisible;
        panel.SetActive(false);
    }

    //Ends the run, like giving up but without the shop.
    private void GoHome()
    {
        IsPaused = false;
        Time.timeScale = 1;
        AudioListener.pause = false;
        RunProgress.End(RunEnd.GaveUp);
        SceneManager.LoadScene("Start");
    }

    private void Show(GameObject part)
    {
        menu.SetActive(part == menu);
        helpPanel.SetActive(part == helpPanel);
        question.SetActive(part == question);
    }
}