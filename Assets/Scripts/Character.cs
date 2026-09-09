using UnityEngine;

public class Character : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 9f;

    private Vector2 moveInput;

    public int points = 0;

    private void Update()
    {
        Vector3 movement = new Vector3(
            moveInput.x,
            0f,
            moveInput.y
        );

        transform.position += movement * moveSpeed * Time.deltaTime;
    }

    public void Move(Vector2 input)
    {
        // Store the current movement input
        moveInput = input;
    }

    public void Jump()
    {
        Debug.Log(name + " jumped!");

        // Your jump code goes here.
    }

    public void Attack()
    {
        Debug.Log(name + " attacked!");

        // Your attack code goes here.
    }
    public void StopMoving()
    {
        moveInput = Vector2.zero;
    }
    public void AddPoints(int amount)
    {
        points += amount;

        Debug.Log(
            gameObject.name +
            " gained " +
            amount +
            " points. Total: " +
            points
        );
    }
}