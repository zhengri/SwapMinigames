using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public Character ControlledCharacter { get; private set; }

    private Vector2 moveInput;
    private bool canMove;

    public void SetCharacter(Character character)
    {
        ControlledCharacter = character;
    }

    public void SetMovementEnabled(bool enabled)
    {
        canMove = enabled;
        ApplyMovement();
    }

    public void ApplyMovement()
    {
        if (ControlledCharacter != null)
            ControlledCharacter.Move(canMove ? moveInput : Vector2.zero);
    }

    public void OnMove(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
        ApplyMovement();
    }
}
