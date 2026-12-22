using System;
using UnityEngine;

/// <summary>
/// Supported game modes for Zombie Hunter.
/// </summary>
public enum ZombieGameMode
{
    SinglePlayer = 0,
    Multiplayer = 1,
}

/// <summary>
/// Multiplayer room entry option chosen after selecting Multiplayer Mode.
/// </summary>
public enum MultiplayerJoinType
{
    None = 0,
    CreateRoom = 1,
    JoinRoom = 2,
    Global = 3,
}

/// <summary>
/// Holds the survivor callsign, selected game mode, and multiplayer room options
/// across scene transitions into gameplay without altering single-player mechanics.
/// </summary>
public static class GameSessionConfig
{
    public const string DefaultPlayerName = "Survivor";
    public const int MaxPlayerNameLength = 20;
    public const int RoomCodeLength = 6;
    public const int DefaultMaxRoomPlayers = 8;
    private const string PlayerNamePrefsKey = "ZombieHunter.PlayerName";
    private const string RoomCodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string PlayerName { get; private set; } = DefaultPlayerName;
    public static ZombieGameMode SelectedMode { get; private set; } = ZombieGameMode.SinglePlayer;
    public static MultiplayerJoinType SelectedJoinType { get; private set; } = MultiplayerJoinType.None;
    public static string RoomCode { get; private set; } = string.Empty;
    public static bool IsModeInitialized { get; private set; }
    public static bool IsMultiplayerAvailable => true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        PlayerName = LoadSavedPlayerName();
        SelectedMode = ZombieGameMode.SinglePlayer;
        SelectedJoinType = MultiplayerJoinType.None;
        RoomCode = string.Empty;
        IsModeInitialized = false;
    }

    /// <summary>Returns the previously saved survivor name or the default callsign.</summary>
    public static string LoadSavedPlayerName()
    {
        string saved = PlayerPrefs.GetString(PlayerNamePrefsKey, DefaultPlayerName);
        return SanitizePlayerName(saved);
    }

    /// <summary>Generates a unique uppercase 6-character room code (no ambiguous 0/O/1/I).</summary>
    public static string GenerateRoomCode()
    {
        char[] chars = new char[RoomCodeLength];
        for (int i = 0; i < RoomCodeLength; i++)
        {
            chars[i] = RoomCodeChars[UnityEngine.Random.Range(0, RoomCodeChars.Length)];
        }
        return new string(chars);
    }

    /// <summary>Normalizes a user-entered room code (uppercase, trimmed).</summary>
    public static string SanitizeRoomCode(string rawCode)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return string.Empty;
        }
        return rawCode.Trim().ToUpperInvariant();
    }

    /// <summary>Saves the chosen survivor callsign and game mode for launch.</summary>
    public static void Configure(string playerName, ZombieGameMode requestedMode)
    {
        PlayerName = SanitizePlayerName(playerName);
        SelectedMode = IsModeSelectable(requestedMode) ? requestedMode : ZombieGameMode.SinglePlayer;
        if (SelectedMode != ZombieGameMode.Multiplayer)
        {
            SelectedJoinType = MultiplayerJoinType.None;
            RoomCode = string.Empty;
        }
        IsModeInitialized = false;

        PlayerPrefs.SetString(PlayerNamePrefsKey, PlayerName);
        PlayerPrefs.Save();
    }

    /// <summary>Saves survivor callsign and multiplayer room configuration for launch.</summary>
    public static void ConfigureMultiplayer(string playerName, MultiplayerJoinType joinType, string roomCode)
    {
        PlayerName = SanitizePlayerName(playerName);
        SelectedMode = ZombieGameMode.Multiplayer;
        SelectedJoinType = joinType;
        RoomCode = SanitizeRoomCode(roomCode);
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
            ZombieGameMode.Multiplayer => SelectedJoinType == MultiplayerJoinType.Global ? "GLOBAL MULTIPLAYER" : "MULTIPLAYER",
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
