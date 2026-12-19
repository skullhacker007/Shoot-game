using System;
using UnityEngine;

/// <summary>
/// Shared health and damage receiver for the player and zombies.
/// Fires HealthChanged reliably during damage, healing, and passive regeneration,
/// supports clean ResetForPool for zombie object pooling, and emits Damaged for stagger/knockback/hitmarkers.
/// </summary>
public class Health : MonoBehaviour
{
    [SerializeField] private float maxHealth = 150f;
    [SerializeField] private bool respawnOnDeath;
    [SerializeField] private bool healInPlaceOnZero;
    [SerializeField] private float respawnDelay = 1.5f;
    [SerializeField] private bool enableRegen;
    [SerializeField] private float regenDelay = 4f;
    [SerializeField] private float regenRate = 15f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private float currentHealth;
    private float hitFlashTimer;
    private float lastDamageTime = -100f;
    private float lastReportedRegenHealth = -1f;
    private Renderer[] cachedRenderers;
    private MaterialPropertyBlock propBlock;
    private Vector3 initialSpawnPos;
    private Quaternion initialSpawnRot;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsDead => currentHealth <= 0f;
    public Vector3 LastHitDirection { get; private set; } = Vector3.forward;
    public bool LastHitWasHeadshot { get; private set; }

    public event Action<float, float> HealthChanged;
    public event Action<float, Vector3, bool> Damaged;
    public event Action Died;

    private void Awake()
    {
        currentHealth = maxHealth;
        lastReportedRegenHealth = currentHealth;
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
        lastReportedRegenHealth = currentHealth;
        respawnOnDeath = shouldRespawn;
        healInPlaceOnZero = healInPlace;
        enableRegen = healInPlace || shouldRespawn;
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    /// <summary>Resets health and visual flash state when recycling a pooled actor.</summary>
    public void ResetForPool(float newMaxHealth = -1f)
    {
        CancelInvoke();
        if (newMaxHealth > 0f)
        {
            maxHealth = newMaxHealth;
        }
        currentHealth = maxHealth;
        lastReportedRegenHealth = currentHealth;
        hitFlashTimer = 0f;
        lastDamageTime = -100f;
        LastHitDirection = Vector3.forward;
        LastHitWasHeadshot = false;
        ApplyHitTint(false);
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
            if (currentHealth >= maxHealth || Mathf.Abs(currentHealth - lastReportedRegenHealth) >= 0.25f)
            {
                lastReportedRegenHealth = currentHealth;
                HealthChanged?.Invoke(currentHealth, maxHealth);
            }
        }
    }

    public void TakeDamage(float amount, Vector3 hitDirection)
    {
        TakeDamage(amount, hitDirection, isHeadshot: false);
    }

    public void TakeDamage(float amount, Vector3 hitDirection, bool isHeadshot)
    {
        if (IsDead || amount <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        lastReportedRegenHealth = currentHealth;
        lastDamageTime = Time.time;
        LastHitDirection = hitDirection.sqrMagnitude > 0.001f ? hitDirection.normalized : Vector3.forward;
        LastHitWasHeadshot = isHeadshot;
        hitFlashTimer = 0.12f;
        ApplyHitTint(true);

        bool willDie = currentHealth <= 0f;
        Damaged?.Invoke(amount, LastHitDirection, isHeadshot);
        HealthChanged?.Invoke(currentHealth, maxHealth);

        if (willDie && currentHealth <= 0f)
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

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        lastReportedRegenHealth = currentHealth;
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void RecoverInPlace()
    {
        currentHealth = maxHealth;
        lastReportedRegenHealth = currentHealth;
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
        lastReportedRegenHealth = currentHealth;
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
            if (r == null || r.gameObject.name == "BlobShadow")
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
                Color flashTarget = LastHitWasHeadshot ? new Color(1f, 0.85f, 0.15f, 1f) : Color.red;
                if (mat != null && mat.HasProperty(BaseColorId))
                {
                    propBlock.SetColor(BaseColorId, Color.Lerp(mat.GetColor(BaseColorId), flashTarget, 0.55f));
                }
                if (mat != null && mat.HasProperty(ColorId))
                {
                    propBlock.SetColor(ColorId, Color.Lerp(mat.GetColor(ColorId), flashTarget, 0.55f));
                }
                r.SetPropertyBlock(propBlock, m);
            }
        }
    }
}
