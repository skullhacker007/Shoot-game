using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Renders and smoothly interpolates a remote multiplayer survivor in real time:
/// position, rotation, locomotion animations, equipped weapon model, gunfire/melee VFX,
/// and a floating callsign + health bar nametag facing the local camera.
/// </summary>
public class RemotePlayerAvatar : MonoBehaviour
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int HoldingHash = Animator.StringToHash("Holding");
    private static readonly int HoldingTwoHandedHash = Animator.StringToHash("HoldingTwoHanded");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int TalkHash = Animator.StringToHash("Talk");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    public int PlayerId { get; private set; }
    public string PlayerName { get; private set; }

    private Animator animator;
    private Transform rightHandBone;
    private GameObject equippedWeaponObj;
    private string currentWeaponName = string.Empty;

    private Vector3 targetPosition;
    private float targetYaw;
    private float targetSpeed;
    private float targetMoveX;
    private float targetMoveZ;
    private bool targetGrounded = true;
    private byte targetStance;
    private bool targetDead;
    private float currentHealth = 100f;
    private float maxHealth = 100f;
    private float lastHealth = -1f;
    private float hitFlashTimer;
    private bool hasReceivedState;

    private Renderer[] cachedRenderers;
    private MaterialPropertyBlock propBlock;
    private Transform nameTagRoot;
    private TextMeshProUGUI nameTagText;
    private Image healthFillImage;

    public void Initialize(int playerId, string playerName)
    {
        PlayerId = playerId;
        PlayerName = string.IsNullOrWhiteSpace(playerName) ? $"Survivor {playerId}" : playerName;
        gameObject.name = $"RemotePlayer_{PlayerId}_{PlayerName}";

        animator = GetComponent<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            if (animator.isHuman)
            {
                rightHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand);
            }
        }

        // Disable local player physics/controls/input scripts if present on the prefab
        HumanController localController = GetComponent<HumanController>();
        if (localController != null) Destroy(localController);

        PlayerWeapons localWeapons = GetComponent<PlayerWeapons>();
        if (localWeapons != null) Destroy(localWeapons);

        PlayerInventory localInv = GetComponent<PlayerInventory>();
        if (localInv != null) Destroy(localInv);

        CharacterController cc = GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        propBlock = new MaterialPropertyBlock();
        BlobShadow.Attach(gameObject, 0.50f);
        BuildNameTag();
    }

    public void ApplyState(in NetworkPlayerState state)
    {
        targetPosition = state.Position;
        targetYaw = state.Yaw;
        targetSpeed = state.Speed;
        targetMoveX = state.MoveX;
        targetMoveZ = state.MoveZ;
        targetGrounded = state.IsGrounded;
        targetStance = state.Stance;
        targetDead = state.IsDead;

        if (lastHealth >= 0f && state.Health < lastHealth - 0.5f)
        {
            hitFlashTimer = 0.14f;
            ApplyHitTint(true);
        }
        lastHealth = state.Health;
        currentHealth = state.Health;
        maxHealth = Mathf.Max(1f, state.MaxHealth);

        if (!hasReceivedState)
        {
            hasReceivedState = true;
            transform.SetPositionAndRotation(targetPosition, Quaternion.Euler(0f, targetYaw, 0f));
        }

        if (!string.Equals(currentWeaponName, state.EquippedWeapon, System.StringComparison.Ordinal))
        {
            UpdateEquippedWeaponVisual(state.EquippedWeapon);
        }

        UpdateHealthBar();
    }

    public void PlayAction(byte actionCode)
    {
        if (animator == null) return;
        if (actionCode == 1) animator.SetTrigger(JumpHash);
        else if (actionCode == 2) animator.SetTrigger(TalkHash);
    }

    public void PlayShot(in NetworkShotEvent shot)
    {
        Vector3 dir = shot.AimDirection.sqrMagnitude > 0.0001f ? shot.AimDirection.normalized : transform.forward;
        Bullet.SpawnMuzzleFlash(shot.MuzzlePos, dir);
        GameAudio.PlayGunshot(shot.WeaponName, shot.MuzzlePos);

        int count = Mathf.Clamp(shot.Pellets, 1, 8);
        for (int i = 0; i < count; i++)
        {
            Vector3 shotDir = dir;
            if (shot.SpreadDegrees > 0.01f)
            {
                Vector2 cone = Random.insideUnitCircle * shot.SpreadDegrees;
                shotDir = (Quaternion.LookRotation(dir) * Quaternion.Euler(cone.y, cone.x, 0f)) * Vector3.forward;
            }
            // Spawn visual bullet ignoring this remote player's transform.
            Bullet.Spawn(shot.MuzzlePos, shotDir, transform, damage: 0f);
        }
    }

    public void PlayMelee(bool isHeavy)
    {
        if (animator != null) animator.SetTrigger(AttackHash);
        GameAudio.PlaySwordSwing(isHeavy, string.IsNullOrEmpty(currentWeaponName), transform.position + Vector3.up * 1.2f);
    }

    private void Update()
    {
        if (hitFlashTimer > 0f)
        {
            hitFlashTimer -= Time.deltaTime;
            if (hitFlashTimer <= 0f)
            {
                ApplyHitTint(false);
            }
        }

        if (!hasReceivedState)
        {
            return;
        }

        float dt = Time.deltaTime;
        float posT = 1f - Mathf.Exp(-14f * dt);
        transform.position = Vector3.Lerp(transform.position, targetPosition, posT);

        float stancePitch = targetStance == 2 ? 75f : 0f;
        Quaternion desiredRot = targetDead
            ? Quaternion.Euler(-85f, targetYaw, 0f)
            : Quaternion.Euler(stancePitch, targetYaw, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, posT);

        if (animator != null)
        {
            animator.SetFloat(SpeedHash, targetSpeed, 0.08f, dt);
            animator.SetFloat(MoveXHash, targetMoveX, 0.08f, dt);
            animator.SetFloat(MoveZHash, targetMoveZ, 0.08f, dt);
            animator.SetBool(IsGroundedHash, targetGrounded);
        }

        if (nameTagRoot != null)
        {
            float tagY = targetStance == 2 ? 1.15f : (targetStance == 1 ? 1.68f : 2.25f);
            Vector3 lp = nameTagRoot.localPosition;
            lp.y = Mathf.Lerp(lp.y, tagY, posT);
            nameTagRoot.localPosition = lp;
        }
    }

    private void ApplyHitTint(bool active)
    {
        if (cachedRenderers == null || propBlock == null) return;
        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer r = cachedRenderers[i];
            if (r == null || r.gameObject.name == "BlobShadow") continue;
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
                    propBlock.SetColor(BaseColorId, Color.Lerp(mat.GetColor(BaseColorId), Color.red, 0.55f));
                if (mat != null && mat.HasProperty(ColorId))
                    propBlock.SetColor(ColorId, Color.Lerp(mat.GetColor(ColorId), Color.red, 0.55f));
                r.SetPropertyBlock(propBlock, m);
            }
        }
    }

    private void LateUpdate()
    {
        if (nameTagRoot != null && Camera.main != null)
        {
            Transform camT = Camera.main.transform;
            nameTagRoot.rotation = Quaternion.LookRotation(nameTagRoot.position - camT.position);
        }
    }

    private void UpdateEquippedWeaponVisual(string weaponName)
    {
        currentWeaponName = weaponName ?? string.Empty;
        if (equippedWeaponObj != null)
        {
            Destroy(equippedWeaponObj);
            equippedWeaponObj = null;
        }

        bool hasWeapon = !string.IsNullOrEmpty(currentWeaponName);
        if (animator != null)
        {
            animator.SetBool(HoldingHash, hasWeapon);
            bool twoHanded = currentWeaponName == "AK74" || currentWeaponName == "M4_8" || currentWeaponName == "Bennelli_M4" || currentWeaponName == "TH_Sword03";
            animator.SetBool(HoldingTwoHandedHash, twoHanded);
        }

        if (!hasWeapon || rightHandBone == null)
        {
            return;
        }

        GameObject prefab = Resources.Load<GameObject>(GameConstants.WeaponsResourceFolder + currentWeaponName);
        if (prefab == null)
        {
            return;
        }

        equippedWeaponObj = Instantiate(prefab, rightHandBone);
        equippedWeaponObj.transform.localPosition = new Vector3(0.02f, 0.04f, 0.02f);
        equippedWeaponObj.transform.localRotation = Quaternion.identity;
        equippedWeaponObj.transform.localScale = Vector3.one * WeaponCatalog.GetDisplayScale(currentWeaponName);

        foreach (Collider col in equippedWeaponObj.GetComponentsInChildren<Collider>(true))
        {
            col.enabled = false;
        }
        foreach (Renderer r in equippedWeaponObj.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    private void BuildNameTag()
    {
        GameObject rootObj = new GameObject("NameTag");
        rootObj.transform.SetParent(transform, false);
        rootObj.transform.localPosition = new Vector3(0f, 2.25f, 0f);
        nameTagRoot = rootObj.transform;

        Canvas canvas = rootObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 10;

        RectTransform canvasRect = rootObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(220f, 52f);
        rootObj.transform.localScale = Vector3.one * 0.008f;

        GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObj.transform.SetParent(rootObj.transform, false);
        RectTransform labelRect = labelObj.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0f, 0.42f);
        labelRect.anchorMax = new Vector2(1f, 1f);
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        nameTagText = labelObj.GetComponent<TextMeshProUGUI>();
        nameTagText.font = Resources.Load<TMP_FontAsset>(GameConstants.BodyFontResourcePath) ?? TMP_Settings.defaultFontAsset;
        nameTagText.fontSize = 24f;
        nameTagText.alignment = TextAlignmentOptions.Center;
        nameTagText.text = PlayerName.ToUpperInvariant();
        nameTagText.color = new Color(0.95f, 0.96f, 0.97f, 0.96f);
        nameTagText.outlineWidth = 0.22f;
        nameTagText.outlineColor = Color.black;
        nameTagText.raycastTarget = false;

        GameObject trackObj = new GameObject("HealthTrack", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(rootObj.transform, false);
        RectTransform trackRect = trackObj.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0.15f, 0.14f);
        trackRect.anchorMax = new Vector2(0.85f, 0.34f);
        trackRect.offsetMin = Vector2.zero;
        trackRect.offsetMax = Vector2.zero;
        Image trackImg = trackObj.GetComponent<Image>();
        trackImg.color = new Color(0.05f, 0.07f, 0.10f, 0.85f);
        trackImg.raycastTarget = false;

        GameObject fillObj = new GameObject("HealthFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackRect, false);
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(2f, 2f);
        fillRect.offsetMax = new Vector2(-2f, -2f);
        healthFillImage = fillObj.GetComponent<Image>();
        healthFillImage.color = new Color(0.22f, 0.80f, 0.50f, 1f);
        healthFillImage.raycastTarget = false;
    }

    private void UpdateHealthBar()
    {
        if (healthFillImage == null) return;
        float ratio = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
        RectTransform fillRect = healthFillImage.rectTransform;
        fillRect.anchorMax = new Vector2(ratio, 1f);
        healthFillImage.color = ratio > 0.5f
            ? new Color(0.22f, 0.80f, 0.50f, 1f)
            : (ratio > 0.25f ? new Color(0.95f, 0.68f, 0.16f, 1f) : new Color(0.92f, 0.22f, 0.20f, 1f));
    }
}
