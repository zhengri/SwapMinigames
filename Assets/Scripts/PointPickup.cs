using UnityEngine;

public class PointPickup : MonoBehaviour
{
    [SerializeField] private int pointValue;
    [SerializeField] private bool swapsCharacters;

    public int PointValue => pointValue;

    private System.Func<Character, int, bool, Vector3, bool> collect;
    private bool collected;

    public void SetRound(PointCollectionRound owner)
    {
        collect = owner.TryCollect;
    }

    public void SetCollector(System.Func<Character, int, bool, Vector3, bool> collector) => collect = collector;

    private void OnTriggerEnter(Collider other)
    {
        if (collected || collect == null ||
            !other.TryGetComponent(out Character character))
            return;

        if (collect(character, pointValue, swapsCharacters, transform.position))
        {
            collected = true;
            Destroy(gameObject);
        }
    }
}
