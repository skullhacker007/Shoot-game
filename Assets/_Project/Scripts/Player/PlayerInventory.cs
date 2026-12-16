using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Tracks the player's Syringe with Water count. Pressing F uses one syringe,
/// healing 10% of max health and reducing the count by one.
/// </summary>
[RequireComponent(typeof(Health))]
public class PlayerInventory : MonoBehaviour
{
    public const float HealPercentPerSyringe = 10f;

    [SerializeField] private int syringeCount;

    private Health health;

    public int SyringeCount => syringeCount;

    /// <summary>Raised with the new syringe count whenever it changes.</summary>
    public event Action<int> SyringesChanged;

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.fKey.wasPressedThisFrame)
        {
            UseSyringe();
        }
    }

    /// <summary>Adds syringes to the inventory.</summary>
    public void AddSyringes(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        syringeCount += amount;
        SyringesChanged?.Invoke(syringeCount);
    }

    /// <summary>Uses one syringe if available and the player is hurt. Returns true when used.</summary>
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
