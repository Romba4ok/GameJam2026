using System;
using System.Collections;
using UnityEngine;

public enum Sfx { Shot, Empty, Reload, Ricochet, Hit, Armor, Hurt, Death, Dodge, Stop, Rewind, Slow, Sacrifice, Pickup, Boss }

// Все звуки синтезируются кодом: сторонних ассетов и лицензий нет.
public class Sounds : MonoBehaviour
{
    const int Rate = 22050;
    static Sounds instance;
    AudioSource rain, drone, tick, effects;
    AudioClip bell, click;
    AudioClip[] clips;

    public float Master { get => Get("vol_master", 0.8f); set => Set("vol_master", value); }
    public float Music { get => Get("vol_music", 0.5f); set => Set("vol_music", value); }
    public float Effects { get => Get("vol_effects", 0.8f); set => Set("vol_effects", value); }

    static float Get(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
    static void Set(string key, float value) => PlayerPrefs.SetFloat(key, value);

    // Для игрового кода: молчит, если звуковой системы нет (тесты).
    public static void Play(Sfx sfx)
    {
        if (instance) instance.effects.PlayOneShot(instance.clips[(int)sfx], instance.Effects);
    }

    void Awake()
    {
        instance = this;
        var random = new System.Random(13);
        float Noise() => (float)random.NextDouble() * 2f - 1f;
        var low = 0f;
        rain = Loop(Make("rain", 3f, t => low = low * 0.7f + Noise() * 0.15f));
        drone = Loop(Make("drone", 4f, t => (Wave(55, t) + Wave(82.5f, t) * 0.6f + Wave(110.25f, t) * 0.2f) * 0.12f));
        tick = Loop(Make("tick", 1f, t => t < 0.02f ? Wave(1800, t) * (1 - t / 0.02f) * 0.25f : 0f));
        bell = Make("bell", 1.6f, t => (Wave(196, t) + Wave(392, t) * 0.5f + Wave(587, t) * 0.25f) * Mathf.Exp(-3f * t) * 0.25f);
        click = Make("click", 0.25f, t => Wave(660 + 900 * t, t) * Mathf.Exp(-14f * t) * 0.3f);

        AudioClip Hiss(string name, float seconds, float decay, float volume, float tone = 0f) =>
            Make(name, seconds, t => (Noise() * (tone > 0 ? 0.5f : 1f) + (tone > 0 ? Wave(tone, t) : 0f)) * Mathf.Exp(-decay * t) * volume);
        AudioClip Sweep(string name, float seconds, float from, float to, float volume) =>
            Make(name, seconds, t => Wave(from + (to - from) * t / (2f * seconds), t) * (1f - t / seconds) * volume);
        clips = new[]
        {
            Hiss("shot", 0.35f, 14f, 0.45f, 90f), Hiss("empty", 0.06f, 60f, 0.2f, 1200f), Hiss("reload", 0.18f, 22f, 0.2f, 500f),
            Sweep("ricochet", 0.3f, 2600f, 900f, 0.2f), Hiss("hit", 0.16f, 28f, 0.3f, 160f), Sweep("armor", 0.2f, 1400f, 1300f, 0.2f),
            Hiss("hurt", 0.3f, 12f, 0.3f, 110f), Hiss("death", 0.8f, 4f, 0.3f, 70f), Hiss("dodge", 0.2f, 14f, 0.12f),
            Sweep("stop", 0.9f, 900f, 60f, 0.35f), Sweep("rewind", 0.6f, 150f, 1500f, 0.25f), Sweep("slow", 0.7f, 500f, 120f, 0.25f),
            Sweep("sacrifice", 0.5f, 90f, 50f, 0.5f), Sweep("pickup", 0.35f, 700f, 1500f, 0.2f), Sweep("boss", 1.4f, 130f, 40f, 0.5f),
        };
        effects = gameObject.AddComponent<AudioSource>();
        effects.ignoreListenerPause = true;
    }

    static float Wave(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);

    static AudioClip Make(string name, float seconds, Func<float, float> sample)
    {
        var data = new float[(int)(Rate * seconds)];
        for (var i = 0; i < data.Length; i++) data[i] = sample(i / (float)Rate);
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    AudioSource Loop(AudioClip clip)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.Play();
        return source;
    }

    void Update()
    {
        var main = Main.I;
        var stopped = TimeController.Stopped;
        AudioListener.volume = Master;
        var outdoors = main.LoadedLocation == "London";
        rain.volume = (outdoors ? 0.6f : 0.12f) * Effects * (stopped ? 0.08f : 1f);
        drone.volume = Music * (stopped ? 0.2f : 1f);
        drone.pitch = main.LoadedLocation == "Cathedral" ? 1.35f : TimeController.Slowed ? 0.7f : 1f;
        tick.volume = Effects * (stopped ? 0f : 0.5f);
        tick.pitch = TimeController.Slowed ? 0.5f : 1f;
    }

    public void Click() => effects.PlayOneShot(click, Effects);

    public IEnumerator ThirteenBells()
    {
        for (var i = 0; i < 13; i++)
        {
            effects.PlayOneShot(bell, Effects);
            yield return new WaitForSecondsRealtime(0.55f);
        }
    }
}
