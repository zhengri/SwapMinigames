using System.Collections.Generic;
using UnityEngine;

public class PlayerControlManager : MonoBehaviour
{
    [Header("Character Prefabs")]
    [SerializeField] private Character player1Prefab;
    [SerializeField] private Character player2Prefab;
    [SerializeField] private Character player3Prefab;
    [SerializeField] private Character player4Prefab;

    [Header("Spawn Points")]
    [SerializeField] private Transform player1SpawnPoint;
    [SerializeField] private Transform player2SpawnPoint;

    private static readonly string[] CharacterNames = { "Blue", "Red", "Gold", "Purple" };

    private readonly List<PlayerController> players = new List<PlayerController>(GameManager.MaxPlayers);
    private readonly List<Character> characters = new List<Character>(GameManager.MaxPlayers);
    public IReadOnlyList<Character> Characters => characters;
    public bool IsSwapped { get; private set; }

    public bool OwnsCharacter(Character character) => characters.Contains(character);

    public Character GetTarget(int index) => players[index].ControlledCharacter;

    public Vector3 GetSpawnPosition(int index)
    {
        Vector3 position = (index % 2 == 0 ? player1SpawnPoint : player2SpawnPoint).position;
        if (index >= 2)
            position.z += 8f;
        return position;
    }

    public Character SpawnCharacter(int index, Bounds bounds)
    {
        Character[] prefabs = { player1Prefab, player2Prefab, player3Prefab, player4Prefab };
        Transform spawn = index % 2 == 0 ? player1SpawnPoint : player2SpawnPoint;
        Character character = Instantiate(prefabs[index], GetSpawnPosition(index), spawn.rotation, transform);
        character.name = CharacterNames[index];
        character.SetArenaBounds(bounds);
        return character;
    }

    public bool Initialize(GameManager session, Bounds bounds)
    {
        if (session == null || !session.CanStart)
            return false;

        foreach (var input in session.Players)
        {
            if (input == null || !input.TryGetComponent(out PlayerController controller))
            {
                Debug.LogError("Each joined input needs a PlayerController.", this);
                players.Clear();
                return false;
            }

            players.Add(controller);
        }

        for (int index = 0; index < players.Count; index++)
        {
            Character character = SpawnCharacter(index, bounds);
            characters.Add(character);
            players[index].SetCharacter(character);
        }

        SetMovementEnabled(false);
        return true;
    }

    public void SetMovementEnabled(bool enabled)
    {
        foreach (PlayerController player in players)
            player.SetMovementEnabled(enabled);
    }

    public void SwapCharacters()
    {
        int count = characters.Count;
        ExchangeCharacterPositions(characters, IsSwapped);

        IsSwapped = !IsSwapped;
        for (int index = 0; index < count; index++)
        {
            int target = IsSwapped ? (index + 1) % count : index;
            players[index].SetCharacter(characters[target]);
            players[index].ApplyMovement();
        }
    }

    public static void ExchangeCharacterPositions(IReadOnlyList<Character> characters, bool restoring)
    {
        // Reverse the same position exchanges when restoring the original assignments.
        for (int step = 1; step < characters.Count; step++)
        {
            int index = restoring ? characters.Count - step : step;
            characters[0].SwapPositionWith(characters[index]);
        }
    }

    private void OnDestroy()
    {
        foreach (PlayerController player in players)
        {
            if (player != null && characters.Contains(player.ControlledCharacter))
            {
                player.SetMovementEnabled(false);
                player.SetCharacter(null);
            }
        }
    }
}
