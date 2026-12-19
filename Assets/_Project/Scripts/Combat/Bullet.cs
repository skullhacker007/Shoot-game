using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Pooled, zero-allocation bullet projectile with swept raycast hit detection,
/// headshot multiplier detection, hitmarker notification, and pooled sparks.
/// </summary>
public class Bullet : MonoBehaviour
{
    private const int InitialPoolSize = 32;
    private const int MaxBulletPoolSize = 64;
    private const int MaxSparkPoolSize = 32;
    private const float HeadshotMultiplier = 2.0f;

    private static readonly Stack<Bullet> BulletPool = new Stack<Bullet>(InitialPoolSize);
    private static readonly Stack<GameObject> SparkPool = new Stack<GameObject>(16);
    private static readonly RaycastHit[] RayHitBuffer = new RaycastHit[64];
    private static Transform poolRoot;

    private static Material sharedBulletMaterial;
    private static Material sharedFlashMaterial;
    private static Material sharedSparkMaterial;

    /// <summary>Raised when a bullet damages an enemy: (isKill, isHeadshot).</summary>
    public static event Action<bool, bool> EnemyHit;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        BulletPool.Clear();
        SparkPool.Clear();
        poolRoot = null;
        EnemyHit = null;
        ReleaseSharedMaterials();
    }

    private static Transform GetPoolRoot()
    {
        if (poolRoot == null)
        {
            GameObject root = new GameObject("BulletPoolRoot");
            poolRoot = root.transform;
        }
        return poolRoot;
    }

    public static void ReleaseSharedMaterials()
    {
        if (sharedBulletMaterial != null) { Destroy(sharedBulletMaterial); sharedBulletMaterial = null; }
        if (sharedFlashMaterial != null) { Destroy(sharedFlashMaterial); sharedFlashMaterial = null; }
        if (sharedSparkMaterial != null) { Destroy(sharedSparkMaterial); sharedSparkMaterial = null; }
    }

    public static void PrewarmPool(int bulletCount = 24, int sparkCount = 12)
    {
        GetBulletMaterial();
        GetFlashMaterial();
        GetSparkMaterial();

        int missingBullets = bulletCount - BulletPool.Count;
        List<Bullet> createdBullets = new List<Bullet>(Mathf.Max(0, missingBullets));
        for (int i = 0; i < missingBullets; i++)
        {
            Bullet b = CreateBulletInstance();
            b.gameObject.SetActive(false);
            createdBullets.Add(b);
        }
        for (int i = 0; i < createdBullets.Count; i++)
        {
            BulletPool.Push(createdBullets[i]);
        }

        int missingSparks = sparkCount - SparkPool.Count;
        List<GameObject> createdSparks = new List<GameObject>(Mathf.Max(0, missingSparks));
        for (int i = 0; i < missingSparks; i++)
        {
            GameObject s = CreateSparkInstance(GetFlashMaterial());
            s.SetActive(false);
            createdSparks.Add(s);
        }
        for (int i = 0; i < createdSparks.Count; i++)
        {
            SparkPool.Push(createdSparks[i]);
        }
    }

    public static Material[] GetWarmupMaterials()
    {
        return new[] { GetBulletMaterial(), GetFlashMaterial(), GetSparkMaterial() };
    }

    private Vector3 velocity;
    private float remainingLife;
    private float damage;
    private Transform shooterRoot;

    public static void Spawn(Vector3 muzzlePosition, Vector3 direction, Transform shooter, float damage = 25f, float speed = 85f, float lifetime = 1.8f)
    {
        Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        Bullet bullet = GetFromPool();
        bullet.transform.position = muzzlePosition;
        bullet.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
        bullet.velocity = dir * speed;
        bullet.remainingLife = lifetime;
        bullet.damage = damage;
        bullet.shooterRoot = shooter;
        bullet.gameObject.SetActive(true);
    }

    public static void SpawnMuzzleFlash(Vector3 muzzlePosition, Vector3 direction)
    {
        Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        GameObject flash = GetSpark(sharedFlashMaterial != null ? sharedFlashMaterial : GetFlashMaterial());
        flash.name = "MuzzleFlash";
        flash.transform.position = muzzlePosition + dir * 0.02f;
        flash.transform.rotation = Quaternion.LookRotation(dir);
        flash.transform.localScale = new Vector3(0.042f, 0.042f, 0.07f);
        flash.SetActive(true);

        PooledSpark timer = flash.GetComponent<PooledSpark>();
        timer.Trigger(0.025f);
    }

    private static Bullet GetFromPool()
    {
        while (BulletPool.Count > 0)
        {
            Bullet pooled = BulletPool.Pop();
            if (pooled != null)
            {
                return pooled;
            }
        }

        return CreateBulletInstance();
    }

    private static Bullet CreateBulletInstance()
    {

        GameObject bulletObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        bulletObj.name = "Bullet";
        bulletObj.transform.SetParent(GetPoolRoot(), false);
        bulletObj.transform.localScale = new Vector3(0.012f, 0.026f, 0.012f);

        Collider col = bulletObj.GetComponent<Collider>();
        if (col != null)
        {
            Destroy(col);
        }

        Renderer renderer = bulletObj.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = GetBulletMaterial();
        }

        return bulletObj.AddComponent<Bullet>();
    }

    private void ReturnToPool()
    {
        if (BulletPool.Count >= MaxBulletPoolSize)
        {
            Destroy(gameObject);
            return;
        }
        gameObject.SetActive(false);
        BulletPool.Push(this);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        remainingLife -= dt;
        if (remainingLife <= 0f)
        {
            ReturnToPool();
            return;
        }

        Vector3 start = transform.position;
        Vector3 step = velocity * dt;
        float distance = step.magnitude;

        if (distance > 0.0001f)
        {
            int hitCount = Physics.RaycastNonAlloc(
                start,
                step / distance,
                RayHitBuffer,
                distance,
                GameLayers.CombatHitMask,
                QueryTriggerInteraction.Ignore);

            float closestDist = float.MaxValue;
            RaycastHit? validHit = null;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = RayHitBuffer[i];
                if (shooterRoot != null && hit.transform.IsChildOf(shooterRoot))
                {
                    continue;
                }

                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    validHit = hit;
                }
            }

            if (validHit.HasValue)
            {
                HandleHit(validHit.Value);
                return;
            }
        }

        transform.position = start + step;
    }

    private void HandleHit(RaycastHit hit)
    {
        Health targetHealth = hit.collider.GetComponentInParent<Health>();
        bool hitEnemy = targetHealth != null && !targetHealth.IsDead;

        if (hitEnemy)
        {
            bool isHeadshot = IsHeadshotHit(hit);
            float finalDamage = isHeadshot ? damage * HeadshotMultiplier : damage;
            targetHealth.TakeDamage(finalDamage, velocity.normalized, isHeadshot);
            bool killed = targetHealth.IsDead;
            EnemyHit?.Invoke(killed, isHeadshot);
            GameAudio.PlayHitmarker(killed, isHeadshot);
        }

        if (hit.rigidbody != null)
        {
            hit.rigidbody.AddForceAtPosition(velocity.normalized * 6f, hit.point, ForceMode.Impulse);
        }

        // Zombie bodies always get the flesh impact, even when already dead and collapsing, so they never sound like metal.
        bool hitZombie = hitEnemy || hit.collider.GetComponentInParent<ZombieAI>() != null;
        GameAudio.PlayBulletImpact(hit.point, hitZombie);
        SpawnImpactSpark(hit.point, hit.normal);
        ReturnToPool();
    }

    private static bool IsHeadshotHit(RaycastHit hit)
    {
        if (hit.collider == null)
        {
            return false;
        }

        Animator anim = hit.collider.GetComponentInParent<Animator>();
        if (anim != null && anim.isHuman)
        {
            Transform headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            if (headBone != null)
            {
                return hit.point.y >= headBone.position.y - 0.14f;
            }
        }

        Bounds b = hit.collider.bounds;
        if (b.size.y < 1.0f)
        {
            return false;
        }

        float headThresholdY = b.min.y + b.size.y * 0.76f;
        return hit.point.y >= headThresholdY;
    }

    private static void SpawnImpactSpark(Vector3 point, Vector3 normal)
    {
        GameObject spark = GetSpark(sharedSparkMaterial != null ? sharedSparkMaterial : GetSparkMaterial());
        spark.name = "BulletImpact";
        spark.transform.position = point + normal * 0.015f;
        spark.transform.localScale = Vector3.one * 0.032f;
        spark.SetActive(true);

        PooledSpark timer = spark.GetComponent<PooledSpark>();
        timer.Trigger(0.045f);
    }

    private static GameObject GetSpark(Material mat)
    {
        GameObject spark = null;
        while (SparkPool.Count > 0 && spark == null)
        {
            spark = SparkPool.Pop();
        }

        if (spark == null)
        {
            spark = CreateSparkInstance(mat);
        }
        else
        {
            Renderer r = spark.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
            }
        }

        return spark;
    }

    private static GameObject CreateSparkInstance(Material mat)
    {
        GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        spark.transform.SetParent(GetPoolRoot(), false);
        Collider col = spark.GetComponent<Collider>();
        if (col != null)
        {
            Destroy(col);
        }

        Renderer renderer = spark.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = mat;
        }

        spark.AddComponent<PooledSpark>();
        return spark;
    }

    private sealed class PooledSpark : MonoBehaviour
    {
        private float timer;

        public void Trigger(float duration)
        {
            timer = duration;
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                if (SparkPool.Count >= MaxSparkPoolSize)
                {
                    Destroy(gameObject);
                    return;
                }
                gameObject.SetActive(false);
                SparkPool.Push(gameObject);
            }
        }
    }

    private static Material GetBulletMaterial()
    {
        if (sharedBulletMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            sharedBulletMaterial = new Material(shader) { name = "SharedBulletMat" };
            if (sharedBulletMaterial.HasProperty("_BaseColor"))
            {
                sharedBulletMaterial.SetColor("_BaseColor", new Color(0.86f, 0.67f, 0.28f, 1f));
            }
            if (sharedBulletMaterial.HasProperty("_Metallic"))
            {
                sharedBulletMaterial.SetFloat("_Metallic", 0.85f);
            }
            if (sharedBulletMaterial.HasProperty("_Smoothness"))
            {
                sharedBulletMaterial.SetFloat("_Smoothness", 0.65f);
            }
        }
        return sharedBulletMaterial;
    }

    private static Material GetFlashMaterial()
    {
        if (sharedFlashMaterial == null)
        {
            sharedFlashMaterial = CreateSoftFlashMaterial("SharedFlashMat", new Color(1f, 0.78f, 0.35f, 1f));
        }
        return sharedFlashMaterial;
    }

    private static Material GetSparkMaterial()
    {
        if (sharedSparkMaterial == null)
        {
            sharedSparkMaterial = CreateSoftFlashMaterial("SharedSparkMat", new Color(1f, 0.7f, 0.25f, 1f));
        }
        return sharedSparkMaterial;
    }

    private static Material CreateSoftFlashMaterial(string name, Color baseColor)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
        Material mat = new Material(shader) { name = name };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        return mat;
    }
}
