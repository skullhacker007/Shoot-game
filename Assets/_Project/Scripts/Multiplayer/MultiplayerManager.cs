using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using Conquerror.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Zero-dependency real-time UDP multiplayer manager supporting:
/// - Create Room (generates unique 6-character room code, broadcasts on LAN/localhost)
/// - Join Room (by room code discovery or direct IP/IP:PORT)
/// - Global (auto-joins any open public room without restrictions, or hosts one if none exist)
/// - Live Synchronization (20 Hz position, rotation, animation, stance, health, weapons, shots, melee)
/// </summary>
public class MultiplayerManager : MonoBehaviour
{
    private const float StateSendInterval = 0.05f;      // 20 Hz
    private const float BeaconSendInterval = 0.75f;
    private const float HeartbeatSendInterval = 1.5f;
    private const float ClientTimeoutSeconds = 8.0f;
    private const float JoinDiscoveryTimeoutSeconds = 5.0f;
    private const float GlobalSearchTimeoutSeconds = 1.6f;

    public static MultiplayerManager Instance { get; private set; }

    public bool IsConnected { get; private set; }
    public bool IsHost { get; private set; }
    public bool IsConnecting { get; private set; }
    public bool IsGlobalRoom { get; private set; }
    public string CurrentRoomCode { get; private set; } = string.Empty;
    public string StatusMessage { get; private set; } = string.Empty;
    public int LocalPlayerId { get; private set; }
    public int PlayerCount => (IsConnected ? 1 : 0) + remotePlayers.Count;

    public event Action OnStateChanged;
    public event Action<string> OnStatusChanged;
    public event Action OnPlayersChanged;

    private struct IncomingPacket
    {
        public byte[] Data;
        public IPEndPoint Sender;
        public bool FromDiscovery;
    }

    private sealed class ConnectedClient
    {
        public int PlayerId;
        public string Name;
        public IPEndPoint EndPoint;
        public float LastSeenTime;
    }

    private sealed class RemoteEntry
    {
        public int PlayerId;
        public string Name;
        public RemotePlayerAvatar Avatar;
        public NetworkPlayerState? PendingState;
    }

    private UdpClient gameSocket;
    private UdpClient discoverySocket;
    private int localGamePort;

    private readonly ConcurrentQueue<IncomingPacket> incomingQueue = new ConcurrentQueue<IncomingPacket>();
    private readonly Dictionary<int, ConnectedClient> hostClientsById = new Dictionary<int, ConnectedClient>();
    private readonly Dictionary<string, ConnectedClient> hostClientsByAddr = new Dictionary<string, ConnectedClient>();
    private readonly Dictionary<int, RemoteEntry> remotePlayers = new Dictionary<int, RemoteEntry>();
    private readonly Dictionary<string, DiscoveredRoomInfo> discoveredRooms = new Dictionary<string, DiscoveredRoomInfo>();

    private IPEndPoint hostEndPoint;
    private int nextAssignedPlayerId = 2;

    private float stateSendTimer;
    private float beaconSendTimer;
    private float heartbeatTimer;
    private float lastHostHeardTime;

    private Coroutine connectCoroutine;
    private bool socketsActive;

    private GameObject localPlayerObj;
    private HumanController localController;
    private PlayerWeapons localWeapons;
    private Health localHealth;
    private Interactor localInteractor;
    private GameObject cachedPlayerPrefab;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    public static MultiplayerManager EnsureInstance()
    {
        if (Instance != null)
        {
            return Instance;
        }

        GameObject go = new GameObject("MultiplayerManager");
        Instance = go.AddComponent<MultiplayerManager>();
        DontDestroyOnLoad(go);
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        Disconnect(notifyRemote: true);
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>Creates a private room with a unique 6-character code and starts hosting.</summary>
    public string CreateRoom(string playerName, bool isGlobal = false)
    {
        Disconnect(notifyRemote: false);

        string code = isGlobal ? "GLOBAL" : GameSessionConfig.GenerateRoomCode();
        GameSessionConfig.ConfigureMultiplayer(playerName, isGlobal ? MultiplayerJoinType.Global : MultiplayerJoinType.CreateRoom, code);

        if (!OpenSockets(isHost: true))
        {
            SetStatus("Failed to open network socket.");
            return string.Empty;
        }

        IsHost = true;
        IsConnected = true;
        IsConnecting = false;
        IsGlobalRoom = isGlobal;
        CurrentRoomCode = code;
        LocalPlayerId = 1;
        nextAssignedPlayerId = 2;
        beaconSendTimer = 0f;

        SetStatus(isGlobal ? "Hosting Global Room" : $"Room Ready • Code: {code}");
        OnStateChanged?.Invoke();
        OnPlayersChanged?.Invoke();
        return code;
    }

    /// <summary>Joins a room by 6-character code (LAN/localhost discovery) or direct IP/IP:PORT.</summary>
    public void JoinRoom(string playerName, string codeOrAddress, Action<bool, string> onComplete = null)
    {
        Disconnect(notifyRemote: false);

        string trimmed = GameSessionConfig.SanitizeRoomCode(codeOrAddress);
        if (string.IsNullOrEmpty(trimmed))
        {
            onComplete?.Invoke(false, "Enter a room code to join.");
            return;
        }

        GameSessionConfig.ConfigureMultiplayer(playerName, MultiplayerJoinType.JoinRoom, trimmed);
        if (!OpenSockets(isHost: false))
        {
            string msg = "Failed to open network socket.";
            SetStatus(msg);
            onComplete?.Invoke(false, msg);
            return;
        }

        IsConnecting = true;
        SetStatus($"Searching for room {trimmed}...");
        connectCoroutine = StartCoroutine(JoinRoomRoutine(playerName, trimmed, wantsGlobal: false, onComplete));
    }

    /// <summary>Joins any open Global room with no restrictions, or auto-hosts one if none exist.</summary>
    public void JoinGlobal(string playerName, Action<bool, string> onComplete = null)
    {
        Disconnect(notifyRemote: false);

        GameSessionConfig.ConfigureMultiplayer(playerName, MultiplayerJoinType.Global, "GLOBAL");
        if (!OpenSockets(isHost: false))
        {
            string msg = "Failed to open network socket.";
            SetStatus(msg);
            onComplete?.Invoke(false, msg);
            return;
        }

        IsConnecting = true;
        SetStatus("Joining Global session...");
        connectCoroutine = StartCoroutine(JoinGlobalRoutine(playerName, onComplete));
    }

    /// <summary>Leaves the current room, closes sockets, and cleans up remote avatars.</summary>
    public void Disconnect(bool notifyRemote = true)
    {
        if (connectCoroutine != null)
        {
            StopCoroutine(connectCoroutine);
            connectCoroutine = null;
        }

        if (notifyRemote && IsConnected)
        {
            byte[] leave = MultiplayerProtocol.WriteLeave(LocalPlayerId);
            if (IsHost)
            {
                BroadcastToClients(leave);
            }
            else if (hostEndPoint != null)
            {
                SendRaw(leave, hostEndPoint);
            }
        }

        UnbindLocalPlayer();
        socketsActive = false;

        try { gameSocket?.Close(); } catch { }
        try { discoverySocket?.Close(); } catch { }
        gameSocket = null;
        discoverySocket = null;

        foreach (var kvp in remotePlayers)
        {
            if (kvp.Value.Avatar != null)
            {
                Destroy(kvp.Value.Avatar.gameObject);
            }
        }
        remotePlayers.Clear();
        hostClientsById.Clear();
        hostClientsByAddr.Clear();
        discoveredRooms.Clear();
        while (incomingQueue.TryDequeue(out _)) { }

        IsConnected = false;
        IsHost = false;
        IsConnecting = false;
        IsGlobalRoom = false;
        CurrentRoomCode = string.Empty;
        LocalPlayerId = 0;
        hostEndPoint = null;

        OnStateChanged?.Invoke();
        OnPlayersChanged?.Invoke();
    }

    /// <summary>Binds the local spawned survivor so movement, weapon fire, and melee are synchronized.</summary>
    public void BindLocalPlayer(GameObject playerObj)
    {
        if (playerObj == null || localPlayerObj == playerObj)
        {
            return;
        }

        UnbindLocalPlayer();

        localPlayerObj = playerObj;
        localController = playerObj.GetComponent<HumanController>();
        localWeapons = playerObj.GetComponent<PlayerWeapons>();
        localHealth = playerObj.GetComponent<Health>();
        localInteractor = playerObj.GetComponent<Interactor>();

        if (localWeapons != null)
        {
            localWeapons.ShotFired += OnLocalShotFired;
            localWeapons.MeleeSwung += OnLocalMeleeSwung;
        }
        if (localInteractor != null)
        {
            localInteractor.ItemPickedUp += OnLocalItemPickedUp;
        }

        // Spawn avatars for any players who joined while we were loading.
        foreach (var kvp in remotePlayers)
        {
            EnsureAvatarSpawned(kvp.Value);
        }
    }

    private void UnbindLocalPlayer()
    {
        if (localWeapons != null)
        {
            localWeapons.ShotFired -= OnLocalShotFired;
            localWeapons.MeleeSwung -= OnLocalMeleeSwung;
        }
        if (localInteractor != null)
        {
            localInteractor.ItemPickedUp -= OnLocalItemPickedUp;
        }
        localPlayerObj = null;
        localController = null;
        localWeapons = null;
        localHealth = null;
        localInteractor = null;
    }

    private bool OpenSockets(bool isHost)
    {
        try
        {
            gameSocket = new UdpClient(0);
            gameSocket.Client.Blocking = false;
            localGamePort = ((IPEndPoint)gameSocket.Client.LocalEndPoint).Port;

            discoverySocket = new UdpClient();
            discoverySocket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            discoverySocket.EnableBroadcast = true;
            discoverySocket.Client.Bind(new IPEndPoint(IPAddress.Any, MultiplayerProtocol.DiscoveryPort));

            socketsActive = true;
            BeginReceive(gameSocket, isDiscovery: false);
            BeginReceive(discoverySocket, isDiscovery: true);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"MultiplayerManager: socket setup error: {ex.Message}");
            try { gameSocket?.Close(); } catch { }
            try { discoverySocket?.Close(); } catch { }
            gameSocket = null;
            discoverySocket = null;
            socketsActive = false;
            return false;
        }
    }

    private void BeginReceive(UdpClient client, bool isDiscovery)
    {
        if (client == null || !socketsActive) return;

        try
        {
            client.BeginReceive(ar =>
            {
                if (!socketsActive || client == null) return;
                try
                {
                    IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = client.EndReceive(ar, ref sender);
                    if (data != null && data.Length > 0)
                    {
                        incomingQueue.Enqueue(new IncomingPacket
                        {
                            Data = data,
                            Sender = sender,
                            FromDiscovery = isDiscovery,
                        });
                    }
                }
                catch { }
                finally
                {
                    if (socketsActive)
                    {
                        BeginReceive(client, isDiscovery);
                    }
                }
            }, null);
        }
        catch { }
    }

    private IEnumerator JoinRoomRoutine(string playerName, string codeOrAddress, bool wantsGlobal, Action<bool, string> onComplete)
    {
        // Support direct IP or IP:PORT fallback (e.g. 192.168.1.5:47778)
        if (TryParseDirectEndpoint(codeOrAddress, out IPEndPoint directEp))
        {
            hostEndPoint = directEp;
            byte[] req = MultiplayerProtocol.WriteJoinRequest(playerName, codeOrAddress, wantsGlobal);
            SendRaw(req, hostEndPoint);
        }

        float elapsed = 0f;
        float resendTimer = 0f;
        while (elapsed < JoinDiscoveryTimeoutSeconds && IsConnecting && !IsConnected)
        {
            elapsed += Time.unscaledDeltaTime;
            resendTimer -= Time.unscaledDeltaTime;

            if (hostEndPoint == null)
            {
                foreach (var kvp in discoveredRooms)
                {
                    DiscoveredRoomInfo r = kvp.Value;
                    if (string.Equals(r.RoomCode, codeOrAddress, StringComparison.OrdinalIgnoreCase))
                    {
                        if (IPAddress.TryParse(r.HostAddress, out IPAddress ip))
                        {
                            hostEndPoint = new IPEndPoint(ip, r.GamePort);
                            resendTimer = 0f;
                            break;
                        }
                    }
                }
            }

            if (hostEndPoint != null && resendTimer <= 0f)
            {
                resendTimer = 0.75f;
                byte[] req = MultiplayerProtocol.WriteJoinRequest(playerName, codeOrAddress, wantsGlobal);
                SendRaw(req, hostEndPoint);
            }

            yield return null;
        }

        connectCoroutine = null;
        if (IsConnected)
        {
            onComplete?.Invoke(true, $"Joined room {CurrentRoomCode}");
        }
        else
        {
            Disconnect(notifyRemote: false);
            string msg = $"Room '{codeOrAddress}' not found on network.";
            SetStatus(msg);
            onComplete?.Invoke(false, msg);
        }
    }

    private IEnumerator JoinGlobalRoutine(string playerName, Action<bool, string> onComplete)
    {
        float elapsed = 0f;
        float resendTimer = 0f;
        while (elapsed < GlobalSearchTimeoutSeconds && IsConnecting && !IsConnected)
        {
            elapsed += Time.unscaledDeltaTime;
            resendTimer -= Time.unscaledDeltaTime;

            if (hostEndPoint == null)
            {
                foreach (var kvp in discoveredRooms)
                {
                    DiscoveredRoomInfo r = kvp.Value;
                    if (r.IsGlobal && r.PlayerCount < r.MaxPlayers)
                    {
                        if (IPAddress.TryParse(r.HostAddress, out IPAddress ip))
                        {
                            hostEndPoint = new IPEndPoint(ip, r.GamePort);
                            resendTimer = 0f;
                            break;
                        }
                    }
                }
            }

            if (hostEndPoint != null && resendTimer <= 0f)
            {
                resendTimer = 0.5f;
                byte[] req = MultiplayerProtocol.WriteJoinRequest(playerName, "GLOBAL", wantsGlobal: true);
                SendRaw(req, hostEndPoint);
            }

            yield return null;
        }

        connectCoroutine = null;
        if (IsConnected)
        {
            onComplete?.Invoke(true, "Joined Global Room");
            yield break;
        }

        // No open Global room found — auto-host one with zero restrictions!
        string code = CreateRoom(playerName, isGlobal: true);
        if (!string.IsNullOrEmpty(code))
        {
            onComplete?.Invoke(true, "Global Room created");
        }
        else
        {
            onComplete?.Invoke(false, "Unable to start Global Room");
        }
    }

    private void Update()
    {
        DrainIncomingPackets();

        if (!IsConnected)
        {
            return;
        }

        // Auto-bind local player once spawned in SampleScene.
        if (localPlayerObj == null && CharacterSpawner.SpawnedCharacter != null)
        {
            BindLocalPlayer(CharacterSpawner.SpawnedCharacter);
        }

        float dt = Time.unscaledDeltaTime;

        if (IsHost)
        {
            beaconSendTimer -= dt;
            if (beaconSendTimer <= 0f)
            {
                beaconSendTimer = BeaconSendInterval;
                SendDiscoveryBeacon();
            }

            CheckClientTimeouts();
        }
        else
        {
            heartbeatTimer -= dt;
            if (heartbeatTimer <= 0f && hostEndPoint != null)
            {
                heartbeatTimer = HeartbeatSendInterval;
                SendRaw(MultiplayerProtocol.WriteHeartbeat(LocalPlayerId), hostEndPoint);
            }

            if (Time.unscaledTime - lastHostHeardTime > ClientTimeoutSeconds)
            {
                SetStatus("Disconnected from host.");
                Disconnect(notifyRemote: false);
                return;
            }
        }

        stateSendTimer -= dt;
        if (stateSendTimer <= 0f && localPlayerObj != null)
        {
            stateSendTimer = StateSendInterval;
            SendLocalState();
        }
    }



    private void DrainIncomingPackets()
    {
        while (incomingQueue.TryDequeue(out IncomingPacket pkt))
        {
            if (!MultiplayerProtocol.TryReadHeader(pkt.Data, pkt.Data.Length, out MultiplayerPacketType type, out BinaryReader reader))
            {
                continue;
            }

            using (reader)
            {
                try
                {
                    ProcessPacket(type, reader, pkt.Sender);
                }
                catch { }
            }
        }
    }

    private void ProcessPacket(MultiplayerPacketType type, BinaryReader r, IPEndPoint sender)
    {
        switch (type)
        {
            case MultiplayerPacketType.DiscoveryBeacon:
            {
                MultiplayerProtocol.ReadDiscoveryBeacon(r, out DiscoveredRoomInfo info);
                info.HostAddress = sender.Address.ToString();
                string key = $"{info.HostAddress}:{info.GamePort}";
                // Ignore our own beacon
                if (IsHost && info.GamePort == localGamePort) return;
                discoveredRooms[key] = info;
                break;
            }
            case MultiplayerPacketType.JoinRequest:
            {
                if (!IsHost) return;
                MultiplayerProtocol.ReadJoinRequest(r, out string playerName, out string requestedCode, out bool wantsGlobal);
                HandleJoinRequest(sender, playerName, requestedCode, wantsGlobal);
                break;
            }
            case MultiplayerPacketType.JoinAccepted:
            {
                if (IsHost || IsConnected) return;
                MultiplayerProtocol.ReadJoinAccepted(r, out int assignedId, out string roomCode, out bool isGlobal, out var existing);
                LocalPlayerId = assignedId;
                CurrentRoomCode = roomCode;
                IsGlobalRoom = isGlobal;
                IsConnected = true;
                IsConnecting = false;
                lastHostHeardTime = Time.unscaledTime;

                for (int i = 0; i < existing.Length; i++)
                {
                    if (existing[i].id != LocalPlayerId)
                    {
                        AddRemotePlayer(existing[i].id, existing[i].name);
                    }
                }

                SetStatus(isGlobal ? "Connected to Global Room" : $"Connected • Room: {roomCode}");
                OnStateChanged?.Invoke();
                OnPlayersChanged?.Invoke();
                break;
            }
            case MultiplayerPacketType.JoinRejected:
            {
                string reason = r.ReadString();
                SetStatus(reason);
                IsConnecting = false;
                break;
            }
            case MultiplayerPacketType.Heartbeat:
            {
                int playerId = r.ReadInt32();
                if (IsHost && hostClientsById.TryGetValue(playerId, out ConnectedClient client))
                {
                    client.LastSeenTime = Time.unscaledTime;
                }
                else if (!IsHost)
                {
                    lastHostHeardTime = Time.unscaledTime;
                }
                break;
            }
            case MultiplayerPacketType.Leave:
            {
                int playerId = r.ReadInt32();
                if (IsHost)
                {
                    RemoveHostClient(playerId);
                }
                else if (playerId == 1)
                {
                    SetStatus("Host closed the room.");
                    Disconnect(notifyRemote: false);
                }
                else
                {
                    RemoveRemotePlayer(playerId);
                }
                break;
            }
            case MultiplayerPacketType.PlayerJoined:
            {
                int id = r.ReadInt32();
                string name = r.ReadString();
                if (id != LocalPlayerId)
                {
                    AddRemotePlayer(id, name);
                }
                break;
            }
            case MultiplayerPacketType.PlayerLeft:
            {
                int id = r.ReadInt32();
                RemoveRemotePlayer(id);
                break;
            }
            case MultiplayerPacketType.PlayerState:
            {
                MultiplayerProtocol.ReadPlayerState(r, out NetworkPlayerState state);
                if (state.PlayerId == LocalPlayerId) return;

                if (IsHost)
                {
                    if (hostClientsById.TryGetValue(state.PlayerId, out ConnectedClient c))
                    {
                        c.LastSeenTime = Time.unscaledTime;
                    }
                    RelayToOthers(MultiplayerProtocol.WritePlayerState(state), state.PlayerId);
                }
                else
                {
                    lastHostHeardTime = Time.unscaledTime;
                }

                ApplyRemoteState(state);
                break;
            }
            case MultiplayerPacketType.PlayerShot:
            {
                MultiplayerProtocol.ReadPlayerShot(r, out NetworkShotEvent shot);
                if (shot.PlayerId == LocalPlayerId) return;

                if (IsHost)
                {
                    RelayToOthers(MultiplayerProtocol.WritePlayerShot(shot), shot.PlayerId);
                }

                if (remotePlayers.TryGetValue(shot.PlayerId, out RemoteEntry entry) && entry.Avatar != null)
                {
                    entry.Avatar.PlayShot(shot);
                }
                break;
            }
            case MultiplayerPacketType.PlayerMelee:
            {
                int id = r.ReadInt32();
                bool isHeavy = r.ReadBoolean();
                if (id == LocalPlayerId) return;

                if (IsHost)
                {
                    RelayToOthers(MultiplayerProtocol.WritePlayerMelee(id, isHeavy), id);
                }

                if (remotePlayers.TryGetValue(id, out RemoteEntry entry) && entry.Avatar != null)
                {
                    entry.Avatar.PlayMelee(isHeavy);
                }
                break;
            }
            case MultiplayerPacketType.PlayerInteract:
            {
                MultiplayerProtocol.ReadPlayerInteract(r, out int id, out string itemId, out Vector3 worldPos);
                if (id == LocalPlayerId) return;

                if (IsHost)
                {
                    RelayToOthers(MultiplayerProtocol.WritePlayerInteract(id, itemId, worldPos), id);
                }

                // Remove matching world pickup locally so all players see consistent world state.
                WorldPickup[] pickups = FindObjectsByType<WorldPickup>(FindObjectsSortMode.None);
                for (int i = 0; i < pickups.Length; i++)
                {
                    if (pickups[i] != null && Vector3.SqrMagnitude(pickups[i].transform.position - worldPos) < 2.25f)
                    {
                        Destroy(pickups[i].gameObject);
                        break;
                    }
                }
                break;
            }
            case MultiplayerPacketType.PlayerAction:
            {
                int id = r.ReadInt32();
                byte actionCode = r.ReadByte();
                if (id == LocalPlayerId) return;

                if (IsHost)
                {
                    RelayToOthers(MultiplayerProtocol.WritePlayerAction(id, actionCode), id);
                }

                if (remotePlayers.TryGetValue(id, out RemoteEntry entry) && entry.Avatar != null)
                {
                    entry.Avatar.PlayAction(actionCode);
                }
                break;
            }
        }
    }

    private void HandleJoinRequest(IPEndPoint sender, string playerName, string requestedCode, bool wantsGlobal)
    {
        bool match = IsGlobalRoom && wantsGlobal
            || string.Equals(CurrentRoomCode, requestedCode, StringComparison.OrdinalIgnoreCase);

        if (!match && !IsGlobalRoom)
        {
            SendRaw(MultiplayerProtocol.WriteJoinRejected("Invalid room code."), sender);
            return;
        }

        if (PlayerCount >= GameSessionConfig.DefaultMaxRoomPlayers)
        {
            SendRaw(MultiplayerProtocol.WriteJoinRejected("Room is full."), sender);
            return;
        }

        string addrKey = sender.ToString();
        if (!hostClientsByAddr.TryGetValue(addrKey, out ConnectedClient client))
        {
            int id = nextAssignedPlayerId++;
            client = new ConnectedClient
            {
                PlayerId = id,
                Name = GameSessionConfig.SanitizePlayerName(playerName),
                EndPoint = sender,
                LastSeenTime = Time.unscaledTime,
            };
            hostClientsById[id] = client;
            hostClientsByAddr[addrKey] = client;

            AddRemotePlayer(id, client.Name);
            RelayToOthers(MultiplayerProtocol.WritePlayerJoined(id, client.Name), id);
            OnPlayersChanged?.Invoke();
        }
        else
        {
            client.LastSeenTime = Time.unscaledTime;
        }

        List<(int, string)> existing = new List<(int, string)> { (LocalPlayerId, GameSessionConfig.PlayerName) };
        foreach (var kvp in hostClientsById)
        {
            if (kvp.Key != client.PlayerId)
            {
                existing.Add((kvp.Key, kvp.Value.Name));
            }
        }

        SendRaw(MultiplayerProtocol.WriteJoinAccepted(client.PlayerId, CurrentRoomCode, IsGlobalRoom, existing.ToArray()), sender);
    }

    private void RemoveHostClient(int playerId)
    {
        if (hostClientsById.TryGetValue(playerId, out ConnectedClient client))
        {
            hostClientsById.Remove(playerId);
            hostClientsByAddr.Remove(client.EndPoint.ToString());
            BroadcastToClients(MultiplayerProtocol.WritePlayerLeft(playerId));
        }
        RemoveRemotePlayer(playerId);
    }

    private void CheckClientTimeouts()
    {
        List<int> timedOut = null;
        float now = Time.unscaledTime;
        foreach (var kvp in hostClientsById)
        {
            if (now - kvp.Value.LastSeenTime > ClientTimeoutSeconds)
            {
                timedOut ??= new List<int>();
                timedOut.Add(kvp.Key);
            }
        }

        if (timedOut != null)
        {
            for (int i = 0; i < timedOut.Count; i++)
            {
                RemoveHostClient(timedOut[i]);
            }
        }
    }

    private void AddRemotePlayer(int playerId, string playerName)
    {
        if (remotePlayers.ContainsKey(playerId))
        {
            return;
        }

        RemoteEntry entry = new RemoteEntry
        {
            PlayerId = playerId,
            Name = GameSessionConfig.SanitizePlayerName(playerName),
        };
        remotePlayers[playerId] = entry;

        if (localPlayerObj != null)
        {
            EnsureAvatarSpawned(entry);
        }

        OnPlayersChanged?.Invoke();
    }

    private void RemoveRemotePlayer(int playerId)
    {
        if (remotePlayers.TryGetValue(playerId, out RemoteEntry entry))
        {
            if (entry.Avatar != null)
            {
                Destroy(entry.Avatar.gameObject);
            }
            remotePlayers.Remove(playerId);
            OnPlayersChanged?.Invoke();
        }
    }

    private void ApplyRemoteState(in NetworkPlayerState state)
    {
        if (!remotePlayers.TryGetValue(state.PlayerId, out RemoteEntry entry))
        {
            entry = new RemoteEntry
            {
                PlayerId = state.PlayerId,
                Name = $"Survivor {state.PlayerId}",
            };
            remotePlayers[state.PlayerId] = entry;
            OnPlayersChanged?.Invoke();
        }

        if (entry.Avatar == null)
        {
            entry.PendingState = state;
            if (localPlayerObj != null)
            {
                EnsureAvatarSpawned(entry);
            }
            return;
        }

        entry.Avatar.ApplyState(state);
    }

    private void EnsureAvatarSpawned(RemoteEntry entry)
    {
        if (entry == null || entry.Avatar != null) return;

        if (cachedPlayerPrefab == null)
        {
            cachedPlayerPrefab = Resources.Load<GameObject>(GameConstants.PlayerPrefabResourcePath)
                ?? Resources.Load<GameObject>(GameConstants.FallbackPlayerPrefabResourcePath);
        }

        if (cachedPlayerPrefab == null) return;

        Vector3 spawnPos = entry.PendingState.HasValue
            ? entry.PendingState.Value.Position
            : (localPlayerObj != null ? localPlayerObj.transform.position + Vector3.right * 2f : Vector3.zero);

        GameObject avatarObj = Instantiate(cachedPlayerPrefab, spawnPos, Quaternion.identity);
        RemotePlayerAvatar avatar = avatarObj.AddComponent<RemotePlayerAvatar>();
        avatar.Initialize(entry.PlayerId, entry.Name);
        entry.Avatar = avatar;

        if (entry.PendingState.HasValue)
        {
            avatar.ApplyState(entry.PendingState.Value);
            entry.PendingState = null;
        }
    }

    private void SendLocalState()
    {
        Animator anim = localController != null ? localController.GetComponent<Animator>() : null;
        NetworkPlayerState state = new NetworkPlayerState
        {
            PlayerId = LocalPlayerId,
            Position = localPlayerObj.transform.position,
            Yaw = localPlayerObj.transform.eulerAngles.y,
            Pitch = Camera.main != null ? Camera.main.transform.eulerAngles.x : 0f,
            Speed = anim != null ? anim.GetFloat("Speed") : 0f,
            MoveX = anim != null ? anim.GetFloat("MoveX") : 0f,
            MoveZ = anim != null ? anim.GetFloat("MoveZ") : 0f,
            IsGrounded = anim == null || anim.GetBool("IsGrounded"),
            Stance = localController != null ? (byte)localController.CurrentStance : (byte)0,
            IsSprinting = localController != null && localController.IsSprinting,
            Health = localHealth != null ? localHealth.CurrentHealth : 100f,
            MaxHealth = localHealth != null ? localHealth.MaxHealth : 100f,
            IsDead = localHealth != null && localHealth.IsDead,
            EquippedWeapon = localWeapons != null ? localWeapons.EquippedName : string.Empty,
        };

        byte[] packet = MultiplayerProtocol.WritePlayerState(state);
        if (IsHost)
        {
            BroadcastToClients(packet);
        }
        else if (hostEndPoint != null)
        {
            SendRaw(packet, hostEndPoint);
        }
    }

    private void OnLocalShotFired(Vector3 muzzlePos, Vector3 aimDir, string weaponName, float damage, int pellets, float spread)
    {
        if (!IsConnected) return;

        NetworkShotEvent evt = new NetworkShotEvent
        {
            PlayerId = LocalPlayerId,
            MuzzlePos = muzzlePos,
            AimDirection = aimDir,
            WeaponName = weaponName,
            Damage = damage,
            Pellets = (byte)Mathf.Clamp(pellets, 1, 255),
            SpreadDegrees = spread,
        };

        byte[] packet = MultiplayerProtocol.WritePlayerShot(evt);
        if (IsHost)
        {
            BroadcastToClients(packet);
        }
        else if (hostEndPoint != null)
        {
            SendRaw(packet, hostEndPoint);
        }
    }

    private void OnLocalMeleeSwung(bool isHeavy)
    {
        if (!IsConnected) return;

        byte[] packet = MultiplayerProtocol.WritePlayerMelee(LocalPlayerId, isHeavy);
        if (IsHost)
        {
            BroadcastToClients(packet);
        }
        else if (hostEndPoint != null)
        {
            SendRaw(packet, hostEndPoint);
        }
    }

    private void OnLocalItemPickedUp(string itemId, Pickup pickup)
    {
        if (!IsConnected || localPlayerObj == null) return;

        Vector3 pos = pickup != null ? pickup.transform.position : localPlayerObj.transform.position;
        byte[] packet = MultiplayerProtocol.WritePlayerInteract(LocalPlayerId, itemId, pos);
        if (IsHost)
        {
            BroadcastToClients(packet);
        }
        else if (hostEndPoint != null)
        {
            SendRaw(packet, hostEndPoint);
        }
    }

    private void SendDiscoveryBeacon()
    {
        byte[] beacon = MultiplayerProtocol.WriteDiscoveryBeacon(
            CurrentRoomCode,
            IsGlobalRoom,
            GameSessionConfig.PlayerName,
            localGamePort,
            PlayerCount,
            GameSessionConfig.DefaultMaxRoomPlayers);

        try
        {
            discoverySocket?.Send(beacon, beacon.Length, new IPEndPoint(IPAddress.Broadcast, MultiplayerProtocol.DiscoveryPort));
        }
        catch { }

        try
        {
            discoverySocket?.Send(beacon, beacon.Length, new IPEndPoint(IPAddress.Loopback, MultiplayerProtocol.DiscoveryPort));
        }
        catch { }
    }

    private void BroadcastToClients(byte[] data)
    {
        foreach (var kvp in hostClientsById)
        {
            SendRaw(data, kvp.Value.EndPoint);
        }
    }

    private void RelayToOthers(byte[] data, int excludePlayerId)
    {
        foreach (var kvp in hostClientsById)
        {
            if (kvp.Key != excludePlayerId)
            {
                SendRaw(data, kvp.Value.EndPoint);
            }
        }
    }

    private void SendRaw(byte[] data, IPEndPoint target)
    {
        if (gameSocket == null || target == null) return;
        try
        {
            gameSocket.Send(data, data.Length, target);
        }
        catch { }
    }

    private void SetStatus(string msg)
    {
        StatusMessage = msg;
        OnStatusChanged?.Invoke(msg);
    }

    private static bool TryParseDirectEndpoint(string input, out IPEndPoint ep)
    {
        ep = null;
        if (string.IsNullOrWhiteSpace(input) || !input.Contains("."))
        {
            return false;
        }

        string hostPart = input;
        int port = MultiplayerProtocol.DefaultGamePort;
        int colon = input.LastIndexOf(':');
        if (colon > 0 && int.TryParse(input.Substring(colon + 1), out int parsedPort))
        {
            hostPart = input.Substring(0, colon);
            port = parsedPort;
        }

        if (IPAddress.TryParse(hostPart, out IPAddress ip))
        {
            ep = new IPEndPoint(ip, port);
            return true;
        }
        return false;
    }
}
