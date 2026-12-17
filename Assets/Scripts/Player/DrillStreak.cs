using UnityEngine;

/// One run only. Independent of the charger coin combo and battery protection.
[System.Serializable]
public sealed class DrillStreak
{
    [SerializeField, Range(4, 32)] private int target = 16;
    [SerializeField, Min(.25f)] private float boostSeconds = 3f;
    [SerializeField, Min(.25f)] private float coastSeconds = 1.5f;
    [SerializeField, Min(.1f)] private float coolingInterval = .4f;
    private float remaining, idle;
    public int Count { get; private set; }
    public bool Active => remaining > 0;
    public float Heat => Active ? 1f : (float)Count / target;
    public float Gauge => Active ? remaining / boostSeconds : Heat;

    public void Reset()
    {
        Count = 0;
        idle = remaining = 0;
    }

    public void Strike(bool destroyed, bool pristine)
    {
        if (Active) return;
        if (!destroyed)
        {
            Count = Mathf.Max(0, Count - 2);
            return;
        }
        if (!pristine) return;
        idle = coastSeconds;
        if (++Count < target) return;
        Count = 0;
        remaining = boostSeconds;
    }

    public void Tick(float seconds)
    {
        if (seconds <= 0) return;
        if (Active)
        {
            remaining -= seconds;
            if (remaining <= 0) Reset();
            return;
        }
        if (Count == 0) return;
        idle -= seconds;
        while (idle <= 0 && Count > 0)
        {
            Count--;
            idle += coolingInterval;
        }
    }
}
