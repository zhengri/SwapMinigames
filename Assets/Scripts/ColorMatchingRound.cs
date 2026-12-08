using UnityEngine;

public class ColorMatchingRound : LocalMinigameRound
{
    [SerializeField] private Material tileMaterial;
    [SerializeField, Min(2)] private int columns = 8;
    [SerializeField, Min(2)] private int rows = 6;
    [SerializeField, Min(1f)] private float colorWindow = 7.5f;
    [SerializeField, Min(1f)] private float minimumSwapDelay = 9f;
    [SerializeField, Min(1f)] private float maximumSwapDelay = 14f;

    private const int MatchPoints = 1;

    private static readonly string[] ColorNames = { "Cyan", "Amber", "Magenta", "Lime" };
    private static readonly Color32[] TileColors =
    {
        new Color32(29, 198, 235, 255),
        new Color32(255, 169, 45, 255),
        new Color32(227, 75, 190, 255),
        new Color32(143, 217, 52, 255)
    };

    private Bounds arena;
    private int[] tileColors;
    private int targetColor;
    private float tileWidth;
    private float tileDepth;
    private float nextCheckAt;
    private float nextSwapAt;
    private float roundElapsed;

    protected override void PrepareArena(Bounds bounds)
    {
        arena = bounds;
        tileWidth = bounds.size.x / columns;
        tileDepth = bounds.size.z / rows;
        tileColors = new int[columns * rows];
        for (int index = 0; index < tileColors.Length; index++)
            tileColors[index] = index % TileColors.Length;

        for (int index = tileColors.Length - 1; index > 0; index--)
        {
            int other = Random.Range(0, index + 1);
            (tileColors[index], tileColors[other]) = (tileColors[other], tileColors[index]);
        }

        var tileRoot = new GameObject("Color Tiles").transform;
        tileRoot.SetParent(transform);
        var properties = new MaterialPropertyBlock();
        for (int index = 0; index < tileColors.Length; index++)
        {
            int column = index % columns;
            int row = index / columns;
            int color = tileColors[index];
            GameObject tile = GameObject.CreatePrimitive(PrimitiveType.Quad);
            tile.name = $"{ColorNames[color]} Tile {column + 1},{row + 1}";
            tile.transform.SetParent(tileRoot);
            tile.transform.SetPositionAndRotation(new Vector3(
                bounds.min.x + (column + 0.5f) * tileWidth,
                bounds.max.y + 0.02f,
                bounds.min.z + (row + 0.5f) * tileDepth),
                Quaternion.Euler(90f, 0f, 0f));
            tile.transform.localScale = new Vector3(tileWidth * 0.98f, tileDepth * 0.98f, 1f);
            Destroy(tile.GetComponent<Collider>());
            var renderer = tile.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = tileMaterial;
            properties.SetColor("_BaseColor", TileColors[color]);
            properties.SetColor("_Color", TileColors[color]);
            renderer.SetPropertyBlock(properties);
        }

        targetColor = Random.Range(0, TileColors.Length);
    }

    protected override void StartRound()
    {
        nextCheckAt = Mathf.Min(colorWindow, RoundDuration);
        ScheduleSwap(0f);
    }

    protected override void TickRound(float elapsed)
    {
        roundElapsed = elapsed;
        if (elapsed >= nextCheckAt)
        {
            foreach (Character character in Controls.Characters)
            {
                if (GetTileColor(character.transform.position) == targetColor)
                    character.AddPoints(MatchPoints);
            }

            if (elapsed >= RoundDuration)
                return;

            targetColor = (targetColor + Random.Range(1, TileColors.Length)) % TileColors.Length;
            nextCheckAt = Mathf.Min(elapsed + colorWindow, RoundDuration);
        }

        if (elapsed < RoundDuration && elapsed >= nextSwapAt)
        {
            SwapPlayers("Controls swapped!");
            ScheduleSwap(elapsed);
        }
    }

    private void ScheduleSwap(float elapsed)
    {
        nextSwapAt = elapsed + Random.Range(minimumSwapDelay, Mathf.Max(minimumSwapDelay, maximumSwapDelay));
    }

    private int GetTileColor(Vector3 position)
    {
        int column = Mathf.FloorToInt((position.x - arena.min.x) / tileWidth);
        int row = Mathf.FloorToInt((position.z - arena.min.z) / tileDepth);
        if (column < 0 || column >= columns || row < 0 || row >= rows)
            return -1;

        return tileColors[row * columns + column];
    }

    protected override string GetStatusMessage()
    {
        string target = $"<color=#{ColorUtility.ToHtmlStringRGB(TileColors[targetColor])}>{ColorNames[targetColor]}</color>";
        int seconds = Mathf.CeilToInt(Mathf.Max(0f, nextCheckAt - roundElapsed));
        if (!IsPlaying)
            return $"First target: {target}";

        string status = $"Target: {target}  |  Check in {seconds}s";
        return $"{status}  |  {SwapNotice ?? $"Match +{MatchPoints}"}";
    }
}
