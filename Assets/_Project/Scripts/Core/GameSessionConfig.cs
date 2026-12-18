using System;
using UnityEngine;

/// <summary>
/// Supported game modes for Zombie Hunter.
/// Multiplayer is visible in mode selection but disabled until networking is implemented.
/// </summary>
public enum ZombieGameMode
{
    SinglePlayer = 0,
    Multiplayer = 1,
}

/// <summary>
/// Holds the survivor callsign and selected game mode chosen on the startup menu
/// across scene transitions into gameplay without altering gameplay mechanics.
/// </summary>
public static class GameSessionConfig
{
    public const string DefaultPlayerName = "Survivor";
    public const int MaxPlayerNameLength = 20;
    private const string PlayerNamePrefsKey = "ZombieHunter.PlayerName";

    public static string PlayerName { get; private set; } = DefaultPlayerName;
    public static ZombieGameMode SelectedMode { get; private set; } = ZombieGameMode.SinglePlayer;
    public static bool IsModeInitialized { get; private set; }
    public static bool IsMultiplayerAvailable => false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        PlayerName = LoadSavedPlayerName();
        SelectedMode = ZombieGameMode.SinglePlayer;
        IsModeInitialized = false;
    }

    /// <summary>Returns the previously saved survivor name or the default callsign.</summary>
    public static string LoadSavedPlayerName()
    {
        string saved = PlayerPrefs.GetString(PlayerNamePrefsKey, DefaultPlayerName);
        return SanitizePlayerName(saved);
    }

    /// <summary>Saves the chosen survivor callsign and game mode for launch.</summary>
    public static void Configure(string playerName, ZombieGameMode requestedMode)
    {
        PlayerName = SanitizePlayerName(playerName);
        SelectedMode = IsModeSelectable(requestedMode) ? requestedMode : ZombieGameMode.SinglePlayer;
        IsModeInitialized = false;

        PlayerPrefs.SetString(PlayerNamePrefsKey, PlayerName);
        PlayerPrefs.Save();
    }

    /// <summary>Returns true if the requested mode can currently be launched.</summary>
    public static bool IsModeSelectable(ZombieGameMode mode)
    {
        return mode == ZombieGameMode.SinglePlayer || (mode == ZombieGameMode.Multiplayer && IsMultiplayerAvailable);
    }

    /// <summary>Initializes the selected game mode during Page 3 launch.</summary>
    public static void InitializeSelectedMode()
    {
        if (string.IsNullOrWhiteSpace(PlayerName))
        {
            PlayerName = LoadSavedPlayerName();
        }

        if (!IsModeSelectable(SelectedMode))
        {
            SelectedMode = ZombieGameMode.SinglePlayer;
        }

        IsModeInitialized = true;
    }

    /// <summary>Returns a human-readable label for the active game mode.</summary>
    public static string GetModeDisplayName(ZombieGameMode mode)
    {
        return mode switch
        {
            ZombieGameMode.Multiplayer => "MULTIPLAYER",
            _ => "SINGLE PLAYER",
        };
    }

    /// <summary>Sanitizes player callsign input while preserving readable survivor names.</summary>
    public static string SanitizePlayerName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return DefaultPlayerName;
        }

        string trimmed = rawName.Trim();
        if (trimmed.Length > MaxPlayerNameLength)
        {
            trimmed = trimmed.Substring(0, MaxPlayerNameLength).TrimEnd();
        }

        return string.IsNullOrEmpty(trimmed) ? DefaultPlayerName : trimmed;
    }
}
