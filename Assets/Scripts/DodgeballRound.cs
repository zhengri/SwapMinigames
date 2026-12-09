using System.Collections.Generic;
using UnityEngine;

public class DodgeballRound : LocalMinigameRound
{
    [SerializeField] private Material launchLineMaterial;
    [SerializeField] private Material scoringLineMaterial;
    [SerializeField, Min(0.5f)] private float lineInset = 3f;

    [Header("Projectile Stream")]
    [SerializeField] private GameObject ballPrefab;
    [SerializeField] private GameObject swapBallPrefab;
    [SerializeField, Min(2)] private int laneCount = 8;
    [SerializeField, Min(0.05f)] private float launchInterval = 1.15f;
    [SerializeField, Min(1f)] private float ballSpeed = 22f;
    [SerializeField, Min(0.1f)] private float ballRadius = 0.85f;

    [SerializeField, Min(0.05f)] private float swapBallInterval = 0.5f;

    private const float LineDepth = 0.65f;
    private const decimal SwapHitPoints = 1m;
    private const decimal DodgePoints = 0.1m;
    private const decimal HitPoints = -0.1m;

    private sealed class Ball
    {
        public readonly int Id;
        public readonly Transform Body;
        public readonly HashSet<Character> HitCharacters = new HashSet<Character>();

        public bool CanSwap;

        public Ball(int id, Transform body, bool canSwap)
        {
            Id = id;
            Body = body;
            CanSwap = canSwap;
        }
    }

    private readonly List<Ball> balls = new List<Ball>();
    private readonly List<Character> swapHits = new List<Character>();
    private Bounds arena;
    private float launchZ;
    private float scoringZ;
    private int[] laneOrder;
    private int nextLane;
    private Collider[] characterColliders;
    private float nextLaunchAt;
    private float nextSwapBallAt;
    private float previousElapsed;
    private int nextBallId;
    private readonly Dictionary<int, GameObject> ballReplicas = new();
    private readonly List<int> removedReplicas = new();

    public struct BallState
    {
        public int Id;
        public Vector3 Position;
        public bool CanSwap;
    }

    protected override void PrepareArena(Bounds bounds) => PrepareDodgeball(bounds, Controls.Characters);

    public void PrepareDodgeball(Bounds bounds, IReadOnlyList<Character> characters)
    {
        BuildLines(bounds);
        laneOrder = new int[laneCount];
        for (int index = 0; index < laneOrder.Length; index++)
            laneOrder[index] = index;
        nextLane = laneOrder.Length;

        characterColliders = new Collider[characters.Count];
        for (int index = 0; index < characterColliders.Length; index++)
            characterColliders[index] = characters[index].GetComponent<Collider>();
    }

    public void BuildLines(Bounds bounds)
    {
        arena = bounds;
        float inset = Mathf.Min(lineInset, bounds.extents.z * 0.5f);
        launchZ = bounds.max.z - inset;
        scoringZ = bounds.min.z + inset;
        AddLine("Launch Line", bounds, launchZ, launchLineMaterial);
        AddLine("Receiving Line", bounds, scoringZ, scoringLineMaterial);

    }

    private void AddLine(string lineName, Bounds bounds, float z, Material material)
    {
        GameObject line = CreateVisual(PrimitiveType.Quad, lineName, material);
        line.transform.SetPositionAndRotation(
            new Vector3(bounds.center.x, bounds.max.y + 0.025f, z),
            Quaternion.Euler(90f, 0f, 0f));
        line.transform.localScale = new Vector3(bounds.size.x, LineDepth, 1f);
    }

    private GameObject CreateVisual(PrimitiveType primitiveType, string objectName, Material material)
    {
        GameObject visual = GameObject.CreatePrimitive(primitiveType);
        visual.name = objectName;
        visual.transform.SetParent(transform);
        Collider collider = visual.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        return visual;
    }

    protected override void StartRound() => LaunchFirstBall();

    public void LaunchFirstBall()
    {
        previousElapsed = 0f;
        nextLaunchAt = launchInterval;
        nextSwapBallAt = swapBallInterval;
        LaunchBall(false);
    }

    protected override void TickRound(float elapsed) =>
        TickProjectiles(elapsed, Controls.Characters, ApplyLocalSwapHit);

    private void ApplyLocalSwapHit(Character character)
    {
        decimal points = GetSwapBallValue(Controls.IsSwapped);
        character.AddPoints(points);
        SwapPlayers($"{character.name} {points:+0;-0}  |  Swapped!");
    }

    public void TickProjectiles(float elapsed, IReadOnlyList<Character> characters, System.Action<Character> swapHit)
    {
        float travel = (elapsed - previousElapsed) * ballSpeed;
        previousElapsed = elapsed;
        bool roundEnded = elapsed >= RoundDuration;

        for (int index = balls.Count - 1; index >= 0; index--)
        {
            Ball ball = balls[index];
            Vector3 from = ball.Body.position;
            float toZ = Mathf.Max(scoringZ, from.z - travel);

            for (int player = 0; player < characterColliders.Length; player++)
            {
                Character character = characters[player];
                if (ball.HitCharacters.Contains(character))
                    continue;

                Bounds bounds = characterColliders[player].bounds;
                Vector3 closestOnPath = new Vector3(from.x, from.y, Mathf.Clamp(bounds.center.z, toZ, from.z));
                if (bounds.SqrDistance(closestOnPath) <= ballRadius * ballRadius)
                {
                    ball.HitCharacters.Add(character);
                    if (ball.CanSwap)
                    {
                        ball.CanSwap = false;
                        swapHits.Add(character);
                        ball.Body.GetComponentInChildren<Renderer>().sharedMaterial =
                            ballPrefab.GetComponentInChildren<Renderer>().sharedMaterial;
                    }
                    else
                    {
                        character.AddPoints(HitPoints);
                    }
                }
            }

            bool crossedLine = toZ <= scoringZ;
            if (crossedLine)
            {
                foreach (Character character in characters)
                {
                    if (!ball.HitCharacters.Contains(character))
                        character.AddPoints(DodgePoints);
                }
            }

            if (crossedLine || roundEnded)
            {
                Destroy(ball.Body.gameObject);
                balls.RemoveAt(index);
            }
            else
            {
                ball.Body.position = new Vector3(from.x, from.y, toZ);
            }
        }

        // Resolve the frame's hits before moving any of the characters.
        foreach (Character character in swapHits)
        {
            swapHit(character);
        }

        swapHits.Clear();

        if (!roundEnded && elapsed >= nextLaunchAt)
        {
            bool isSwapBall = elapsed >= nextSwapBallAt;
            LaunchBall(isSwapBall);
            if (isSwapBall)
                nextSwapBallAt = elapsed + swapBallInterval;
            nextLaunchAt = elapsed + launchInterval;
        }
    }

    private void LaunchBall(bool isSwapBall)
    {
        if (nextLane == laneOrder.Length)
        {
            // Visit every lane before shuffling again.
            for (int index = laneOrder.Length - 1; index > 0; index--)
            {
                int other = Random.Range(0, index + 1);
                (laneOrder[index], laneOrder[other]) = (laneOrder[other], laneOrder[index]);
            }

            nextLane = 0;
        }

        int lane = laneOrder[nextLane++];
        float x = arena.min.x + (lane + Random.Range(0.15f, 0.85f)) * arena.size.x / laneOrder.Length;
        Vector3 position = new Vector3(x, arena.max.y + Mathf.Max(1f, ballRadius), launchZ);
        GameObject visual = CreateBallVisual(position, isSwapBall);
        balls.Add(new Ball(nextBallId++, visual.transform, isSwapBall));
    }

    private GameObject CreateBallVisual(Vector3 position, bool isSwapBall)
    {
        GameObject visual = Instantiate(isSwapBall ? swapBallPrefab : ballPrefab, position, Quaternion.identity, transform);
        visual.transform.localScale = Vector3.one * (ballRadius * 2f);
        return visual;
    }

    public BallState[] CaptureBalls()
    {
        var states = new BallState[balls.Count];
        for (int i = 0; i < balls.Count; i++)
        {
            Ball ball = balls[i];
            states[i] = new BallState { Id = ball.Id, Position = ball.Body.position, CanSwap = ball.CanSwap };
        }
        return states;
    }

    public void ApplyBallStates(BallState[] states)
    {
        removedReplicas.Clear();
        removedReplicas.AddRange(ballReplicas.Keys);
        foreach (BallState state in states)
        {
            removedReplicas.Remove(state.Id);
            if (!ballReplicas.TryGetValue(state.Id, out GameObject visual))
            {
                visual = CreateBallVisual(state.Position, state.CanSwap);
                ballReplicas.Add(state.Id, visual);
            }
            visual.transform.position = state.Position;
            if (!state.CanSwap)
                visual.GetComponentInChildren<Renderer>().sharedMaterial =
                    ballPrefab.GetComponentInChildren<Renderer>().sharedMaterial;
        }
        foreach (int id in removedReplicas)
        {
            Destroy(ballReplicas[id]);
            ballReplicas.Remove(id);
        }
    }

    public static decimal GetSwapBallValue(bool swapped) => swapped ? -SwapHitPoints : SwapHitPoints;

    protected override string GetStatusMessage() => FormatStatus(Controls.IsSwapped, SwapNotice);

    public static string FormatStatus(bool swapped, string notice)
    {
        string ballValue = $"White ball {GetSwapBallValue(swapped):+0;-0}";
        return notice == null
            ? $"Dodge {DodgePoints:+0.0;-0.0}  |  Hit {HitPoints:+0.0;-0.0}  |  {ballValue}"
            : $"{notice}  |  Next {ballValue}";
    }
}
