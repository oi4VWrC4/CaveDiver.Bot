using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

//On every button.
[RequireComponent(typeof(Button))]
public class ButtonSound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    [Tooltip("Off if clicking it already has a sound of its own.")]
    public bool clicks = true;

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button.interactable)
        {
            SoundPlayer.Play("hover");
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!button.interactable)
        {
            SoundPlayer.Play("denied");
        }
        else if (clicks)
        {
            SoundPlayer.Play("click");
        }
    }
}
