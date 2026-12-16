using System;
using UnityEngine;

/// <summary>
/// Shared health and damage receiver for the player and zombies.
/// Supports passive regeneration and in-place recovery for the player (so exploration is never reset),
/// and death cleanup for enemies.
/// </summary>
public class Health : MonoBehaviour
{
    [SerializeField] private float maxHealth = 150f;
    [SerializeField] private bool respawnOnDeath;
    [SerializeField] private bool healInPlaceOnZero;
    [SerializeField] private float respawnDelay = 1.5f;
    [SerializeField] private bool enableRegen = true;
    [SerializeField] private float regenDelay = 4f;
    [SerializeField] private float regenRate = 15f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private float currentHealth;
    private float hitFlashTimer;
    private float lastDamageTime = -100f;
    private Renderer[] cachedRenderers;
    private MaterialPropertyBlock propBlock;
    private Vector3 initialSpawnPos;
    private Quaternion initialSpawnRot;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsDead => currentHealth <= 0f;

    public event Action<float, float> HealthChanged;
    public event Action Died;

    private void Awake()
    {
        currentHealth = maxHealth;
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        propBlock = new MaterialPropertyBlock();
        initialSpawnPos = transform.position;
        initialSpawnRot = transform.rotation;
    }

    public void SetSpawnPoint(Vector3 pos, Quaternion rot)
    {
        initialSpawnPos = pos;
        initialSpawnRot = rot;
    }

    public void Configure(float newMaxHealth, bool shouldRespawn, bool healInPlace = false)
    {
        maxHealth = Mathf.Max(1f, newMaxHealth);
        currentHealth = maxHealth;
        respawnOnDeath = shouldRespawn;
        healInPlaceOnZero = healInPlace;
        enableRegen = healInPlace || shouldRespawn;
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        if (hitFlashTimer > 0f)
        {
            hitFlashTimer -= dt;
            if (hitFlashTimer <= 0f)
            {
                ApplyHitTint(false);
            }
        }

        if (enableRegen && !IsDead && currentHealth < maxHealth && Time.time - lastDamageTime >= regenDelay)
        {
            currentHealth = Mathf.Min(maxHealth, currentHealth + regenRate * dt);
        }
    }

    public void TakeDamage(float amount, Vector3 hitDirection)
    {
        if (IsDead || amount <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        lastDamageTime = Time.time;
        hitFlashTimer = 0.12f;
        ApplyHitTint(true);

        HealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0f)
        {
            Died?.Invoke();
            if (healInPlaceOnZero)
            {
                Invoke(nameof(RecoverInPlace), respawnDelay);
            }
            else if (respawnOnDeath)
            {
                Invoke(nameof(Respawn), respawnDelay);
            }
        }
    }

    /// <summary>Restores health by the given amount, capped at max health. Ignored while dead.</summary>
    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void RecoverInPlace()
    {
        currentHealth = maxHealth;
        ApplyHitTint(false);
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void Respawn()
    {
        CharacterController cc = GetComponent<CharacterController>();
        if (cc != null)
        {
            cc.enabled = false;
        }

        transform.SetPositionAndRotation(initialSpawnPos, initialSpawnRot);

        if (cc != null)
        {
            cc.enabled = true;
        }

        currentHealth = maxHealth;
        ApplyHitTint(false);
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void ApplyHitTint(bool active)
    {
        if (cachedRenderers == null || propBlock == null)
        {
            return;
        }

        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer r = cachedRenderers[i];
            if (r == null)
            {
                continue;
            }

            Material[] mats = r.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (!active)
                {
                    r.SetPropertyBlock(null, m);
                    continue;
                }

                r.GetPropertyBlock(propBlock, m);
                Material mat = mats[m];
                if (mat != null && mat.HasProperty(BaseColorId))
                {
                    propBlock.SetColor(BaseColorId, Color.Lerp(mat.GetColor(BaseColorId), Color.red, 0.55f));
                }
                if (mat != null && mat.HasProperty(ColorId))
                {
                    propBlock.SetColor(ColorId, Color.Lerp(mat.GetColor(ColorId), Color.red, 0.55f));
                }
                r.SetPropertyBlock(propBlock, m);
            }
        }
    }
}
