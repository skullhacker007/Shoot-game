using Conquerror.Interaction.UI;
using UnityEngine;

/// <summary>
/// Creates the runtime UI the player needs (interaction prompt, shooting crosshair, HUD) when the scene does not already have it.
/// </summary>
public static class HudBootstrap
{
    /// <summary>Ensures every player-facing UI object exists and is bound to the given character.</summary>
    public static void EnsureAll(GameObject character)
    {
        EnsureInteractionPromptUI();
        EnsureShootingCrosshairUI();
        EnsurePlayerHUD(character);
    }

    private static void EnsureInteractionPromptUI()
    {
        InteractionPromptUI promptUI = Object.FindFirstObjectByType<InteractionPromptUI>();
        if (promptUI == null)
        {
            GameObject uiObject = new GameObject("InteractionPromptUI");
            promptUI = uiObject.AddComponent<InteractionPromptUI>();
        }

        Transform defaultDot = promptUI.transform.Find("InteractionPromptCanvas/Crosshair");
        if (defaultDot != null)
        {
            defaultDot.gameObject.SetActive(false);
        }
    }

    private static void EnsureShootingCrosshairUI()
    {
        if (Object.FindFirstObjectByType<ShootingCrosshairUI>() != null)
        {
            return;
        }

        GameObject crosshairObj = new GameObject("ShootingCrosshairUI");
        crosshairObj.AddComponent<ShootingCrosshairUI>();
    }

    private static void EnsurePlayerHUD(GameObject character)
    {
        PlayerHUD hud = Object.FindFirstObjectByType<PlayerHUD>();
        if (hud == null)
        {
            GameObject hudObject = new GameObject("PlayerHUD");
            hud = hudObject.AddComponent<PlayerHUD>();
        }

        hud.Bind(character);
    }
}
