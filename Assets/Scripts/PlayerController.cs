using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class PlayerController : MonoBehaviour
{
    [Header("Camera Follow")]
    [SerializeField]
    private Vector3 cameraOffset =
        new Vector3(0f, 5f, -8f);

    [Header("UI")]
    [SerializeField] private TMP_Text pointsText;

    public Character ControlledCharacter { get; private set; }

    private Camera playerCamera;

    private void Awake()
    {
        playerCamera = GetComponent<Camera>();

        if (playerCamera == null)
        {
            Debug.LogError(
                "No Camera component found on PlayerInput!"
            );
        }
    }

    private void Update()
    {
        UpdatePointsUI();
    }

    private void LateUpdate()
    {
        if (ControlledCharacter == null ||
            playerCamera == null)
            return;

        Transform target =
            ControlledCharacter.transform;

        playerCamera.transform.position =
            target.position + cameraOffset;

        playerCamera.transform.LookAt(target);
    }

    public void SetCharacter(Character character)
    {
        if (ControlledCharacter != null)
        {
            ControlledCharacter.StopMoving();
        }

        ControlledCharacter = character;

        UpdatePointsUI();

        Debug.Log(
            gameObject.name +
            " now controls " +
            character.gameObject.name
        );
    }

    private void UpdatePointsUI()
    {
        if (ControlledCharacter == null)
            return;

        if (pointsText == null)
            return;

        pointsText.text =
            "Points: " +
            ControlledCharacter.points;
    }

    public void OnMove(
        InputAction.CallbackContext context
    )
    {
        if (ControlledCharacter == null)
            return;

        Vector2 input =
            context.ReadValue<Vector2>();

        ControlledCharacter.Move(input);
    }

    public void OnJump(
        InputAction.CallbackContext context
    )
    {
        if (!context.performed)
            return;

        if (ControlledCharacter == null)
            return;

        ControlledCharacter.Jump();
    }

    public void OnAttack(
        InputAction.CallbackContext context
    )
    {
        if (!context.performed)
            return;

        if (ControlledCharacter == null)
            return;

        ControlledCharacter.Attack();
    }
}