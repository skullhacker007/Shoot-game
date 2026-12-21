using UnityEngine;

/// <summary>
/// Shared solid-geometry checks for character movement and spawning. Keeps the player and zombies
/// from ending a move, or starting life, inside a solid (non-trigger) collider.
/// </summary>
public static class ObstacleGuard
{
    // Shrink the capsule slightly so resting on the ground or a surface is not reported as an overlap.
    // Must stay below CharacterController.skinWidth (0.05) so real wall penetration is still caught.
    private const float ContactInset = 0.025f;

    private static readonly Collider[] OverlapBuffer = new Collider[24];

    /// <summary>True when the controller's capsule, centred on worldPos, overlaps a solid collider other than itself.</summary>
    public static bool OverlapsSolid(CharacterController controller, Vector3 worldPos)
    {
        if (controller == null)
        {
            return false;
        }

        GetCapsule(controller, worldPos, out Vector3 p1, out Vector3 p2, out float radius);
        int hitCount = Physics.OverlapCapsuleNonAlloc(
            p1, p2, radius, OverlapBuffer, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            Collider other = OverlapBuffer[i];
            if (other != null && other != controller && !other.isTrigger)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// If the controller's capsule at pos overlaps solid geometry, finds the nearest nearby ground position where it
    /// does not. Returns false when pos is already clear (or nothing clear was found), so callers only move on true.
    /// </summary>
    public static bool TryFindClearPosition(CharacterController controller, Vector3 pos, out Vector3 clearPos)
    {
        clearPos = pos;
        if (controller == null || !OverlapsSolid(controller, pos))
        {
            return false;
        }

        for (float r = 0.3f; r <= 4f; r += 0.3f)
        {
            for (int a = 0; a < 16; a++)
            {
                float ang = a * (Mathf.PI * 2f / 16f);
                Vector3 probe = new Vector3(pos.x + Mathf.Cos(ang) * r, pos.y + 1f, pos.z + Mathf.Sin(ang) * r);
                if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 2.5f, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore) ||
                    hit.normal.y < 0.7f)
                {
                    continue;
                }

                Vector3 candidate = hit.point + Vector3.up * 0.03f;
                if (!OverlapsSolid(controller, candidate))
                {
                    clearPos = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Moves the transform to a known-good position with the controller disabled, then re-enables it.</summary>
    public static void RestorePosition(CharacterController controller, Transform target, Vector3 position)
    {
        bool wasEnabled = controller.enabled;
        controller.enabled = false;
        target.position = position;
        controller.enabled = wasEnabled;
        Physics.SyncTransforms();
    }

    /// <summary>True when an upright capsule standing on feetPos would overlap solid geometry.</summary>
    public static bool BodyBlockedAt(Vector3 feetPos, float radius, float height)
    {
        Vector3 p1 = feetPos + Vector3.up * (radius + ContactInset * 2f);
        Vector3 p2 = feetPos + Vector3.up * Mathf.Max(radius + ContactInset * 2f, height - radius);
        return Physics.CheckCapsule(p1, p2, radius, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore);
    }

    private static void GetCapsule(CharacterController controller, Vector3 worldPos, out Vector3 p1, out Vector3 p2, out float radius)
    {
        radius = Mathf.Max(0.01f, controller.radius - ContactInset);
        float halfHeight = Mathf.Max(radius, controller.height * 0.5f - ContactInset);
        Vector3 center = worldPos + controller.center;
        float capOffset = Mathf.Max(0f, halfHeight - radius);
        p1 = center + Vector3.up * capOffset;
        p2 = center - Vector3.up * capOffset;
    }
}
