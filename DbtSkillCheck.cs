using UnityEngine;

namespace DeadByTubbies;

internal sealed class DbtSkillCheck
{
    private const float Warning = 0.55f;
    private const float Sweep = 1.1f;
    private readonly System.Random _random = new();
    private float _start;
    private float _next;
    private float _resultUntil;

    internal bool Active { get; private set; }
    internal bool Struggle { get; private set; }
    internal float ZoneStart { get; private set; }
    internal float ZoneWidth { get; private set; }
    internal float GreatWidth { get; private set; }
    internal byte LastResult { get; private set; }

    internal bool Visible => Active && Time.time >= _start;

    internal bool ShowingResult => !Active && Time.time < _resultUntil;

    internal float Needle => Mathf.Clamp01((Time.time - _start) / Sweep) * 360f;

    internal void Tick(bool repairing, bool struggling)
    {
        float now = Time.time;
        if (!repairing && !struggling)
        {
            Active = false;
            _next = Mathf.Max(_next, now + 1.5f);
            return;
        }

        if (Active || now < _next)
        {
            return;
        }

        if (struggling)
        {
            Begin(true);
            return;
        }

        _next = now + 1f;
        if (_random.NextDouble() < 0.08)
        {
            Begin(false);
        }
    }

    internal byte? Resolve(bool pressed)
    {
        if (!Active || Time.time < _start)
        {
            return null;
        }

        float needle = Needle;
        if (!pressed && needle < 360f)
        {
            return null;
        }

        byte result = !pressed ? (byte)0
            : needle >= ZoneStart && needle <= ZoneStart + GreatWidth ? (byte)2
            : needle >= ZoneStart && needle <= ZoneStart + ZoneWidth ? (byte)1
            : (byte)0;
        Active = false;
        LastResult = result;
        _resultUntil = Time.time + 0.6f;
        _next = Time.time + (Struggle ? 2.5f + (float)_random.NextDouble() * 2.5f : 3f);
        DbtAudio.Play2D(result == 2 ? "skillcheck_great" : result == 1 ? "skillcheck_good" : "skillcheck_fail", 0.9f);
        return result;
    }

    internal void Cancel()
    {
        Active = false;
    }

    private void Begin(bool struggle)
    {
        Active = true;
        Struggle = struggle;
        _start = Time.time + Warning;
        ZoneWidth = struggle ? 38f : 46f;
        GreatWidth = struggle ? 0f : 10f;
        ZoneStart = 110f + (float)_random.NextDouble() * (330f - 110f - ZoneWidth);
        DbtAudio.Play2D("skillcheck_warn", 0.8f);
    }
}
