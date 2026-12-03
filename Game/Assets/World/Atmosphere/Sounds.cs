using System;
using System.Collections;
using UnityEngine;

public enum Sfx { Shot, Empty, Reload, Ricochet, Hit, Armor, Hurt, Death, Dodge, Stop, Rewind, Slow, Sacrifice, Pickup, Boss, Door, Paper, Creak }

// Все звуки синтезируются кодом: сторонних ассетов и лицензий нет.
public class Sounds : MonoBehaviour
{
    const int Rate = 22050;
    static Sounds instance;
    AudioSource rain, drone, tick, effects, wind, music, city;
    AudioClip bell, click, thunder, hover, press, windup;
    float nextThunder = 9f, nextToll = 22f;
    AudioClip[] clips;
    readonly System.Collections.Generic.Dictionary<string, AudioClip> ambient = new System.Collections.Generic.Dictionary<string, AudioClip>();
    Vector3 lastStep;
    float walked, nextCreak = 2f;

    public float Master { get => Get("vol_master", 0.8f); set => Set("vol_master", value); }
    public float Music { get => Get("vol_music", 0.5f); set => Set("vol_music", value); }
    public float Effects { get => Get("vol_effects", 0.8f); set => Set("vol_effects", value); }
    public float Ambience { get => Get("vol_ambience", 0.8f); set => Set("vol_ambience", value); }
    public float Hurry { get; set; } // 0..1: меню разгоняет часы перед переходом в игру

    static float Get(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
    static void Set(string key, float value) => PlayerPrefs.SetFloat(key, value);

    // Для игрового кода: молчит, если звуковой системы нет (тесты).
    public static void Play(Sfx sfx)
    {
        if (instance) instance.effects.PlayOneShot(instance.clips[(int)sfx], instance.Effects);
    }

    // Петли для источников в самой локации (часы, стекло под дождём, пламя, механизмы).
    public static AudioClip Ambient(string kind) => instance && instance.ambient.TryGetValue(kind, out var clip) ? clip : null;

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

        // Ветер: тихий шум с медленными порывами, целое число порывов на петлю.
        var gust = 0f;
        wind = Loop(Make("wind", 8f, t => (gust = gust * 0.985f + Noise() * 0.015f) * (1.1f + 0.8f * Wave(0.25f, t)) * 0.9f));
        // Тревожная музыка: четыре медленных аккорда в ре миноре и редкие ноты музыкальной шкатулки.
        var chords = new[] { new[] { 146.8f, 174.6f, 220f }, new[] { 116.5f, 146.8f, 174.6f }, new[] { 98f, 116.5f, 146.8f }, new[] { 110f, 138.6f, 164.8f } };
        var box = new[] { 587.3f, 0f, 698.5f, 0f, 0f, 523.3f, 0f, 0f, 466.2f, 0f, 587.3f, 0f, 0f, 554.4f, 0f, 0f };
        music = Loop(Make("music", 16f, t =>
        {
            var chord = chords[(int)(t / 4f) % 4];
            var swell = Mathf.Sin(Mathf.PI * (t % 4f) / 4f);
            var pad = (Wave(chord[0], t) + Wave(chord[1] * 1.003f, t) * 0.8f + Wave(chord[2] * 0.997f, t) * 0.6f) * swell * 0.05f;
            var note = box[(int)t % 16];
            var since = t % 1f;
            return pad + (note > 0 ? (Wave(note, t) + Wave(note * 2.01f, t) * 0.3f) * Mathf.Exp(-4.5f * since) * Mathf.Min(1f, since * 200f) * 0.05f : 0f);
        }));
        // Меню: дальний гул ночного города с редким цокотом копыт, гром и механические звуки кнопок.
        var murmur = 0f;
        city = Loop(Make("city", 8f, t =>
        {
            murmur = murmur * 0.996f + Noise() * 0.004f;
            var hoof = t > 2f && t < 5.5f && t % 0.62f % 0.17f < 0.012f && t % 0.62f < 0.2f;
            return murmur * 1.4f + (hoof ? Noise() * 0.07f * Mathf.Sin(Mathf.PI * (t - 2f) / 3.5f) : 0f);
        }));
        city.volume = 0;
        var rumble = 0f;
        thunder = Make("thunder", 5f, t => (rumble = rumble * 0.985f + Noise() * 0.015f) * 5f * Mathf.Min(1f, t * 3f) * Mathf.Exp(-0.8f * t) * (1f + 0.6f * Wave(2.1f, t)));
        hover = Make("hover", 0.07f, t => (Noise() * 0.5f + Wave(2300, t)) * Mathf.Exp(-110f * t) * 0.16f);
        press = Make("press", 0.22f, t => (Noise() * 0.6f + Wave(240, t) + Wave(1250, t) * 0.4f) * (Mathf.Exp(-45f * t) + (t > 0.09f ? 0.6f * Mathf.Exp(-60f * (t - 0.09f)) : 0f)) * 0.22f);
        windup = Make("windup", 1.2f, t => (t * (6f + 14f * t) % 1f < 0.09f ? Noise() * 0.6f + Wave(1700, t) * 0.4f : 0f) * (0.25f + 0.6f * t / 1.2f) * 0.3f);

        var drop = 0f;
        ambient["clock"] = Make("a-clock", 2f, t => t % 1f < 0.025f ? Wave(t < 1f ? 1500 : 1100, t) * (1f - t % 1f / 0.025f) * 0.5f : 0f);
        ambient["rain"] = Make("a-rain", 3f, t => (drop = random.NextDouble() < 0.002 ? 1f : drop * 0.965f) * Noise() * 0.5f + Noise() * 0.05f);
        var crackle = 0f;
        ambient["fire"] = Make("a-fire", 3f, t => (crackle = random.NextDouble() < 0.0006 ? 0.8f : crackle * 0.96f) * Noise() + Noise() * 0.012f);
        ambient["gears"] = Make("a-gears", 2f, t => (t % 0.25f < 0.012f ? Noise() * 0.4f : 0f) + Wave(70, t) * 0.07f);
        var moan = 0f;
        ambient["wind"] = Make("a-wind", 4f, t => (moan = moan * 0.97f + Noise() * 0.03f) * (1f + Wave(0.5f, t)) + Wave(180 + 20 * Wave(0.25f, t), t) * 0.015f);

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
            Make("door", 1.1f, t => (Wave(140 + 60 * Wave(2.3f, t) + 90 * t, t) > 0.55f ? 0.2f : 0f) * Mathf.Sin(Mathf.PI * t / 1.1f) * (0.6f + 0.4f * Noise())),
            Make("paper", 0.45f, t => Noise() * Mathf.Max(0, Wave(11, t)) * Mathf.Exp(-5f * t) * 0.16f),
            Make("creak", 0.3f, t => (Wave(96 + 130 * t, t) > 0.7f ? 0.12f : 0f) * Mathf.Sin(Mathf.PI * t / 0.3f) * (0.5f + 0.5f * Noise())),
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
        if (!main.Playing)
        {
            MenuMix();
            return;
        }
        city.volume = 0;
        var place = main.LoadedLocation;
        var outdoors = place == "London";
        var muffle = stopped ? 0.08f : 1f;
        rain.volume = (outdoors ? 0.6f : place == "Office" ? 0.2f : 0.08f) * Ambience * muffle;
        wind.volume = (outdoors ? 0.5f : place == "Cathedral" ? 0.35f : 0.14f) * Ambience * muffle;
        music.volume = Music * (stopped ? 0.15f : 0.9f);
        music.pitch = WorldClock.Rewinding ? -1.6f : TimeController.Slowed ? 0.6f : place == "Cathedral" ? 0.89f : 1f;
        drone.volume = Music * 0.5f * (stopped ? 0.2f : 1f);
        Creaks(place);
        drone.pitch = main.LoadedLocation == "Cathedral" ? 1.35f : TimeController.Slowed ? 0.7f : 1f;
        tick.volume = Ambience * (stopped ? 0f : 0.5f);
        tick.pitch = TimeController.Slowed ? 0.5f : 1f;
    }

    // Главное меню: дождь, ветер, город, тиканье, редкие гром и колокол.
    void MenuMix()
    {
        rain.volume = 0.55f * Ambience;
        wind.volume = 0.3f * Ambience;
        city.volume = 0.55f * Ambience;
        tick.volume = Ambience * (0.32f + 0.68f * Hurry);
        tick.pitch = 1f + Hurry * 1.6f;
        music.volume = Music * 0.75f;
        music.pitch = 1f;
        drone.volume = Music * 0.45f;
        drone.pitch = 1f;
        if (Time.unscaledTime > nextThunder)
        {
            nextThunder = Time.unscaledTime + UnityEngine.Random.Range(18f, 40f);
            effects.PlayOneShot(thunder, Ambience * UnityEngine.Random.Range(0.35f, 0.7f));
        }
        if (Time.unscaledTime > nextToll)
        {
            nextToll = Time.unscaledTime + UnityEngine.Random.Range(40f, 75f);
            effects.PlayOneShot(bell, Ambience * 0.3f);
        }
    }

    public void Hover() => effects.PlayOneShot(hover, Effects * 0.7f);
    public void Press() => effects.PlayOneShot(press, Effects);
    public void Windup() => effects.PlayOneShot(windup, Effects);

    // Скрип половиц под ногами там, где пол деревянный.
    void Creaks(string place)
    {
        var player = PlayerController.Current;
        if (!player || (place != "Office" && place != "Archive")) return;
        var moved = Vector3.Distance(player.transform.position, lastStep);
        lastStep = player.transform.position;
        if (moved > 1f) return; // телепорт
        walked += moved;
        if (walked < nextCreak) return;
        walked = 0;
        nextCreak = UnityEngine.Random.Range(1.5f, 4.5f);
        effects.pitch = 1f;
        effects.PlayOneShot(clips[(int)Sfx.Creak], Effects * UnityEngine.Random.Range(0.4f, 0.9f));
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
