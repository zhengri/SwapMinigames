using UnityEngine;

public class DebuffContext
{
    public GameObject Target { get; }

    public DebuffContext(GameObject target)
    {
        Target = target;
    }
}
