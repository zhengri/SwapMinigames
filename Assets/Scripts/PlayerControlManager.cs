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

    public bool Initialize(GameManager session, Bounds bounds)
    {
        if (session == null || !session.CanStart)
            return false;

        Character[] prefabs = { player1Prefab, player2Prefab, player3Prefab, player4Prefab };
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
            bool evenSlot = index % 2 == 0;
            Transform spawn = evenSlot ? player1SpawnPoint : player2SpawnPoint;
            Character prefab = prefabs[index];
            Vector3 position = spawn.position;
            if (index >= 2)
                position.z += 8f;

            Character character = Instantiate(prefab, position, spawn.rotation, transform);
            character.name = CharacterNames[index];
            character.SetArenaBounds(bounds);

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

        // Reverse the same position exchanges when restoring the original assignments.
        for (int step = 1; step < count; step++)
        {
            int index = IsSwapped ? count - step : step;
            characters[0].SwapPositionWith(characters[index]);
        }

        IsSwapped = !IsSwapped;
        for (int index = 0; index < count; index++)
        {
            int target = IsSwapped ? (index + 1) % count : index;
            players[index].SetCharacter(characters[target]);
            players[index].ApplyMovement();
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
