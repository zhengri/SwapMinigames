#if UNITY_STANDALONE_WIN
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class OnlineMinigameRound : MonoBehaviour
{
    private const float SendInterval = 0.05f;

    public struct MoveInput : NetworkMessage
    {
        public Vector2 Direction;
    }

    public struct CharacterState
    {
        public Vector3 Position;
        public decimal Points;
    }

    public struct PickupState
    {
        public int Id;
        public int Kind;
        public Vector3 Position;
    }

    public struct ArenaState : NetworkMessage
    {
        public int LocalSlot;
        public CharacterState[] Characters;
        public PickupState[] Pickups;
        public int[] TileLayout;
        public DodgeballRound.BallState[] Balls;
        public int TargetColor;
        public int SecondsUntilCheck;
        public float Seconds;
        public bool CountingDown;
        public bool Finished;
        public bool Swapped;
        public bool MatchFinished;
        public int[] RoundPoints;
        public int[] MatchPoints;
    }

    private readonly List<NetworkConnectionToClient> participants = new();
    private readonly List<Character> characters = new();
    private readonly List<Vector2> directions = new();
    private readonly List<float> lastInput = new();
    private readonly Dictionary<int, PickupState> activePickups = new();
    private readonly Dictionary<int, PointPickup> replicaPickups = new();
    private readonly List<int> removedPickups = new();
    private readonly List<(PickupState Pickup, float Due)> respawns = new();
    private ArenaState visibleState;
    private Bounds arena;
    private Camera arenaCamera;
    private PointCollectionHUD hud;
    private PlayerControlManager controls;
    private PointPickupSpawner spawner;
    private PointPickup swapPrefab;
    private ColorMatchingRound colorRound;
    private DodgeballRound dodgeballRound;
    private int[] pendingTileLayout;
    private bool roundFinalized;
    private bool projectilesStarted;
    private float swapNoticeUntil;
    private float countdown;
    private float duration;
    private float respawnDelay;
    private float startsAt;
    private float nextUpdate;
    private int nextPickupId;
    private bool pickupsChanged;
    private bool hosting;
    private bool swapped;
    private bool showingResults;
    private bool finalStateSent;
    private SteamLobbyController lobby;
    private int[] roundPoints;
    private int[] matchPoints;

    public void ConfigurePickups(PointPickupSpawner pickupSpawner, PointPickup swapPickup, float swapRespawnSeconds)
    {
        spawner = pickupSpawner;
        swapPrefab = swapPickup;
        respawnDelay = swapRespawnSeconds;
    }

    public void Initialize(Bounds bounds, Camera camera, PointCollectionHUD roundHud,
        float countdownSeconds, float roundSeconds)
    {
        arena = bounds;
        arenaCamera = camera;
        hud = roundHud;
        controls = GetComponent<PlayerControlManager>();
        colorRound = GetComponent<ColorMatchingRound>();
        dodgeballRound = GetComponent<DodgeballRound>();
        countdown = countdownSeconds;
        duration = roundSeconds;
        hosting = NetworkServer.active;
        lobby = NetworkManager.singleton.GetComponent<SteamLobbyController>();
        NetworkManager.singleton.offlineScene = "JoinScene";
        hud.HideRoundPanels();
        NetworkClient.RegisterHandler<ArenaState>(ApplyState);
        if (hosting)
        {
            NetworkServer.RegisterHandler<MoveInput>(ReceiveMovement);
            foreach (var connection in NetworkServer.connections.Values)
                if (connection.isAuthenticated)
                    participants.Add(connection);
            participants.Sort((left, right) => left.connectionId.CompareTo(right.connectionId));
        }
        else if (dodgeballRound != null)
            dodgeballRound.BuildLines(arena);
    }

    private void Update()
    {
        if (!NetworkClient.isConnected || NetworkClient.isLoadingScene || NetworkServer.isLoadingScene)
            return;

        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        {
            Leave();
            return;
        }

        float now = Time.unscaledTime;
        if (hosting)
        {
            if (characters.Count == 0)
                TryStartRound(now);
            else
                TickRound(now);
        }

        if (now < nextUpdate)
            return;

        nextUpdate = now + SendInterval;
        if (hosting && characters.Count > 0 && !finalStateSent)
        {
            PublishState(now);
            finalStateSent = roundFinalized;
        }
        if (NetworkClient.ready && !visibleState.Finished)
            NetworkClient.Send(new MoveInput { Direction = ReadMovement() });
    }

    private bool IsConnected(NetworkConnectionToClient connection) =>
        NetworkServer.connections.TryGetValue(connection.connectionId, out var current) && current == connection;

    private void TryStartRound(float now)
    {
        participants.RemoveAll(connection => !IsConnected(connection));
        if (participants.Count < 2)
        {
            Leave();
            return;
        }

        foreach (var connection in participants)
            if (!connection.isReady)
                return;

        var positions = new Vector3[participants.Count];
        for (int i = 0; i < participants.Count; i++)
        {
            positions[i] = controls.GetSpawnPosition(i);
            characters.Add(controls.SpawnCharacter(i, arena));
            directions.Add(Vector2.zero);
            lastInput.Add(float.NegativeInfinity);
        }

        startsAt = now + countdown;
        if (colorRound != null)
        {
            pendingTileLayout = colorRound.PrepareColorRound(arena);
            colorRound.StartColorChecks();
            return;
        }
        if (dodgeballRound != null)
        {
            dodgeballRound.PrepareDodgeball(arena, characters);
            return;
        }

        spawner.Populate(arena, swapPrefab, (prefab, position) =>
        {
            int kind = prefab == swapPrefab ? 2 : prefab == spawner.GetPrefab(1, swapPrefab) ? 1 : 0;
            SpawnPickup(new PickupState { Id = nextPickupId++, Kind = kind, Position = position });
        }, positions);
        pickupsChanged = true;
    }

    private bool IsPlaying(float now) => now >= startsAt && now < startsAt + duration;

    private int TargetSlot(int slot) => swapped ? (slot + 1) % characters.Count : slot;

    private void TickRound(float now)
    {
        bool playing = IsPlaying(now);
        for (int i = 0; i < participants.Count; i++)
        {
            bool canMove = playing && now - lastInput[i] <= 0.3f && IsConnected(participants[i]);
            characters[TargetSlot(i)].Move(canMove ? directions[i] : Vector2.zero);
        }

        if (now >= startsAt && !roundFinalized)
        {
            float elapsed = Mathf.Min(now - startsAt, duration);
            if (colorRound != null)
                colorRound.TickColorChecks(elapsed, characters, SwapControls);
            if (dodgeballRound != null)
            {
                if (!projectilesStarted)
                {
                    dodgeballRound.LaunchFirstBall();
                    projectilesStarted = true;
                }
                dodgeballRound.TickProjectiles(elapsed, characters, ApplyDodgeballSwapHit);
            }
            roundFinalized = elapsed >= duration;
            if (roundFinalized)
            {
                roundPoints = new int[characters.Count];
                matchPoints = new int[characters.Count];
                for (int i = 0; i < characters.Count; i++)
                {
                    roundPoints[i] = GameManager.GetPlacementPoints(characters, i);
                    matchPoints[i] = lobby.AddMatchPoints(participants[i], roundPoints[i]);
                }
            }
        }

        for (int i = respawns.Count - 1; playing && i >= 0; i--)
        {
            if (now < respawns[i].Due)
                continue;
            SpawnPickup(respawns[i].Pickup);
            respawns.RemoveAt(i);
        }
    }

    private void SpawnPickup(PickupState state)
    {
        var pickup = Instantiate(spawner.GetPrefab(state.Kind, swapPrefab), state.Position,
            Quaternion.identity, transform);
        activePickups.Add(state.Id, state);
        pickupsChanged = true;
        pickup.SetCollector((character, points, swap, _) =>
        {
            float now = Time.unscaledTime;
            if (!IsPlaying(now) || !characters.Contains(character) || !activePickups.Remove(state.Id))
                return false;

            pickupsChanged = true;
            character.AddPoints(swap && swapped ? -points : points);
            if (swap)
            {
                SwapControls();
                respawns.Add((state, now + respawnDelay));
            }
            return true;
        });
    }

    private void SwapControls()
    {
        PlayerControlManager.ExchangeCharacterPositions(characters, swapped);
        swapped = !swapped;
    }

    private void ApplyDodgeballSwapHit(Character character)
    {
        character.AddPoints(DodgeballRound.GetSwapBallValue(swapped));
        SwapControls();
    }

    private static Vector2 ReadMovement()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector2.zero;

        return new Vector2(
            (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
            (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
    }

    private void ReceiveMovement(NetworkConnectionToClient connection, MoveInput input)
    {
        int slot = participants.IndexOf(connection);
        if (slot < 0 || slot >= directions.Count ||
            !float.IsFinite(input.Direction.x) || !float.IsFinite(input.Direction.y))
            return;

        directions[slot] = Vector2.ClampMagnitude(input.Direction, 1f);
        lastInput[slot] = Time.unscaledTime;
    }

    private void PublishState(float now)
    {
        var state = new ArenaState
        {
            Characters = new CharacterState[characters.Count],
            Pickups = pickupsChanged ? new PickupState[activePickups.Count] : null,
            TileLayout = pendingTileLayout,
            Balls = dodgeballRound != null ? dodgeballRound.CaptureBalls() : null,
            TargetColor = colorRound != null ? colorRound.TargetColor : 0,
            SecondsUntilCheck = colorRound != null ? colorRound.SecondsUntilCheck : 0,
            CountingDown = now < startsAt,
            Finished = roundFinalized,
            MatchFinished = roundFinalized && lobby.IsFinalRound,
            RoundPoints = roundPoints,
            MatchPoints = matchPoints,
            Swapped = swapped
        };
        state.Seconds = Mathf.Max(0f, (state.CountingDown ? startsAt : startsAt + duration) - now);
        if (state.Pickups != null)
            activePickups.Values.CopyTo(state.Pickups, 0);
        pickupsChanged = false;
        pendingTileLayout = null;

        for (int i = 0; i < characters.Count; i++)
        {
            state.Characters[i] = new CharacterState
            {
                Position = characters[i].transform.position,
                Points = characters[i].Points
            };
        }

        for (int i = 0; i < participants.Count; i++)
        {
            if (!IsConnected(participants[i]))
                continue;
            state.LocalSlot = i;
            participants[i].Send(state);
        }
    }

    private void ApplyState(ArenaState state)
    {
        if (visibleState.Characters == null)
            hud.SetRoundReady(state.Characters.Length);
        if (!hosting)
        {
            for (int i = characters.Count; i < state.Characters.Length; i++)
            {
                Character character = controls.SpawnCharacter(i, arena);
                character.enabled = false;
                character.GetComponent<Rigidbody>().isKinematic = true;
                characters.Add(character);
            }
            for (int i = 0; i < characters.Count; i++)
            {
                characters[i].transform.position = state.Characters[i].Position;
                characters[i].AddPoints(state.Characters[i].Points - characters[i].Points);
            }

            if (state.Pickups != null)
                UpdatePickupReplicas(state.Pickups);
            if (state.TileLayout != null)
                colorRound.BuildTiles(arena, state.TileLayout);
            if (state.Balls != null)
                dodgeballRound.ApplyBallStates(state.Balls);
        }
        if (visibleState.Swapped != state.Swapped)
            swapNoticeUntil = Time.unscaledTime + 2f;
        visibleState = state;
    }

    private void UpdatePickupReplicas(PickupState[] pickups)
    {
        removedPickups.Clear();
        removedPickups.AddRange(replicaPickups.Keys);
        foreach (PickupState state in pickups)
        {
            removedPickups.Remove(state.Id);
            if (!replicaPickups.ContainsKey(state.Id))
            {
                replicaPickups.Add(state.Id, Instantiate(spawner.GetPrefab(state.Kind, swapPrefab),
                    state.Position, Quaternion.identity, transform));
            }
        }

        foreach (int id in removedPickups)
        {
            Destroy(replicaPickups[id].gameObject);
            replicaPickups.Remove(id);
        }
    }

    private void LateUpdate()
    {
        if (visibleState.Characters == null)
            return;

        if (visibleState.Finished)
        {
            if (!showingResults)
            {
                showingResults = true;
                bool returnToLobby = hosting && visibleState.MatchFinished;
                hud.ShowOnlineResults(characters, visibleState.RoundPoints, visibleState.MatchPoints,
                    visibleState.MatchFinished, hosting ? ContinueOnline : null,
                    returnToLobby ? lobby.ReturnToLobby : Leave, returnToLobby);
            }
            if (hosting)
                hud.SetOnlineContinueAvailable(CanContinueOnline());
            return;
        }

        for (int i = 0; i < characters.Count; i++)
        {
            int target = visibleState.Swapped ? (i + 1) % characters.Count : i;
            hud.UpdatePlayer(i, characters[i], arenaCamera, characters[target]);
        }

        hud.UpdateStatus(Mathf.CeilToInt(visibleState.Seconds), visibleState.CountingDown, GetLiveStatus());
    }

    private string GetLiveStatus()
    {
        string player = $"You are P{visibleState.LocalSlot + 1}";
        if (colorRound != null)
        {
            string target = ColorMatchingRound.FormatTarget(visibleState.TargetColor);
            string check = visibleState.CountingDown ? "" : $" | Check in {visibleState.SecondsUntilCheck}s";
            string swap = Time.unscaledTime < swapNoticeUntil ? " | Controls swapped!" : "";
            return $"{player} | Target: {target}{check}{swap}";
        }

        if (dodgeballRound != null)
        {
            string notice = Time.unscaledTime < swapNoticeUntil ? "Controls swapped!" : null;
            return $"{player} | {DodgeballRound.FormatStatus(visibleState.Swapped, notice)}";
        }
        int swapValue = visibleState.Swapped ? -swapPrefab.PointValue : swapPrefab.PointValue;
        return $"{player} | Next swap {swapValue:+0;-0;0}";
    }

    private bool CanContinueOnline() =>
        NetworkServer.connections.Count >= 2 && !NetworkServer.isLoadingScene;

    private void ContinueOnline()
    {
        if (CanContinueOnline())
            lobby.LoadNextMinigame();
    }

    private void Leave()
    {
        if (hosting)
            NetworkManager.singleton.StopHost();
        else
            NetworkManager.singleton.StopClient();
    }

    private void OnDestroy()
    {
        NetworkClient.UnregisterHandler<ArenaState>();
        if (hosting)
            NetworkServer.UnregisterHandler<MoveInput>();
    }
}
#endif
