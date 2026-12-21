using Conquerror.Interaction;
using UnityEngine;

/// <summary>
/// Single place that switches the player's control components on and off, so gameplay states
/// (game over, mounting a vehicle, the gameplay start gate) never repeat the component list.
/// </summary>
public static class PlayerControls
{
    /// <summary>Walking/stance controller and weapons. Turned off while riding a vehicle or dead.</summary>
    public static void SetOnFootEnabled(GameObject player, bool enabled)
    {
        SetBehaviourEnabled<HumanController>(player, enabled);
        SetBehaviourEnabled<PlayerWeapons>(player, enabled);
    }

    /// <summary>Interaction detection for pickups and mounting. Turned off after death.</summary>
    public static void SetInteractionEnabled(GameObject player, bool enabled)
    {
        SetBehaviourEnabled<Interactor>(player, enabled);
    }

    /// <summary>Turns the CharacterController off, so the character can be moved or parented without collision.</summary>
    public static void SetCharacterControllerEnabled(GameObject player, bool enabled)
    {
        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.enabled = enabled;
        }
    }

    /// <summary>Moves the character to a new world pose without the CharacterController pushing it back.</summary>
    public static void Teleport(GameObject player, Vector3 position, Quaternion rotation)
    {
        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.enabled = false;
        }

        player.transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();

        if (controller != null)
        {
            controller.enabled = true;
        }
    }

    private static void SetBehaviourEnabled<T>(GameObject target, bool enabled) where T : Behaviour
    {
        T component = target.GetComponent<T>();
        if (component != null)
        {
            component.enabled = enabled;
        }
    }
}
