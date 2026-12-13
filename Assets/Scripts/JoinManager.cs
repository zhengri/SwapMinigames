using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerInputManager))]
public class JoinManager : MonoBehaviour
{
    [SerializeField] private string[] minigameScenes = { "PointCollectionGame", "ColorMatchingGame", "DodgeballGame" };

    [SerializeField] private TMP_Text player1Status;
    [SerializeField] private TMP_Text player2Status;
    [SerializeField] private GameObject startButton;

    private PlayerInputManager inputManager;
    private bool starting;
    private int lastJoinFrame = -1;
    private bool useOnlineLobby;

    private void Awake()
    {
        inputManager = GetComponent<PlayerInputManager>();
#if UNITY_STANDALONE_WIN
        useOnlineLobby = true;
        inputManager.enabled = false;
#endif
    }

    private void OnEnable()
    {
        if (useOnlineLobby)
            return;
        inputManager.onPlayerJoined += OnPlayerJoined;
        inputManager.onPlayerLeft += OnPlayerLeft;
    }

    private void OnDisable()
    {
        if (useOnlineLobby)
            return;
        inputManager.onPlayerJoined -= OnPlayerJoined;
        inputManager.onPlayerLeft -= OnPlayerLeft;
    }

    private void Start()
    {
#if UNITY_STANDALONE_WIN
        if (useOnlineLobby)
        {
            var panel = (RectTransform)player1Status.transform.parent;
            var lobby = Mirror.NetworkManager.singleton.GetComponent<SteamLobbyController>();
            panel.gameObject.AddComponent<SteamLobbyView>().Initialize(lobby, player1Status.font);
            enabled = false;
            return;
        }
#endif
        // Catch a join notification even if the manager was enabled first.
        foreach (PlayerInput player in PlayerInput.all)
            OnPlayerJoined(player);

        RefreshLobby();
    }

    private void OnPlayerJoined(PlayerInput playerInput)
    {
        DontDestroyOnLoad(playerInput.gameObject);
        GameManager.Instance.RegisterPlayer(playerInput);
        lastJoinFrame = Time.frameCount;

        if (GameManager.Instance.Players.Count >= GameManager.MaxPlayers)
            inputManager.DisableJoining();

        RefreshLobby();
    }

    private void OnPlayerLeft(PlayerInput playerInput)
    {
        if (starting || GameManager.Instance == null)
            return;

        GameManager.Instance.UnregisterPlayer(playerInput);
        inputManager.EnableJoining();
        RefreshLobby();
    }

    private void Update()
    {
        GameManager session = GameManager.Instance;
        if (Time.frameCount != lastJoinFrame && session.CanStart && session.ConfirmPressed())
            StartGame();
    }

    public void StartGame()
    {
        if (starting || !GameManager.Instance.CanStart)
            return;

        starting = true;
        if (!GameManager.Instance.StartMatch(minigameScenes))
        {
            starting = false;
            Debug.LogError("Add at least one minigame scene to the lobby playlist.", this);
        }
    }

    private void RefreshLobby()
    {
        GameManager session = GameManager.Instance;
        int count = session.Players.Count;
        player1Status.text = $"{count} / {GameManager.MaxPlayers} players joined";
        player2Status.text = session.CanStart
            ? "Play each minigame once, in random order"
            : "Press a key or gamepad button to join";
        startButton.SetActive(session.CanStart);
    }
}
