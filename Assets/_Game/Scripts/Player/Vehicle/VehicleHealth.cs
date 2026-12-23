using UnityEngine;
using DoomDriver.Economy;

/// <summary>
/// Manages player vehicle health points (HP), run-scoped Bumper Armor shields, damage, and destruction events.
/// Strictly decoupled from audio, VFX, and movement.
/// </summary>
public class VehicleHealth : MonoBehaviour
{
    public enum CollisionDamageOutcome
    {
        Ignored,
        AbsorbedByShield,
        Damaged
    }

    [Header("Health Settings")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private int currentHealth;

    private int baseMaxHealth;
    private int metaBonusMaxHealth;
    private int bonusMaxHealth;
    private int perkShieldCapacity;
    private int remainingDeliveryShields;
    private int unabsorbedCollisionsThisDelivery;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public int BaseMaxHealth => baseMaxHealth;
    public int PerkShieldCapacity => perkShieldCapacity;
    public int RemainingDeliveryShields => remainingDeliveryShields;
    public int UnabsorbedCollisionsThisDelivery => unabsorbedCollisionsThisDelivery;
    public bool IsDestroyed => currentHealth <= 0;

    /// <summary>
    /// Event fired whenever health changes. Passes (currentHealth, maxHealth).
    /// </summary>
    public event System.Action<int, int> OnHealthChanged;

    /// <summary>
    /// Event fired when Bumper Armor shield count changes. Passes (remainingShields, maxShields).
    /// </summary>
    public event System.Action<int, int> OnShieldsChanged;

    /// <summary>
    /// Event fired whenever damage is taken. Passes damage amount.
    /// </summary>
    public event System.Action<int> OnDamageTaken;

    /// <summary>
    /// Event fired when Bumper Armor absorbs a hit. Passes the damage that was blocked.
    /// </summary>
    public event System.Action<int> OnDamageAbsorbed;

    /// <summary>
    /// Event fired when health reaches zero.
    /// </summary>
    public event System.Action OnVehicleDestroyed;

    private void Awake()
    {
        baseMaxHealth = Mathf.Max(1, maxHealth);
        metaBonusMaxHealth = ReadMetaBonusMaxHealth();
        maxHealth = baseMaxHealth + metaBonusMaxHealth + bonusMaxHealth;
        currentHealth = maxHealth;
    }

    private void Start()
    {
        UpgradeManager.OnUpgradesChanged += HandleMetaUpgradesChanged;
        ResetHealth();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDeliveryStarted += ResetHealth;
            GameManager.Instance.OnOrderSelectionStarted += ResetHealth;
            GameManager.Instance.OnDayBriefingStarted += ResetHealth;
            GameManager.Instance.OnNewRunStarted += ResetHealth;
        }
    }

    private void OnDestroy()
    {
        UpgradeManager.OnUpgradesChanged -= HandleMetaUpgradesChanged;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDeliveryStarted -= ResetHealth;
            GameManager.Instance.OnOrderSelectionStarted -= ResetHealth;
            GameManager.Instance.OnDayBriefingStarted -= ResetHealth;
            GameManager.Instance.OnNewRunStarted -= ResetHealth;
        }
    }

    private static int ReadMetaBonusMaxHealth()
    {
        return UpgradeManager.Instance != null ? Mathf.Max(0, UpgradeManager.Instance.BonusMaxHealth) : 0;
    }

    private void HandleMetaUpgradesChanged()
    {
        int nextMeta = ReadMetaBonusMaxHealth();
        if (nextMeta == metaBonusMaxHealth) return;

        metaBonusMaxHealth = nextMeta;
        if (baseMaxHealth <= 0) baseMaxHealth = Mathf.Max(1, maxHealth);
        maxHealth = baseMaxHealth + metaBonusMaxHealth + bonusMaxHealth;
        currentHealth = Mathf.Min(maxHealth, currentHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void TakeDamage(int dmg)
    {
        TryApplyCollisionDamage(dmg);
    }

    /// <summary>
    /// Resolves collision damage against Bumper Armor shields first so callers can skip speed penalties when absorbed.
    /// </summary>
    public CollisionDamageOutcome TryApplyCollisionDamage(int dmg)
    {
        if (currentHealth <= 0 || dmg <= 0) return CollisionDamageOutcome.Ignored;

        if (remainingDeliveryShields > 0)
        {
            remainingDeliveryShields--;
            Debug.Log($"<color=lime>[VEHICLE HEALTH]</color> Bumper Armor absorbed {dmg} damage. Shields left: {remainingDeliveryShields}/{perkShieldCapacity}");
            OnDamageAbsorbed?.Invoke(dmg);
            OnShieldsChanged?.Invoke(remainingDeliveryShields, perkShieldCapacity);
            return CollisionDamageOutcome.AbsorbedByShield;
        }

        unabsorbedCollisionsThisDelivery++;
        ApplyDamage(dmg);
        return CollisionDamageOutcome.Damaged;
    }

    /// <summary>
    /// Applies bonus Max HP from run perks (e.g. Reinforced Frame) without changing base Inspector configuration.
    /// </summary>
    public void SetBonusMaxHealth(int bonus)
    {
        int clampedBonus = Mathf.Max(0, bonus);
        if (baseMaxHealth <= 0)
        {
            baseMaxHealth = Mathf.Max(1, maxHealth);
        }

        bonusMaxHealth = clampedBonus;
        maxHealth = baseMaxHealth + metaBonusMaxHealth + bonusMaxHealth;
        currentHealth = Mathf.Min(currentHealth, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    /// <summary>
    /// Restores vehicle HP up to MaxHealth (no-op if vehicle is already destroyed).
    /// </summary>
    public void Heal(int amount)
    {
        if (currentHealth <= 0 || amount <= 0) return;

        int next = Mathf.Min(maxHealth, currentHealth + amount);
        if (next == currentHealth) return;

        currentHealth = next;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    /// <summary>
    /// Configures Bumper Armor shields granted per delivery by the roguelike perk.
    /// </summary>
    public void SetPerkShieldCapacity(int capacity)
    {
        int nextCapacity = Mathf.Max(0, capacity);
        int delta = nextCapacity - perkShieldCapacity;
        perkShieldCapacity = nextCapacity;

        if (delta > 0)
        {
            remainingDeliveryShields = Mathf.Min(perkShieldCapacity, remainingDeliveryShields + delta);
        }
        else
        {
            remainingDeliveryShields = Mathf.Min(perkShieldCapacity, remainingDeliveryShields);
        }

        OnShieldsChanged?.Invoke(remainingDeliveryShields, perkShieldCapacity);
    }

    /// <summary>
    /// Unavoidable crash (fork crash barrier, wall after a missed turn): always destroys the vehicle.
    /// Bypasses Bumper Armor, because those callers already stop the world and rely on the delivery failing;
    /// an absorbed hit there would leave the car frozen with no way to end the delivery.
    /// </summary>
    public void TakeFatalDamage()
    {
        if (currentHealth <= 0) return;
        ApplyDamage(currentHealth);
    }

    private void ApplyDamage(int dmg)
    {
        currentHealth -= dmg;
        Debug.Log($"<color=red>[VEHICLE HEALTH]</color> Took {dmg} damage. Remaining HP: {currentHealth}");

        OnDamageTaken?.Invoke(dmg);

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            OnVehicleDestroyed?.Invoke();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.FailDelivery(DoomDriver.Economy.FailureReason.VehicleCrash);
            }
        }

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void ResetHealth()
    {
        if (baseMaxHealth <= 0)
        {
            baseMaxHealth = Mathf.Max(1, maxHealth);
        }

        metaBonusMaxHealth = ReadMetaBonusMaxHealth();
        maxHealth = baseMaxHealth + metaBonusMaxHealth + bonusMaxHealth;
        currentHealth = maxHealth;
        remainingDeliveryShields = perkShieldCapacity;
        unabsorbedCollisionsThisDelivery = 0;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnShieldsChanged?.Invoke(remainingDeliveryShields, perkShieldCapacity);
    }
}

