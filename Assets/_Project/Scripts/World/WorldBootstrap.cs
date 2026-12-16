using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Prepares the world the player stands in: removes shadows, guarantees a ground plane, and creates the
/// zombie spawner and the Flooded Grounds background when they are missing.
/// </summary>
public static class WorldBootstrap
{
    /// <summary>Turns off all shadows and makes sure there is ground under the origin. Call before spawning the player.</summary>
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
        if (Physics.Raycast(new Vector3(0f, 1f, 0f), Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "RuntimeGround";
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
                Material mat = new Material(urpLit);
                mat.color = new Color(0.26f, 0.28f, 0.31f, 1f);
                renderer.sharedMaterial = mat;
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
        if (activeScene.path != "Assets/_Project/Scenes/SampleScene.unity" && activeScene.name != "SampleScene")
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
