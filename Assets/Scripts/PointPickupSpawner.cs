using System.Collections.Generic;
using UnityEngine;

public class PointPickupSpawner : MonoBehaviour
{
    [SerializeField] private PointPickup positivePrefab;
    [SerializeField] private PointPickup negativePrefab;
    [SerializeField, Min(0)] private int positiveCount = 87;
    [SerializeField, Min(0)] private int negativeCount = 44;
    [SerializeField, Min(0)] private int swapCount = 5;
    [SerializeField, Min(0)] private int edgeSwapCount = 4;
    [SerializeField, Range(0f, 0.4f)] private float positionJitter = 0.3f;
    [SerializeField, Min(0f)] private float edgePadding = 2f;
    [SerializeField, Min(0f)] private float clearance = 2.5f;

    public void Populate(PointCollectionRound round, Bounds arena, PointPickup swapPrefab, params Vector3[] reservedPositions)
    {
        Populate(arena, swapPrefab, (prefab, position) =>
        {
            PointPickup pickup = Instantiate(prefab, position, Quaternion.identity, transform);
            pickup.SetRound(round);
        }, reservedPositions);
    }

    public PointPickup GetPrefab(int kind, PointPickup swapPrefab) =>
        kind == 2 ? swapPrefab : kind == 1 ? negativePrefab : positivePrefab;

    public void Populate(Bounds arena, PointPickup swapPrefab,
        System.Action<PointPickup, Vector3> spawn, params Vector3[] reservedPositions)
    {
        int regularCount = positiveCount + negativeCount;
        int count = regularCount + swapCount + edgeSwapCount;
        if (count == 0)
            return;

        float width = Mathf.Max(0.1f, arena.size.x - edgePadding * 2f);
        float depth = Mathf.Max(0.1f, arena.size.z - edgePadding * 2f);
        int columns = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(count * width / depth)), 1, count);
        int rows = Mathf.CeilToInt((float)count / columns);
        var cells = new List<Vector3>();

        // Add rows when player spawn clearance removes grid cells.
        for (int attempt = 0; attempt < count && cells.Count < count; attempt++, rows++)
        {
            cells.Clear();
            for (int row = 0; row < rows; row++)
            {
                for (int step = 0; step < columns; step++)
                {
                    int col = row % 2 == 0 ? step : columns - 1 - step;
                    Vector3 position = new Vector3(
                        arena.center.x + ((col + 0.5f) / columns - 0.5f) * width,
                        arena.max.y + 0.5f,
                        arena.center.z + ((row + 0.5f) / rows - 0.5f) * depth);

                    if (HasClearance(position, reservedPositions))
                        cells.Add(position);
                }
            }
        }

        int spawnCount = Mathf.Min(count, cells.Count);
        if (spawnCount < count)
            Debug.LogWarning("The arena has too few clear grid cells for all pickups.", this);

        float jitterX = width / columns * positionJitter;
        float jitterZ = depth / (rows - 1) * positionJitter;
        var selectedCells = new List<Vector3>(spawnCount);
        for (int index = 0; index < spawnCount; index++)
        {
            int cellIndex = Mathf.FloorToInt((index + 0.5f) * cells.Count / spawnCount);
            selectedCells.Add(cells[cellIndex]);
        }

        HashSet<int> swapSlots = SelectSwapSlots(selectedCells, arena.center, width, depth);
        int regularIndex = 0;
        for (int index = 0; index < spawnCount; index++)
        {
            Vector3 center = selectedCells[index];
            Vector3 position = center + new Vector3(Random.Range(-jitterX, jitterX), 0f, Random.Range(-jitterZ, jitterZ));
            if (!HasClearance(position, reservedPositions))
                position = center;

            PointPickup prefab;
            if (swapSlots.Contains(index))
            {
                prefab = swapPrefab;
            }
            else
            {
                bool negative = (regularIndex + 1) * negativeCount / regularCount > regularIndex * negativeCount / regularCount;
                prefab = negative ? negativePrefab : positivePrefab;
                regularIndex++;
            }

            spawn(prefab, position);
        }
    }

    private HashSet<int> SelectSwapSlots(List<Vector3> cells, Vector3 center, float width, float depth)
    {
        var slots = new HashSet<int>();
        int count = Mathf.Min(swapCount, cells.Count);
        bool includeCenter = count % 2 != 0;
        int ringCount = count - (includeCenter ? 1 : 0);

        int edgeCount = Mathf.Min(edgeSwapCount, cells.Count - count);
        for (int index = 0; index < count + edgeCount; index++)
        {
            Vector3 target = center;
            if (index >= count)
            {
                float angle = (index - count) * (2f * Mathf.PI / edgeCount);
                Vector2 direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                direction /= Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
                target.x += direction.x * width * 0.46f;
                target.z += direction.y * depth * 0.46f;
            }
            else if (!includeCenter || index > 0)
            {
                int ringIndex = includeCenter ? index - 1 : index;
                float angle = (ringIndex + 0.5f) * (2f * Mathf.PI / ringCount);
                target.x += Mathf.Sin(angle) * width * 0.24f;
                target.z += Mathf.Cos(angle) * depth * 0.24f;
            }

            // Use the closest unused grid cell to keep spacing and spawn clearance.
            int nearest = -1;
            float bestDistance = float.PositiveInfinity;
            for (int cellIndex = 0; cellIndex < cells.Count; cellIndex++)
            {
                float distance = (cells[cellIndex] - target).sqrMagnitude;
                if (!slots.Contains(cellIndex) && distance < bestDistance)
                {
                    nearest = cellIndex;
                    bestDistance = distance;
                }
            }

            slots.Add(nearest);
        }

        return slots;
    }

    private bool HasClearance(Vector3 position, Vector3[] reservedPositions)
    {
        foreach (Vector3 reserved in reservedPositions)
        {
            float x = position.x - reserved.x;
            float z = position.z - reserved.z;
            if (x * x + z * z < clearance * clearance)
                return false;
        }

        return true;
    }
}
