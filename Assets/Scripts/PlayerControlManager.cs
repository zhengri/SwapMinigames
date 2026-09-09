using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerControlManager : MonoBehaviour
{
    [Header("Character Prefabs")]
    [SerializeField] private Character player1Prefab;
    [SerializeField] private Character player2Prefab;

    [Header("Spawn Points")]
    [SerializeField] private Transform player1SpawnPoint;
    [SerializeField] private Transform player2SpawnPoint;

    [Header("Random Swap Settings")]
    [SerializeField] private float minTimeBetweenSwaps = 10f;
    [SerializeField] private float maxTimeBetweenSwaps = 20f;
    [SerializeField] private float swapDuration = 5f;

    private PlayerController player1;
    private PlayerController player2;

    private Character character1;
    private Character character2;

    private bool swapTimerStarted = false;

    public void OnPlayerJoined(PlayerInput playerInput)
    {
        PlayerController controller =
            playerInput.GetComponent<PlayerController>();

        if (controller == null)
        {
            Debug.LogError(
                "PlayerInput prefab does not have PlayerController!"
            );

            return;
        }

        if (player1 == null)
        {
            player1 = controller;

            character1 = Instantiate(
                player1Prefab,
                player1SpawnPoint.position,
                player1SpawnPoint.rotation
            );

            player1.SetCharacter(character1);

            Debug.Log("Player 1 joined.");
        }
        else if (player2 == null)
        {
            player2 = controller;

            character2 = Instantiate(
                player2Prefab,
                player2SpawnPoint.position,
                player2SpawnPoint.rotation
            );

            player2.SetCharacter(character2);

            Debug.Log("Player 2 joined.");

            // Start the random swapping once both players exist
            if (!swapTimerStarted)
            {
                swapTimerStarted = true;
                StartCoroutine(RandomSwapRoutine());
            }
        }
    }

    private IEnumerator RandomSwapRoutine()
    {
        while (true)
        {
            // Pick a random amount of time before the next swap
            float randomWaitTime = Random.Range(
                minTimeBetweenSwaps,
                maxTimeBetweenSwaps
            );

            Debug.Log(
                "Next swap in " + randomWaitTime + " seconds."
            );

            // Wait before swapping
            yield return new WaitForSeconds(randomWaitTime);

            // Swap players
            SwapCharacters();

            Debug.Log(
                "Players will stay swapped for " +
                swapDuration +
                " seconds."
            );

            // Stay swapped for Y seconds
            yield return new WaitForSeconds(swapDuration);

            // Swap back
            SwapCharacters();

            Debug.Log("Players swapped back.");
        }
    }

    public void SwapCharacters()
    {
        if (player1 == null || player2 == null)
        {
            Debug.LogWarning(
                "Both players must join before swapping."
            );

            return;
        }

        Character temp = player1.ControlledCharacter;

        player1.SetCharacter(
            player2.ControlledCharacter
        );

        player2.SetCharacter(temp);

        Debug.Log("CHARACTERS SWAPPED!");
    }
}