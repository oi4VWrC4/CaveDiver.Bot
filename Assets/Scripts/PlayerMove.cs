using UnityEngine;

public class PlayerMove : MonoBehaviour
{
    Vector2 inputDirection;
    public Rigidbody2D rb;
    public float walkSpeed = 2.5f;
    public float sprintSpeed = 4.5f;
    public float dashSpeed = 18f;
    //These are in seconds, so the dash is the same at any frame rate.
    public float dashDuration = 0.1f;
    public float dashCooldown = 1f;
    public float dashEnergy = 8f;
    //Set by CreativeMode. Above 0 it multiplies the speed, and webs do nothing.
    [HideInInspector] public float ghostSpeed;

    float delayBetweenPresses = 0.25f;
    float lastPressedTime = float.NegativeInfinity;
    float dashEndTime = float.NegativeInfinity;
    float currentSpeed;
    PlayerEnergy energy;
    PlayerUpgrades upgrades;
    PlayerAbilities abilities;
    MoveUpgrades moveUpgrades;
    int dashesLeft = 1;
    float nextDashReady;
    bool isSprinting;
    Vector2 velocity;
    float slowness = 1;
    float slowedUntil;

    public bool IsSprinting => isSprinting;
    public bool IsDashing => Time.time < dashEndTime;
    public Vector2 DashDirection { get; private set; }

    void Start()
    {
        moveUpgrades = GetComponent<MoveUpgrades>();
        upgrades = GetComponent<PlayerUpgrades>();
        abilities = GetComponent<PlayerAbilities>();
        energy = GetComponent<PlayerEnergy>();
        //Physics only runs 50 times per second. Without this the player would jitter on faster screens.
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    // Update is called once per frame
    void Update()
    {
        if (Time.timeScale == 0)
        {
            return;
        }
        inputDirection.x = Input.GetAxis("Horizontal");
        inputDirection.y = Input.GetAxis("Vertical");
        //Otherwise moving diagonally would be faster.
        inputDirection = Vector2.ClampMagnitude(inputDirection, 1);

        //Dashes come back one at a time.
        int maxDashes = moveUpgrades != null ? moveUpgrades.MaxDashes : 1;
        if (dashesLeft < maxDashes && Time.time >= nextDashReady)
        {
            dashesLeft++;
            nextDashReady = Time.time + dashCooldown;
        }

        //Double tap space to dash
        if (Input.GetKeyDown(KeyCode.Space))
        {
            bool isDoublePress = Time.time - lastPressedTime <= delayBetweenPresses;
            if (isDoublePress && inputDirection != Vector2.zero)
            {
                TryDash(inputDirection);
            }
            lastPressedTime = Time.time;
        }

        isSprinting = false;
        if (Time.time < dashEndTime)
        {
            currentSpeed = dashSpeed;
        }
        else if (Input.GetKey(KeyCode.LeftShift))
        {
            currentSpeed = sprintSpeed;
            isSprinting = inputDirection != Vector2.zero;
        }
        else
        {
            currentSpeed = walkSpeed;
        }
    }

    //1 is full speed. Dashing still works.
    public void SlowDown(float multiplier, float seconds)
    {
        slowness = multiplier;
        slowedUntil = Time.time + seconds;
    }

    //Returns false, and does nothing, if it isn't ready or there isn't enough energy.
    public bool TryDash(Vector2 direction)
    {
        if (IsDashing || dashesLeft <= 0)
        {
            return false;
        }
        bool isDodging = moveUpgrades != null && moveUpgrades.IsDodging();
        float cost = moveUpgrades != null ? moveUpgrades.DashCost(dashEnergy) : dashEnergy;
        if (energy == null || energy.TryUse(cost))
        {
            dashesLeft--;
            nextDashReady = Mathf.Max(nextDashReady, Time.time + dashDuration + dashCooldown);
            dashEndTime = Time.time + dashDuration;
            DashDirection = direction.normalized;
            SoundPlayer.Play("dash");
            if (isDodging)
            {
                GetComponent<Inventory>().GiveImmunity(0.4f);
            }
            if (upgrades != null)
            {
                upgrades.DashStarted();
            }
            if (abilities != null)
            {
                abilities.DashStarted(DashDirection);
            }
            return true;
        }
        return false;
    }

    private void FixedUpdate()
    {
        float multiplier = Web.SpeedAt(rb.position, true);
        if (moveUpgrades != null)
        {
            multiplier = moveUpgrades.SpeedInWeb(multiplier);
            multiplier *= IsDashing ? 1 : moveUpgrades.SpeedMultiplier(isSprinting);
        }
        if (!IsDashing)
        {
            WaterPool pool = WaterPool.At(rb.position);
            multiplier *= pool != null ? pool.speedInside : 1;
            multiplier *= Time.time < slowedUntil ? slowness : 1;
        }
        if (ghostSpeed > 0)
        {
            multiplier = ghostSpeed;
        }
        Vector2 wanted = inputDirection * currentSpeed * multiplier;
        float slipperiness = BiomeEffects.Instance != null && !IsDashing ? BiomeEffects.Instance.Slipperiness : 0;
        //On ice it takes a while to get going, and to stop.
        velocity = slipperiness > 0 ? Vector2.Lerp(velocity, wanted, Time.fixedDeltaTime * Mathf.Lerp(20, 1.5f, slipperiness)) : wanted;
        Vector2 motion = velocity * Time.fixedDeltaTime;
        Vector2 newPosition = rb.position + motion;
        rb.MovePosition(newPosition);
    }
}
