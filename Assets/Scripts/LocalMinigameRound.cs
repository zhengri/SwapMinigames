using UnityEngine;
using UnityEngine.InputSystem;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

[RequireComponent(typeof(PlayerControlManager))]
public abstract class LocalMinigameRound : MonoBehaviour
{
    [SerializeField] private BoxCollider arena;
    [SerializeField, Min(1f)] private float roundDuration = 60f;
    [SerializeField, Min(0f)] private float countdownDuration = 3f;
    [SerializeField] private string lobbyScene = "JoinScene";

    [SerializeField] private PointCollectionHUD hud;

    private enum Phase { WaitingForPlayers, Countdown, Playing, Results }

    protected PlayerControlManager Controls { get; private set; }
    protected float RoundDuration => roundDuration;
    protected bool IsPlaying => phase == Phase.Playing;
    protected string SwapNotice => Time.time < swapMessageUntil ? swapMessage : null;
    private Camera arenaCamera;
    private float arenaAspect;
    private Vector2Int viewportSize;
    private Phase phase;
    private float timeRemaining;
    private string swapMessage;
    private float swapMessageUntil;
    private bool loading;
    private bool onlineRound;

    protected void Start()
    {
#if UNITY_STANDALONE_WIN
        if (Mirror.NetworkClient.active)
        {
            onlineRound = true;
            Bounds onlineBounds = CreateArenaCamera(16f / 9f);
            BuildArenaWalls(onlineBounds);
            var online = gameObject.AddComponent<OnlineMinigameRound>();
            if (this is PointCollectionRound pointCollection)
                pointCollection.ConfigureOnline(online);
            online.Initialize(onlineBounds, arenaCamera, hud, countdownDuration, RoundDuration);
            return;
        }
#endif
        Controls = GetComponent<PlayerControlManager>();
        Bounds bounds = CreateArenaCamera();
        BuildArenaWalls(bounds);

        bool ready = Controls.Initialize(GameManager.Instance, bounds);
        hud.SetRoundReady(ready ? Controls.Characters.Count : 0);
        if (!ready)
            return;

        PrepareArena(bounds);

        phase = Phase.Countdown;
        timeRemaining = countdownDuration;
    }

    protected void Update()
    {
        if (onlineRound)
            return;

        if (phase == Phase.WaitingForPlayers)
        {
            if (Keyboard.current?.enterKey.wasPressedThisFrame == true)
                OpenLobby();
            return;
        }

        if (phase == Phase.Results)
        {
            if (GameManager.Instance.ConfirmPressed())
                ContinueMatch();
            return;
        }

        if (phase != Phase.Countdown && phase != Phase.Playing)
            return;

        timeRemaining = Mathf.Max(0f, timeRemaining - Time.deltaTime);
        if (phase == Phase.Playing)
            TickRound(roundDuration - timeRemaining);

        if (timeRemaining > 0f)
            return;

        if (phase == Phase.Countdown)
        {
            phase = Phase.Playing;
            timeRemaining = roundDuration;
            StartRound();
            Controls.SetMovementEnabled(true);
        }
        else
        {
            phase = Phase.Results;
            Controls.SetMovementEnabled(false);
            GameManager match = GameManager.Instance;
            match.RecordRoundResults(Controls.Characters);
            hud.ShowResults(Controls.Characters, match.RoundPoints, match.MatchPoints, match.HasNextMinigame);
        }
    }

    protected abstract void PrepareArena(Bounds bounds);
    protected abstract void StartRound();
    protected abstract void TickRound(float elapsed);
    protected abstract string GetStatusMessage();

    protected void SwapPlayers(string message)
    {
        Controls.SwapCharacters();
        swapMessage = message;
        swapMessageUntil = Time.time + 2f;
    }

    private Bounds CreateArenaCamera(float? fixedAspect = null)
    {
        Bounds bounds = arena.bounds;
        GameObject cameraObject = new GameObject("Shared Arena Camera");
        cameraObject.transform.SetParent(transform);
        cameraObject.tag = "MainCamera";
        arenaCamera = cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
        arenaCamera.orthographic = true;
        arenaCamera.transform.rotation = Quaternion.Euler(62f, 0f, 0f);

        Vector3 floorCenter = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        arenaCamera.transform.position = floorCenter - arenaCamera.transform.forward * 110f;
        arenaCamera.orthographicSize = bounds.extents.z * arenaCamera.transform.up.z;
        arenaAspect = fixedAspect ?? (float)Mathf.Max(Screen.width, 1) / Mathf.Max(Screen.height, 1);

        // Match the floor width to the visible width at its top surface.
        float visibleWidth = 2f * arenaCamera.orthographicSize * arenaAspect;
        Vector3 floorScale = arena.transform.localScale;
        floorScale.x *= visibleWidth / bounds.size.x;
        arena.transform.localScale = floorScale;
        bounds.size = new Vector3(visibleWidth, bounds.size.y, bounds.size.z);

        FitViewport();
        return bounds;
    }

    private void BuildArenaWalls(Bounds bounds)
    {
        const float thickness = 1f;
        const float height = 4f;
        float y = bounds.max.y + height * 0.5f;
        Vector3 sideSize = new Vector3(thickness, height, bounds.size.z + thickness * 2f);
        Vector3 endSize = new Vector3(bounds.size.x, height, thickness);
        AddWall("West Boundary", new Vector3(bounds.min.x - thickness * 0.5f, y, bounds.center.z), sideSize);
        AddWall("East Boundary", new Vector3(bounds.max.x + thickness * 0.5f, y, bounds.center.z), sideSize);
        AddWall("South Boundary", new Vector3(bounds.center.x, y, bounds.min.z - thickness * 0.5f), endSize);
        AddWall("North Boundary", new Vector3(bounds.center.x, y, bounds.max.z + thickness * 0.5f), endSize);
    }

    private void AddWall(string wallName, Vector3 position, Vector3 size)
    {
        GameObject wall = new GameObject(wallName);
        wall.transform.SetParent(transform);
        wall.transform.position = position;
        wall.AddComponent<BoxCollider>().size = size;
    }

    private void FitViewport()
    {
        viewportSize = new Vector2Int(Screen.width, Screen.height);
        float screenAspect = (float)Mathf.Max(viewportSize.x, 1) / Mathf.Max(viewportSize.y, 1);
        float width = Mathf.Min(1f, arenaAspect / screenAspect);
        float height = Mathf.Min(1f, screenAspect / arenaAspect);
        // Keep pickups and boundaries fixed if the window changes shape mid-round.
        arenaCamera.rect = new Rect((1f - width) * 0.5f, (1f - height) * 0.5f, width, height);
        arenaCamera.aspect = arenaAspect;
    }

    protected void LateUpdate()
    {
        if (arenaCamera == null)
            return;

        if (viewportSize.x != Screen.width || viewportSize.y != Screen.height)
            FitViewport();

        if (!onlineRound && phase != Phase.WaitingForPlayers && !loading)
            UpdateHud();
    }

    public void ContinueMatch()
    {
        if (loading || phase != Phase.Results)
            return;

        loading = true;
        if (!GameManager.Instance.TryLoadNextMinigame())
            ReturnToLobby();
    }

    public void OpenLobby()
    {
        if (loading || (phase != Phase.WaitingForPlayers && phase != Phase.Results))
            return;

        loading = true;
        ReturnToLobby();
    }

    private void ReturnToLobby()
    {
        GameManager.Instance?.EndMatch();
        UnitySceneManager.LoadScene(lobbyScene);
    }

    private void UpdateHud()
    {
        for (int index = 0; index < Controls.Characters.Count; index++)
            hud.UpdatePlayer(index, Controls.Characters[index], arenaCamera, Controls.GetTarget(index));

        if (phase == Phase.Results)
            return;

        hud.UpdateStatus(Mathf.CeilToInt(timeRemaining), phase == Phase.Countdown, GetStatusMessage());
    }
}
