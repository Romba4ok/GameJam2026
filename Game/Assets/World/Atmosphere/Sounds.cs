using System;
using System.Collections;
using UnityEngine;

// Все звуки синтезируются кодом: сторонних ассетов и лицензий нет.
public class Sounds : MonoBehaviour
{
    const int Rate = 22050;
    AudioSource rain, drone, tick, effects;
    AudioClip bell, click;

    public float Master { get => Get("vol_master", 0.8f); set => Set("vol_master", value); }
    public float Music { get => Get("vol_music", 0.5f); set => Set("vol_music", value); }
    public float Effects { get => Get("vol_effects", 0.8f); set => Set("vol_effects", value); }

    static float Get(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
    static void Set(string key, float value) => PlayerPrefs.SetFloat(key, value);

    void Awake()
    {
        var random = new System.Random(13);
        var low = 0f;
        rain = Loop(Make("rain", 3f, t => low = low * 0.7f + ((float)random.NextDouble() - 0.5f) * 0.3f));
        drone = Loop(Make("drone", 4f, t => (Wave(55, t) + Wave(82.5f, t) * 0.6f + Wave(110.25f, t) * 0.2f) * 0.12f));
        tick = Loop(Make("tick", 1f, t => t < 0.02f ? Wave(1800, t) * (1 - t / 0.02f) * 0.25f : 0f));
        bell = Make("bell", 1.6f, t => (Wave(196, t) + Wave(392, t) * 0.5f + Wave(587, t) * 0.25f) * Mathf.Exp(-3f * t) * 0.25f);
        click = Make("click", 0.25f, t => Wave(660 + 900 * t, t) * Mathf.Exp(-14f * t) * 0.3f);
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
        var stopped = main.TimeStopped;
        AudioListener.volume = Master;
        var outdoors = main.LoadedLocation == "London";
        rain.volume = (outdoors ? 0.6f : 0.12f) * Effects * (stopped ? 0.08f : 1f);
        drone.volume = Music * (stopped ? 0.2f : 1f);
        drone.pitch = main.LoadedLocation == "Cathedral" ? 1.35f : 1f;
        tick.volume = Effects * (stopped ? 0f : 0.5f);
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
