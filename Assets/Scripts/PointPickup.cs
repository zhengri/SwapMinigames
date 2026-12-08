using UnityEngine;

public class PointPickup : MonoBehaviour
{
    [SerializeField] private int pointValue;
    [SerializeField] private bool swapsCharacters;

    public int PointValue => pointValue;

    private PointCollectionRound round;
    private bool collected;

    public void SetRound(PointCollectionRound owner)
    {
        round = owner;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected || round == null ||
            !other.TryGetComponent(out Character character))
            return;

        if (round.TryCollect(character, pointValue, swapsCharacters, transform.position))
        {
            collected = true;
            Destroy(gameObject);
        }
    }
}
