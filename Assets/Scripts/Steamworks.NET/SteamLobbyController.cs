using UnityEngine;
#if UNITY_STANDALONE_WIN
using System.Collections.Generic;
using Mirror;
using Steamworks;

[RequireComponent(typeof(SteamManager), typeof(NetworkManager))]
#endif
public sealed class SteamLobbyController : MonoBehaviour
{
#if UNITY_STANDALONE_WIN
    private const string HostAddressKey = "HostAddress";
    private const string GameKey = "SwapMultiplayerGame";
    private const string GameValue = "SwapMultiplayer";
    private const string VersionKey = "SwapMultiplayerVersion";
    // Increment when the Mirror message format changes.
    private const int NetworkProtocol = 1;
    private const int LobbyCapacity = 4;
    private static readonly string[] OnlineMinigames =
        { "PointCollectionGame", "ColorMatchingGame", "DodgeballGame" };
    private readonly List<string> remainingMinigames = new();
    private readonly Dictionary<NetworkConnectionToClient, int> matchPoints = new();
    private bool returningToLobby;
    public bool IsFinalRound => remainingMinigames.Count == 0;

    private NetworkManager networkManager;
    private CallResult<LobbyCreated_t> lobbyCreated;
    private CallResult<LobbyEnter_t> lobbyEntered;
    private CallResult<LobbyMatchList_t> lobbyListResult;
    private readonly List<DiscoveredLobby> discoveredLobbies = new();
    private CSteamID lobbyId;
    private string joinCode = "";
    private string status = "Host a lobby or enter a lobby ID.";
    private bool steamRequestPending;
    private bool connecting;
    private float connectDeadline;

    public readonly struct DiscoveredLobby
    {
        public readonly CSteamID Id;
        public readonly string Name;
        public readonly int Members;
        public readonly int Capacity;

        public DiscoveredLobby(CSteamID id, string name, int members, int capacity)
        {
            Id = id;
            Name = name;
            Members = members;
            Capacity = capacity;
        }
    }

    private static string LobbyVersion => $"{Application.version}:{NetworkProtocol}";
    public IReadOnlyList<DiscoveredLobby> DiscoveredLobbies => discoveredLobbies;
    public bool IsRefreshing { get; private set; }
    public string BrowserStatus { get; private set; } = "";

    public struct LobbyReadyRequest : NetworkMessage
    {
        public bool Ready;
    }

    public struct LobbyPlayer
    {
        public int ConnectionId;
        public bool Ready;
    }

    public struct LobbyRoster : NetworkMessage
    {
        public int LocalConnectionId;
        public LobbyPlayer[] Players;
    }

    private readonly HashSet<NetworkConnectionToClient> readyPlayers = new();
    private readonly List<LobbyPlayer> rosterBuffer = new(LobbyCapacity);
    private LobbyPlayer[] lastPublishedRoster = System.Array.Empty<LobbyPlayer>();
    private LobbyRoster visibleRoster;

    private void Start()
    {
        networkManager = GetComponent<NetworkManager>();
        if (!SteamManager.Initialized)
        {
            status = "Steam is unavailable. Sign in and restart the game.";
            return;
        }

        lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
        lobbyEntered = CallResult<LobbyEnter_t>.Create(OnLobbyEntered);
        lobbyListResult = CallResult<LobbyMatchList_t>.Create(OnLobbyListReceived);
    }

    private void Update()
    {
        if (returningToLobby && !NetworkServer.isLoadingScene &&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "JoinScene")
        {
            returningToLobby = false;
            SteamMatchmaking.SetLobbyJoinable(lobbyId, true);
        }

        if (connecting)
        {
            if (NetworkClient.isConnected)
            {
                connecting = false;
                status = "Connected to the host through Mirror.";
            }
            else if (!NetworkClient.active || Time.unscaledTime >= connectDeadline)
            {
                LeaveLobby("Joined Steam lobby, but the Mirror connection failed.");
            }
        }
        else if (lobbyId.IsValid() && networkManager.mode == NetworkManagerMode.Offline)
        {
            LeaveLobby("Disconnected from the game.");
        }

        if (lobbyId.IsValid() && networkManager.mode == NetworkManagerMode.Host)
            PublishRosterIfChanged();
    }

    private void Host()
    {
        steamRequestPending = true;
        status = "Creating Steam lobby...";
        lobbyCreated.Set(SteamMatchmaking.CreateLobby(
            ELobbyType.k_ELobbyTypePublic, LobbyCapacity));
    }

    private void OnLobbyCreated(LobbyCreated_t result, bool ioFailure)
    {
        steamRequestPending = false;
        if (ioFailure || result.m_eResult != EResult.k_EResultOK)
        {
            status = $"Steam lobby creation failed ({result.m_eResult}).";
            return;
        }

        lobbyId = new CSteamID(result.m_ulSteamIDLobby);
        if (!SteamMatchmaking.SetLobbyData(lobbyId, HostAddressKey, SteamUser.GetSteamID().ToString()))
        {
            LeaveLobby("Could not publish the host Steam ID.");
            return;
        }

        networkManager.maxConnections = LobbyCapacity;
        NetworkClient.RegisterHandler<LobbyRoster>(ReceiveRoster);
        networkManager.StartHost();
        NetworkServer.RegisterHandler<LobbyReadyRequest>(SetPlayerReady);
        if (!SteamMatchmaking.SetLobbyData(lobbyId, "name", $"{SteamFriends.GetPersonaName()}'s lobby") ||
            !SteamMatchmaking.SetLobbyData(lobbyId, VersionKey, LobbyVersion) ||
            !SteamMatchmaking.SetLobbyData(lobbyId, GameKey, GameValue))
        {
            LeaveLobby("Could not publish the lobby to Steam.");
            return;
        }
        status = "Hosting. Players can browse for your lobby or join by ID.";
    }

    private void Join()
    {
        if (!ulong.TryParse(joinCode.Trim(), out ulong id) || !new CSteamID(id).IsValid())
        {
            status = "Enter the lobby ID copied from the host.";
            return;
        }

        JoinSteamLobby(new CSteamID(id));
    }

    private void JoinSteamLobby(CSteamID id)
    {
        steamRequestPending = true;
        status = "Joining Steam lobby...";
        lobbyEntered.Set(SteamMatchmaking.JoinLobby(id));
    }

    private void OnLobbyEntered(LobbyEnter_t result, bool ioFailure)
    {
        steamRequestPending = false;
        if (ioFailure || result.m_EChatRoomEnterResponse !=
            (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
        {
            status = "Could not join the Steam lobby. It may be full or closed.";
            return;
        }

        lobbyId = new CSteamID(result.m_ulSteamIDLobby);
        string version = SteamMatchmaking.GetLobbyData(lobbyId, VersionKey);
        if (!string.IsNullOrEmpty(version) && version != LobbyVersion)
        {
            LeaveLobby("This lobby uses a different game version.");
            return;
        }
        string hostAddress = SteamMatchmaking.GetLobbyData(lobbyId, HostAddressKey);
        if (string.IsNullOrEmpty(hostAddress))
        {
            LeaveLobby("Joined Steam lobby, but the host address is missing.");
            return;
        }

        status = "Joined Steam lobby. Connecting through Mirror...";
        connecting = true;
        connectDeadline = Time.unscaledTime + 30f;
        networkManager.networkAddress = hostAddress;
        NetworkClient.RegisterHandler<LobbyRoster>(ReceiveRoster);
        networkManager.StartClient();
    }

    private void SetPlayerReady(NetworkConnectionToClient connection, LobbyReadyRequest request)
    {
        if (request.Ready)
            readyPlayers.Add(connection);
        else
            readyPlayers.Remove(connection);
    }

    private void PublishRosterIfChanged()
    {
        readyPlayers.RemoveWhere(connection =>
            !NetworkServer.connections.TryGetValue(connection.connectionId, out var current) ||
            current != connection);

        rosterBuffer.Clear();
        foreach (var connection in NetworkServer.connections.Values)
        {
            if (connection.isAuthenticated)
                rosterBuffer.Add(new LobbyPlayer
                {
                    ConnectionId = connection.connectionId,
                    Ready = readyPlayers.Contains(connection)
                });
        }
        rosterBuffer.Sort((left, right) => left.ConnectionId.CompareTo(right.ConnectionId));

        if (RosterMatchesLastPublished())
            return;

        lastPublishedRoster = rosterBuffer.ToArray();
        foreach (var player in lastPublishedRoster)
        {
            NetworkServer.connections[player.ConnectionId].Send(new LobbyRoster
            {
                LocalConnectionId = player.ConnectionId,
                Players = lastPublishedRoster
            });
        }
    }

    private bool RosterMatchesLastPublished()
    {
        if (lastPublishedRoster.Length != rosterBuffer.Count)
            return false;

        for (int i = 0; i < rosterBuffer.Count; i++)
        {
            if (lastPublishedRoster[i].ConnectionId != rosterBuffer[i].ConnectionId ||
                lastPublishedRoster[i].Ready != rosterBuffer[i].Ready)
                return false;
        }
        return true;
    }

    private void ReceiveRoster(LobbyRoster roster)
    {
        visibleRoster = roster;
    }

    private void LeaveLobby(string message)
    {
        connecting = false;
        visibleRoster = default;
        remainingMinigames.Clear();
        matchPoints.Clear();
        returningToLobby = false;
        lastPublishedRoster = System.Array.Empty<LobbyPlayer>();
        readyPlayers.Clear();
        if (lobbyId.IsValid())
        {
            SteamMatchmaking.LeaveLobby(lobbyId);
            lobbyId = CSteamID.Nil;
        }

        if (networkManager.mode == NetworkManagerMode.Host)
            networkManager.StopHost();
        else if (networkManager.mode == NetworkManagerMode.ClientOnly)
            networkManager.StopClient();

        status = message;
    }

    private void OnDestroy()
    {
        lobbyCreated?.Dispose();
        lobbyEntered?.Dispose();
        lobbyListResult?.Dispose();
    }

    private void OnApplicationQuit()
    {
        if (lobbyId.IsValid() && SteamManager.Initialized)
            SteamMatchmaking.LeaveLobby(lobbyId);
    }

    public string Status => status;
    public string LobbyCode => lobbyId.IsValid() ? lobbyId.ToString() : "";
    public bool CanRequestLobby => lobbyCreated != null && !steamRequestPending;
    public LobbyRoster Roster => NetworkClient.isConnected ? visibleRoster : default;
    public bool IsHost => networkManager != null && networkManager.mode == NetworkManagerMode.Host;
    public bool CanStartFromLobby => IsHost && CanStartGame();

    public void HostFromLobby()
    {
        if (CanRequestLobby && !lobbyId.IsValid())
            Host();
    }

    public void JoinFromLobby(string code)
    {
        if (!CanRequestLobby || lobbyId.IsValid())
            return;
        joinCode = code;
        Join();
    }

    public void JoinDiscoveredLobby(DiscoveredLobby entry)
    {
        if (CanRequestLobby && !lobbyId.IsValid())
            JoinSteamLobby(entry.Id);
    }

    public void RefreshLobbies()
    {
        if (!CanRequestLobby || lobbyId.IsValid() || IsRefreshing)
            return;

        discoveredLobbies.Clear();
        IsRefreshing = true;
        BrowserStatus = "Searching Steam...";
        SteamMatchmaking.AddRequestLobbyListStringFilter(GameKey, GameValue, ELobbyComparison.k_ELobbyComparisonEqual);
        SteamMatchmaking.AddRequestLobbyListStringFilter(VersionKey, LobbyVersion, ELobbyComparison.k_ELobbyComparisonEqual);
        SteamMatchmaking.AddRequestLobbyListFilterSlotsAvailable(1);
        SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
        SteamMatchmaking.AddRequestLobbyListResultCountFilter(30);
        lobbyListResult.Set(SteamMatchmaking.RequestLobbyList());
    }

    private void OnLobbyListReceived(LobbyMatchList_t result, bool ioFailure)
    {
        IsRefreshing = false;
        if (ioFailure)
        {
            BrowserStatus = "Steam search failed. Refresh to try again.";
            return;
        }

        for (int i = 0; i < result.m_nLobbiesMatching; i++)
        {
            CSteamID id = SteamMatchmaking.GetLobbyByIndex(i);
            int members = SteamMatchmaking.GetNumLobbyMembers(id);
            int capacity = SteamMatchmaking.GetLobbyMemberLimit(id);
            if (!id.IsValid() || capacity <= members)
                continue;

            string name = SteamMatchmaking.GetLobbyData(id, "name");
            discoveredLobbies.Add(new DiscoveredLobby(id, string.IsNullOrWhiteSpace(name) ? "Open lobby" : name,
                members, capacity));
        }

        BrowserStatus = discoveredLobbies.Count == 0 ? "No compatible open lobbies found." : "";
    }

    public void SetReadyFromLobby(bool ready)
    {
        if (NetworkClient.isConnected)
            NetworkClient.Send(new LobbyReadyRequest { Ready = ready });
    }

    public void StartFromLobby()
    {
        if (!CanStartFromLobby)
            return;
        SteamMatchmaking.SetLobbyJoinable(lobbyId, false);
        LoadNextMinigame();
    }

    public void LeaveFromLobby() => LeaveLobby("Left the lobby.");

    public void LoadNextMinigame()
    {
        if (networkManager.mode != NetworkManagerMode.Host || NetworkServer.isLoadingScene ||
            NetworkServer.connections.Count < 2)
            return;

        bool startingMatch = remainingMinigames.Count == 0;
        if (startingMatch)
        {
            matchPoints.Clear();
            remainingMinigames.AddRange(OnlineMinigames);
        }

        int index = Random.Range(0, remainingMinigames.Count);
        // Start a replay in a different scene so clients make an explicit scene transition.
        if (startingMatch)
        {
            string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            int currentIndex = remainingMinigames.IndexOf(currentScene);
            if (currentIndex >= 0)
            {
                index = Random.Range(0, remainingMinigames.Count - 1);
                if (index >= currentIndex)
                    index++;
            }
        }
        string scene = remainingMinigames[index];
        remainingMinigames.RemoveAt(index);
        networkManager.ServerChangeScene(scene);
    }

    public int AddMatchPoints(NetworkConnectionToClient player, int roundPoints)
    {
        matchPoints.TryGetValue(player, out int total);
        total += roundPoints;
        matchPoints[player] = total;
        return total;
    }

    public void ReturnToLobby()
    {
        if (networkManager.mode != NetworkManagerMode.Host || NetworkServer.isLoadingScene)
            return;

        remainingMinigames.Clear();
        matchPoints.Clear();
        readyPlayers.Clear();
        returningToLobby = true;
        status = "Back in the lobby. Ready up to play again.";
        networkManager.ServerChangeScene("JoinScene");
    }

    private bool CanStartGame()
    {
        if (NetworkServer.isLoadingScene || NetworkServer.connections.Count < 2)
            return false;

        foreach (var connection in NetworkServer.connections.Values)
        {
            if (!connection.isAuthenticated || !readyPlayers.Contains(connection))
                return false;
        }
        return true;
    }
#endif
}
