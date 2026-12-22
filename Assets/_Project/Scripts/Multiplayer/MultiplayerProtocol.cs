using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Binary packet types for real-time UDP multiplayer and LAN room discovery.
/// </summary>
public enum MultiplayerPacketType : byte
{
    DiscoveryBeacon = 1,
    JoinRequest = 2,
    JoinAccepted = 3,
    JoinRejected = 4,
    Heartbeat = 5,
    Leave = 6,
    PlayerState = 7,
    PlayerShot = 8,
    PlayerMelee = 9,
    PlayerJoined = 10,
    PlayerLeft = 11,
    PlayerInteract = 12,
    PlayerAction = 13,
}

/// <summary>
/// Lightweight snapshot of a room broadcast over LAN/localhost discovery.
/// </summary>
public struct DiscoveredRoomInfo
{
    public string RoomCode;
    public bool IsGlobal;
    public string HostName;
    public string HostAddress;
    public int GamePort;
    public int PlayerCount;
    public int MaxPlayers;
    public float LastSeenTime;
}

/// <summary>
/// Synchronized real-time player state sent at 20 Hz.
/// </summary>
public struct NetworkPlayerState
{
    public int PlayerId;
    public Vector3 Position;
    public float Yaw;
    public float Pitch;
    public float Speed;
    public float MoveX;
    public float MoveZ;
    public bool IsGrounded;
    public byte Stance;
    public bool IsSprinting;
    public float Health;
    public float MaxHealth;
    public bool IsDead;
    public string EquippedWeapon;
}

/// <summary>
/// Synchronized weapon fire event.
/// </summary>
public struct NetworkShotEvent
{
    public int PlayerId;
    public Vector3 MuzzlePos;
    public Vector3 AimDirection;
    public string WeaponName;
    public float Damage;
    public byte Pellets;
    public float SpreadDegrees;
}

/// <summary>
/// Minimal binary packet encoder/decoder with magic header validation.
/// Zero external package dependencies.
/// </summary>
public static class MultiplayerProtocol
{
    public const byte Magic0 = (byte)'Z';
    public const byte Magic1 = (byte)'H';
    public const byte ProtocolVersion = 1;
    public const int DiscoveryPort = 47777;
    public const int DefaultGamePort = 47778;

    public static bool TryReadHeader(byte[] data, int length, out MultiplayerPacketType type, out BinaryReader reader)
    {
        type = default;
        reader = null;

        if (data == null || length < 4)
        {
            return false;
        }
        if (data[0] != Magic0 || data[1] != Magic1 || data[2] != ProtocolVersion)
        {
            return false;
        }

        type = (MultiplayerPacketType)data[3];
        MemoryStream ms = new MemoryStream(data, 4, length - 4, writable: false);
        reader = new BinaryReader(ms);
        return true;
    }

    private static byte[] BuildPacket(MultiplayerPacketType type, Action<BinaryWriter> writePayload)
    {
        using MemoryStream ms = new MemoryStream(128);
        using BinaryWriter writer = new BinaryWriter(ms);
        writer.Write(Magic0);
        writer.Write(Magic1);
        writer.Write(ProtocolVersion);
        writer.Write((byte)type);
        writePayload?.Invoke(writer);
        writer.Flush();
        return ms.ToArray();
    }

    public static byte[] WriteDiscoveryBeacon(string roomCode, bool isGlobal, string hostName, int gamePort, int playerCount, int maxPlayers)
    {
        return BuildPacket(MultiplayerPacketType.DiscoveryBeacon, w =>
        {
            w.Write(roomCode ?? string.Empty);
            w.Write(isGlobal);
            w.Write(hostName ?? GameSessionConfig.DefaultPlayerName);
            w.Write(gamePort);
            w.Write((byte)Mathf.Clamp(playerCount, 0, 255));
            w.Write((byte)Mathf.Clamp(maxPlayers, 1, 255));
        });
    }

    public static void ReadDiscoveryBeacon(BinaryReader r, out DiscoveredRoomInfo info)
    {
        info = new DiscoveredRoomInfo
        {
            RoomCode = r.ReadString(),
            IsGlobal = r.ReadBoolean(),
            HostName = r.ReadString(),
            GamePort = r.ReadInt32(),
            PlayerCount = r.ReadByte(),
            MaxPlayers = r.ReadByte(),
            LastSeenTime = Time.unscaledTime,
        };
    }

    public static byte[] WriteJoinRequest(string playerName, string roomCode, bool wantsGlobal)
    {
        return BuildPacket(MultiplayerPacketType.JoinRequest, w =>
        {
            w.Write(playerName ?? GameSessionConfig.DefaultPlayerName);
            w.Write(roomCode ?? string.Empty);
            w.Write(wantsGlobal);
        });
    }

    public static void ReadJoinRequest(BinaryReader r, out string playerName, out string roomCode, out bool wantsGlobal)
    {
        playerName = r.ReadString();
        roomCode = r.ReadString();
        wantsGlobal = r.ReadBoolean();
    }

    public static byte[] WriteJoinAccepted(int assignedPlayerId, string roomCode, bool isGlobal, (int id, string name)[] existingPlayers)
    {
        return BuildPacket(MultiplayerPacketType.JoinAccepted, w =>
        {
            w.Write(assignedPlayerId);
            w.Write(roomCode ?? string.Empty);
            w.Write(isGlobal);
            int count = existingPlayers != null ? existingPlayers.Length : 0;
            w.Write((byte)Mathf.Clamp(count, 0, 255));
            for (int i = 0; i < count; i++)
            {
                w.Write(existingPlayers[i].id);
                w.Write(existingPlayers[i].name ?? GameSessionConfig.DefaultPlayerName);
            }
        });
    }

    public static void ReadJoinAccepted(BinaryReader r, out int assignedPlayerId, out string roomCode, out bool isGlobal, out (int id, string name)[] existingPlayers)
    {
        assignedPlayerId = r.ReadInt32();
        roomCode = r.ReadString();
        isGlobal = r.ReadBoolean();
        int count = r.ReadByte();
        existingPlayers = new (int, string)[count];
        for (int i = 0; i < count; i++)
        {
            existingPlayers[i] = (r.ReadInt32(), r.ReadString());
        }
    }

    public static byte[] WriteJoinRejected(string reason)
    {
        return BuildPacket(MultiplayerPacketType.JoinRejected, w =>
        {
            w.Write(reason ?? "Unable to join room.");
        });
    }

    public static byte[] WriteHeartbeat(int playerId)
    {
        return BuildPacket(MultiplayerPacketType.Heartbeat, w => w.Write(playerId));
    }

    public static byte[] WriteLeave(int playerId)
    {
        return BuildPacket(MultiplayerPacketType.Leave, w => w.Write(playerId));
    }

    public static byte[] WritePlayerJoined(int playerId, string playerName)
    {
        return BuildPacket(MultiplayerPacketType.PlayerJoined, w =>
        {
            w.Write(playerId);
            w.Write(playerName ?? GameSessionConfig.DefaultPlayerName);
        });
    }

    public static byte[] WritePlayerLeft(int playerId)
    {
        return BuildPacket(MultiplayerPacketType.PlayerLeft, w => w.Write(playerId));
    }

    public static byte[] WritePlayerState(in NetworkPlayerState s)
    {
        NetworkPlayerState state = s;
        return BuildPacket(MultiplayerPacketType.PlayerState, w =>
        {
            w.Write(state.PlayerId);
            w.Write(state.Position.x);
            w.Write(state.Position.y);
            w.Write(state.Position.z);
            w.Write(state.Yaw);
            w.Write(state.Pitch);
            w.Write(state.Speed);
            w.Write(state.MoveX);
            w.Write(state.MoveZ);
            w.Write(state.IsGrounded);
            w.Write(state.Stance);
            w.Write(state.IsSprinting);
            w.Write(state.Health);
            w.Write(state.MaxHealth);
            w.Write(state.IsDead);
            w.Write(state.EquippedWeapon ?? string.Empty);
        });
    }

    public static void ReadPlayerState(BinaryReader r, out NetworkPlayerState s)
    {
        s = new NetworkPlayerState
        {
            PlayerId = r.ReadInt32(),
            Position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
            Yaw = r.ReadSingle(),
            Pitch = r.ReadSingle(),
            Speed = r.ReadSingle(),
            MoveX = r.ReadSingle(),
            MoveZ = r.ReadSingle(),
            IsGrounded = r.ReadBoolean(),
            Stance = r.ReadByte(),
            IsSprinting = r.ReadBoolean(),
            Health = r.ReadSingle(),
            MaxHealth = r.ReadSingle(),
            IsDead = r.ReadBoolean(),
            EquippedWeapon = r.ReadString(),
        };
    }

    public static byte[] WritePlayerShot(in NetworkShotEvent e)
    {
        NetworkShotEvent evt = e;
        return BuildPacket(MultiplayerPacketType.PlayerShot, w =>
        {
            w.Write(evt.PlayerId);
            w.Write(evt.MuzzlePos.x);
            w.Write(evt.MuzzlePos.y);
            w.Write(evt.MuzzlePos.z);
            w.Write(evt.AimDirection.x);
            w.Write(evt.AimDirection.y);
            w.Write(evt.AimDirection.z);
            w.Write(evt.WeaponName ?? string.Empty);
            w.Write(evt.Damage);
            w.Write(evt.Pellets);
            w.Write(evt.SpreadDegrees);
        });
    }

    public static void ReadPlayerShot(BinaryReader r, out NetworkShotEvent e)
    {
        e = new NetworkShotEvent
        {
            PlayerId = r.ReadInt32(),
            MuzzlePos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
            AimDirection = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
            WeaponName = r.ReadString(),
            Damage = r.ReadSingle(),
            Pellets = r.ReadByte(),
            SpreadDegrees = r.ReadSingle(),
        };
    }

    public static byte[] WritePlayerMelee(int playerId, bool isHeavy)
    {
        return BuildPacket(MultiplayerPacketType.PlayerMelee, w =>
        {
            w.Write(playerId);
            w.Write(isHeavy);
        });
    }

    public static byte[] WritePlayerInteract(int playerId, string itemId, Vector3 worldPos)
    {
        Vector3 p = worldPos;
        string id = itemId ?? string.Empty;
        return BuildPacket(MultiplayerPacketType.PlayerInteract, w =>
        {
            w.Write(playerId);
            w.Write(id);
            w.Write(p.x);
            w.Write(p.y);
            w.Write(p.z);
        });
    }

    public static void ReadPlayerInteract(BinaryReader r, out int playerId, out string itemId, out Vector3 worldPos)
    {
        playerId = r.ReadInt32();
        itemId = r.ReadString();
        worldPos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }

    public static byte[] WritePlayerAction(int playerId, byte actionCode)
    {
        return BuildPacket(MultiplayerPacketType.PlayerAction, w =>
        {
            w.Write(playerId);
            w.Write(actionCode);
        });
    }
}
