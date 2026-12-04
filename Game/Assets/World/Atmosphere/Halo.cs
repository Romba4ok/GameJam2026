using System.Collections.Generic;
using UnityEngine;

// Метка «этот свет идёт от вещи»: вокруг него в тумане висит сияние (рисует Lamps).
[RequireComponent(typeof(Light))]
public class Halo : MonoBehaviour
{
    public static readonly List<Halo> All = new List<Halo>();
    public Light Lamp { get; private set; }

    void OnEnable()
    {
        Lamp = GetComponent<Light>();
        All.Add(this);
    }

    void OnDisable() => All.Remove(this);
}
