using UnityEngine;

public abstract class DebuffData : ScriptableObject
{
    [Header("General")]
    public string debuffName;
    public Sprite icon;

    [Min(0)]
    public float duration = 5f;

    public abstract void Apply(DebuffContext context);

    public abstract void Remove(DebuffContext context);
}