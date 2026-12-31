using UnityEngine;

//The player's energy. The flashlight drains it slowly, every shot uses a big part of it, and batteries refill it.
public class PlayerEnergy : MonoBehaviour
{
    public float maxEnergy = 100f;
    [Tooltip("Energy the flashlight uses per second.")]
    public float lightDrain = 0.4f;
    public float shotCost = 4f;
    [Range(0f, 1f), Tooltip("This part of the cost comes back when a shot hits nothing but rock.")]
    public float missRefund = 0.75f;
    [Tooltip("Energy you get from one battery.")]
    public float batteryEnergy = 40f;
    [Tooltip("Below this the flashlight gets shorter and starts to flicker.")]
    public float lowEnergy = 25f;
    [Tooltip("Energy you slowly get back per second while the light is off, but only up to one shot.")]
    public float emergencyRecharge = 0.5f;

    [Header("Spare batteries")]
    public int maxSpares = 3;
    [Tooltip("Seconds it takes to swap in a spare. The light is off and you can't shoot until it's done.")]
    public float swapTime = 1f;

    [Header("Keys")]
    public KeyCode lightKey = KeyCode.F;
    public KeyCode swapKey = KeyCode.R;

    public float Energy { get; private set; }
    public int Spares { get; private set; }
    public bool IsSwapping { get; private set; }
    //True after running out completely, until you get a battery or turn the light back on yourself.
    public bool RanOut { get; private set; }
    public bool LightIsOn => lightSwitch && !IsSwapping && Energy > 0;

    //Set by CreativeMode.
    public bool IsUnlimited { get; set; }

    //Set by FightUpgrades. Only batteries can fill the extra part above 100%.
    public float ExtraEnergy { get; set; }
    public int ExtraSpares { get; set; }
    public float Capacity => maxEnergy + ExtraEnergy;
    public int SpareCapacity => maxSpares + ExtraSpares;

    //The last shot leaves this much if the light is on, so it doesn't go out before the shot has landed.
    const float LastLight = 1f;

    private bool lightSwitch = true;
    //Whether the light should come back after running out. Not if the player had turned it off.
    private bool comesBack;
    private float swapEndTime;

    private void Awake()
    {
        Energy = maxEnergy;
    }

    private void Update()
    {
        if (Time.timeScale == 0)
        {
            return;
        }
        if (Input.GetKeyDown(lightKey))
        {
            ToggleLight();
        }
        if (Input.GetKeyDown(swapKey))
        {
            StartSwap();
        }

        if (IsSwapping && Time.time >= swapEndTime)
        {
            IsSwapping = false;
            AddEnergy(batteryEnergy);
        }

        if (LightIsOn)
        {
            UseEnergy(lightDrain * Time.deltaTime);
        }
        else if (Energy < shotCost)
        {
            Energy = Mathf.Min(Energy + emergencyRecharge * Time.deltaTime, shotCost);
        }
    }

    //For enemies that suck the battery empty.
    public void Drain(float amount)
    {
        if (Energy > 0)
        {
            UseEnergy(amount);
        }
    }

    public void ToggleLight()
    {
        if (Energy <= 0)
        {
            //Nothing to see yet, but it counts as soon as there is energy again.
            comesBack = !comesBack;
            return;
        }
        lightSwitch = !lightSwitch;
        RanOut = false;
        SoundPlayer.Play(lightSwitch ? "light_on" : "light_off");
    }

    //Uses the energy for one shot. Returns false if the player can't shoot right now.
    public bool TryShoot()
    {
        bool isFree = FightUpgrades.Instance != null && FightUpgrades.Instance.HasFreeShots;
        float cost = isFree ? 0 : shotCost;
        if (IsSwapping || Energy < cost)
        {
            return false;
        }
        UseEnergy(LightIsOn ? Mathf.Clamp(Energy - LastLight, 0, cost) : cost);
        return true;
    }

    //Returns false, and uses nothing, if there isn't enough.
    public bool TryUse(float amount)
    {
        if (Energy < amount)
        {
            return false;
        }
        UseEnergy(amount);
        return true;
    }

    //For slowly charging without a battery.
    public void Recharge(float amount)
    {
        Energy = Mathf.Max(Energy, Mathf.Min(Energy + amount, maxEnergy));
    }

    //When a shot missed. paid is what it cost, which can be nothing. Never gives back more than that, so it's also
    //allowed above 100%.
    public void RefundMiss(float paid)
    {
        Energy = Mathf.Max(Energy, Mathf.Min(Energy + paid * missRefund, Capacity));
        if (Energy > 0)
        {
            Recover();
        }
    }

    private void Recover()
    {
        if (RanOut)
        {
            lightSwitch = comesBack;
            RanOut = false;
            if (lightSwitch)
            {
                SoundPlayer.Play("light_on");
            }
        }
    }

    //For the ones from the floor above.
    public void SetSpares(int count)
    {
        Spares = Mathf.Min(count, SpareCapacity);
    }

    //For throwing a battery away.
    public bool TryUseSpare()
    {
        if (Spares <= 0 && !IsUnlimited)
        {
            return false;
        }
        Spares = Mathf.Max(Spares - 1, 0);
        return true;
    }

    public void StartSwap()
    {
        if (IsSwapping || Spares <= 0 || Energy >= Capacity)
        {
            return;
        }
        Spares--;
        IsSwapping = true;
        SoundPlayer.Play("spare_swap");
        swapEndTime = Time.time + swapTime;
    }

    public bool HasRoomForBattery => Energy < Capacity || Spares < SpareCapacity;

    //Returns false if there is no room for the battery, so it can stay on the ground.
    public bool PickUpBattery()
    {
        bool fitsCompletely = Energy + batteryEnergy <= Capacity;
        if (!fitsCompletely && Spares < SpareCapacity)
        {
            //Part of the battery would be wasted, so keep it as a spare instead.
            Spares++;
            SoundPlayer.Play("spare_pickup");
            return true;
        }
        if (Energy >= Capacity)
        {
            return false;
        }
        AddEnergy(batteryEnergy);
        SoundPlayer.Play("battery_pickup");
        return true;
    }

    private void AddEnergy(float amount)
    {
        Energy = Mathf.Min(Energy + amount, Capacity);
        Recover();
    }

    private void UseEnergy(float amount)
    {
        if (IsUnlimited)
        {
            return;
        }
        bool wasLow = Energy < lowEnergy;
        Energy = Mathf.Max(Energy - amount, 0);
        if (Energy > 0 && Energy < lowEnergy && !wasLow)
        {
            SoundPlayer.Play("low_energy");
        }
        if (Energy <= 0)
        {
            if (!RanOut)
            {
                SoundPlayer.Play("out_of_energy");
                comesBack = lightSwitch;
            }
            //Turn the switch off too, or the light would flash on and off while the emergency recharge fills up.
            lightSwitch = false;
            RanOut = true;
        }
    }
}
