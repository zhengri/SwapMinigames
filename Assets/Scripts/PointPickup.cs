using UnityEngine;

public class PointPickup : MonoBehaviour
{
    [SerializeField] private int pointValue = 1;

    private void OnTriggerEnter(Collider other)
    {
        Character character = other.GetComponent<Character>();

        if (character == null)
            return;

        character.AddPoints(pointValue);

        Destroy(gameObject);
    }
}