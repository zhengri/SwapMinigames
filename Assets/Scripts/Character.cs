using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Character : MonoBehaviour
{
    [SerializeField] private float normalMoveSpeed = 11.5f;

    public decimal Points { get; private set; }

    private Rigidbody body;
    private Bounds arenaBounds;
    private Vector2 moveInput;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.freezeRotation = true;
    }

    public void SetArenaBounds(Bounds bounds)
    {
        arenaBounds = bounds;
        arenaBounds.Expand(new Vector3(-2f, 0f, -2f));
    }

    private void FixedUpdate()
    {
        Vector3 position = body.position;
        Vector3 movement = new Vector3(moveInput.x, 0f, moveInput.y);
        Vector3 target = position + movement * (normalMoveSpeed * Time.fixedDeltaTime);
        target.x = Mathf.Clamp(target.x, arenaBounds.min.x, arenaBounds.max.x);
        target.z = Mathf.Clamp(target.z, arenaBounds.min.z, arenaBounds.max.z);

        Vector3 velocity = (target - position) / Time.fixedDeltaTime;
        velocity.y = body.linearVelocity.y;
        body.linearVelocity = velocity;
    }

    public void SwapPositionWith(Character other)
    {
        Vector3 originalPosition = body.position;
        Vector3 originalVelocity = body.linearVelocity;
        body.position = other.body.position;
        body.linearVelocity = other.body.linearVelocity;
        other.body.position = originalPosition;
        other.body.linearVelocity = originalVelocity;
    }

    public void Move(Vector2 input)
    {
        moveInput = Vector2.ClampMagnitude(input, 1f);
    }

    public void AddPoints(decimal amount)
    {
        Points += amount;
    }
}
