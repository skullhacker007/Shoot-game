using UnityEngine;

/// <summary>
/// Tracks the player's Syringe with Water count. Uses GameInput.HealPressed (F / D-pad Up)
/// to heal 10% of max health.
/// </summary>
[RequireComponent(typeof(Health))]
public class PlayerInventory : MonoBehaviour
{
    public const float HealPercentPerSyringe = 10f;

    [SerializeField] private int syringeCount;

    private Health health;

    public int SyringeCount => syringeCount;
    public event System.Action<int> SyringesChanged;

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            return;
        }

        if (MotorcycleInteractable.ActiveInstance != null && MotorcycleInteractable.ActiveInstance.IsOccupied)
        {
            return;
        }

        if (GameInput.HealPressed)
        {
            UseSyringe();
        }
    }

    public void AddSyringes(int amount)
    {
        if (amount <= 0) return;
        syringeCount += amount;
        SyringesChanged?.Invoke(syringeCount);
    }

    public bool UseSyringe()
    {
        if (syringeCount <= 0 || health == null || health.IsDead || health.CurrentHealth >= health.MaxHealth)
        {
            return false;
        }

        syringeCount--;
        health.Heal(health.MaxHealth * HealPercentPerSyringe / 100f);
        SyringesChanged?.Invoke(syringeCount);
        return true;
    }
}
