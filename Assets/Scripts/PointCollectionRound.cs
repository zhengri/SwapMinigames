using System.Collections;
using UnityEngine;

public class PointCollectionRound : LocalMinigameRound
{
    [SerializeField] private PointPickupSpawner pickupSpawner;
    [SerializeField] private PointPickup swapPickupPrefab;
    [SerializeField, Min(1f)] private float swapRespawnDelay = 8f;

#if UNITY_STANDALONE_WIN
    public void ConfigureOnline(OnlineMinigameRound round) =>
        round.ConfigurePickups(pickupSpawner, swapPickupPrefab, swapRespawnDelay);
#endif

    protected override void PrepareArena(Bounds bounds)
    {
        Vector3[] spawnPositions = new Vector3[Controls.Characters.Count];
        for (int index = 0; index < spawnPositions.Length; index++)
            spawnPositions[index] = Controls.Characters[index].transform.position;

        pickupSpawner.Populate(this, bounds, swapPickupPrefab, spawnPositions);
    }

    protected override void StartRound() { }
    protected override void TickRound(float elapsed) { }

    public bool TryCollect(Character character, int points, bool swapsCharacters, Vector3 pickupPosition)
    {
        if (!IsPlaying || !Controls.OwnsCharacter(character))
            return false;

        if (swapsCharacters)
            points = GetSwapValue(points);

        character.AddPoints(points);
        if (swapsCharacters)
        {
            StartCoroutine(RespawnSwapPickup(pickupPosition));
            SwapPlayers($"{character.name} {points:+0;-0;0}  |  Swapped!");
        }

        return true;
    }

    protected override string GetStatusMessage()
    {
        string cubeValue = $"Swap cube {GetSwapValue(swapPickupPrefab.PointValue):+0;-0;0}";
        if (SwapNotice != null)
            return $"{SwapNotice}  |  Next {cubeValue}";

        return $"{cubeValue}  |  {(Controls.IsSwapped ? "Swap back" : "Swap controls")}";
    }

    private int GetSwapValue(int points) => Controls.IsSwapped ? -points : points;

    private IEnumerator RespawnSwapPickup(Vector3 position)
    {
        yield return new WaitForSeconds(swapRespawnDelay);
        if (IsPlaying)
        {
            PointPickup pickup = Instantiate(swapPickupPrefab, position, Quaternion.identity, transform);
            pickup.SetRound(this);
        }
    }
}
