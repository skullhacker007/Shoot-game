using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Prepares the world the player stands in: removes shadows, guarantees a ground plane, and creates the
/// zombie spawner and the Flooded Grounds background when they are missing.
/// </summary>
public static class WorldBootstrap
{
    private static Material runtimeGroundMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        runtimeGroundMaterial = null;
    }

    public static void ReleaseRuntimeMaterials()
    {
        if (runtimeGroundMaterial != null)
        {
            Object.Destroy(runtimeGroundMaterial);
            runtimeGroundMaterial = null;
        }
    }

    public static void EnsureLightingAndGround()
    {
        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            light.shadows = LightShadows.None;
        }

        EnsureGroundExists();
    }

    /// <summary>Creates the zombie spawner and, for SampleScene, the Flooded Grounds background. Call after pickups are placed.</summary>
    public static void EnsureSpawnersAndBackground(Scene activeScene)
    {
        EnsureZombieSpawner();
        EnsureFloodedGroundsBackground(activeScene);
    }

    private static void EnsureGroundExists()
    {
        if (Physics.Raycast(new Vector3(0f, 1f, 0f), Vector3.down, 5f, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "RuntimeGround";
        if (GameLayers.EnvironmentLayer >= 0) ground.layer = GameLayers.EnvironmentLayer;
        ground.transform.position = Vector3.zero;
        ground.transform.localScale = new Vector3(10f, 1f, 10f);

        Renderer renderer = ground.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit != null)
            {
                if (runtimeGroundMaterial == null)
                {
                    runtimeGroundMaterial = new Material(urpLit) { name = "RuntimeGroundMat" };
                }
                runtimeGroundMaterial.color = new Color(0.26f, 0.28f, 0.31f, 1f);
                renderer.sharedMaterial = runtimeGroundMaterial;
            }
        }
    }

    private static void EnsureZombieSpawner()
    {
        if (Object.FindFirstObjectByType<ZombieSpawner>() != null)
        {
            return;
        }

        GameObject spawnerObject = new GameObject("ZombieSpawner");
        spawnerObject.AddComponent<ZombieSpawner>();
    }

    private static void EnsureFloodedGroundsBackground(Scene activeScene)
    {
        if (activeScene.path != GameConstants.SampleScenePath && activeScene.name != GameConstants.SampleSceneName)
        {
            return;
        }

        if (Object.FindFirstObjectByType<FloodedGroundsBackground>() != null)
        {
            return;
        }

        GameObject bgObject = new GameObject("FloodedGroundsBackground");
        bgObject.AddComponent<FloodedGroundsBackground>();
    }
}
