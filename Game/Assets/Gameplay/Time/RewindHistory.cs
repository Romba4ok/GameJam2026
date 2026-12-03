using System;
using System.Collections.Generic;
using UnityEngine;

// Снимки персонажа 20 раз в секунду. Хранится не дольше самой глубокой перемотки.
public class RewindHistory
{
    public struct Sample
    {
        public float age;
        public Vector3 position, velocity;
        public Quaternion rotation;
        public float health, sacrificed; // sacrificed: сколько здоровья отдано добровольно к этому моменту
    }

    public const float Interval = 0.05f;
    const float Keep = 8.5f;
    readonly List<Sample> samples = new List<Sample>(); // от старых к новым
    float wait;

    public int Count => samples.Count;

    public void Tick(float dt, Func<Sample> capture)
    {
        for (var i = 0; i < samples.Count; i++)
        {
            var s = samples[i];
            s.age += dt;
            samples[i] = s;
        }
        samples.RemoveAll(s => s.age > Keep);
        wait -= dt;
        if (wait > 0) return;
        wait = Interval;
        samples.Add(capture());
    }

    // Самый давний снимок в пределах глубины, в котором персонажу есть место.
    public bool Find(float depth, Func<Vector3, bool> fits, out Sample found)
    {
        foreach (var s in samples)
        {
            if (s.age > depth + Interval || s.age < 0.2f || !fits(s.position)) continue;
            found = s;
            return true;
        }
        found = default;
        return false;
    }

    public void Clear()
    {
        samples.Clear();
        wait = 0;
    }
}
