using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

public class GameManager : MonoBehaviour
{
    public const int MaxPlayers = 4;
    public static GameManager Instance { get; private set; }

    private readonly List<PlayerInput> players = new List<PlayerInput>(MaxPlayers);
    private readonly List<string> remainingMinigames = new List<string>();
    private readonly int[] matchPoints = new int[MaxPlayers];
    private readonly int[] roundPoints = new int[MaxPlayers];
    private bool roundRecorded;

    public IReadOnlyList<PlayerInput> Players => players;
    public IReadOnlyList<int> MatchPoints => matchPoints;
    public IReadOnlyList<int> RoundPoints => roundPoints;
    public bool HasNextMinigame => remainingMinigames.Count > 0;
    public bool CanStart => players.Count >= 2;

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
        if (Instance == this)
            Instance = null;
    }

    public void RegisterPlayer(PlayerInput playerInput)
    {
        if (players.Contains(playerInput) || players.Count >= MaxPlayers)
            return;

        playerInput.neverAutoSwitchControlSchemes = true;
        players.Add(playerInput);
    }

    public void UnregisterPlayer(PlayerInput playerInput)
    {
        players.Remove(playerInput);
    }

    public bool ConfirmPressed()
    {
        if (Keyboard.current?.enterKey.wasPressedThisFrame == true)
            return true;

        foreach (PlayerInput player in players)
        {
            if (player == null)
                continue;

            foreach (InputDevice device in player.devices)
            {
                if (device is Gamepad pad && pad.startButton.wasPressedThisFrame)
                    return true;
            }
        }

        return false;
    }

    public bool StartMatch(IEnumerable<string> minigameScenes)
    {
        if (!CanStart)
            return false;

        EndMatch();
        foreach (string scene in minigameScenes)
        {
            if (!string.IsNullOrWhiteSpace(scene) && !remainingMinigames.Contains(scene))
                remainingMinigames.Add(scene);
        }

        return TryLoadNextMinigame();
    }

    public bool TryLoadNextMinigame()
    {
        if (!HasNextMinigame)
            return false;

        int index = Random.Range(0, remainingMinigames.Count);
        string scene = remainingMinigames[index];
        remainingMinigames.RemoveAt(index);
        roundRecorded = false;
        UnitySceneManager.LoadScene(scene);
        return true;
    }

    public void RecordRoundResults(IReadOnlyList<Character> characters)
    {
        if (roundRecorded)
            return;

        // A tie shares a place and skips the occupied places below it.
        for (int index = 0; index < characters.Count; index++)
        {
            int points = GetPlacementPoints(characters, index);
            roundPoints[index] = points;
            matchPoints[index] += points;
        }

        roundRecorded = true;
    }

    public static int GetPlacementPoints(IReadOnlyList<Character> characters, int index)
    {
        int points = characters.Count;
        foreach (Character other in characters)
            if (other.Points > characters[index].Points)
                points--;
        return points;
    }

    public void EndMatch()
    {
        remainingMinigames.Clear();
        System.Array.Clear(matchPoints, 0, matchPoints.Length);
        System.Array.Clear(roundPoints, 0, roundPoints.Length);
        roundRecorded = false;
    }
}
