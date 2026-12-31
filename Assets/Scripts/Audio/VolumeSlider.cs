using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public class VolumeSlider : MonoBehaviour
{
    public SoundKind kind;

    private void Awake()
    {
        Slider slider = GetComponent<Slider>();
        slider.SetValueWithoutNotify(SoundPlayer.GetVolume(kind));
        slider.onValueChanged.AddListener(Change);
    }

    private void Change(float volume)
    {
        SoundPlayer.SetVolume(kind, volume);
        //The others are playing anyway.
        if (kind == SoundKind.Effects)
        {
            SoundPlayer.Play("click");
        }
    }
}
