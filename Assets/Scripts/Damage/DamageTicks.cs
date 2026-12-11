using UnityEngine;

// The 0.5 s ticks of damage over time and hazard zones. A tick falls at the end of each interval, the one on the last
// moment included, so a 4 s effect ticks 8 times. Damage over time that ends between ticks also deals the share of a
// tick it lasted (Remainder), so its damage follows its duration.
public struct DamageTicks
{
    public const float Interval = 0.5f;
    // Absorbs float error, so the tick on the last moment isn't lost.
    private const float Tolerance = 1e-3f;

    private float sinceTick;

    // The ticks that fall in the next delta seconds, of which only timeLeft still count.
    public int Advance(float delta, float timeLeft)
    {
        sinceTick += Mathf.Clamp(timeLeft, 0f, delta);
        int due = 0;
        for (; sinceTick >= Interval - Tolerance; due++)
            sinceTick -= Interval;
        return due;
    }

    // The share of a tick passed since the last one, for when it ends: 0.25 s is half a tick.
    public float Remainder() => sinceTick > Tolerance ? sinceTick / Interval : 0f;
}
