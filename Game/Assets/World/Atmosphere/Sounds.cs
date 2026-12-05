using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

public enum Sfx { Shot, Empty, Reload, Ricochet, Hit, Armor, Hurt, Death, Dodge, Stop, Rewind, Slow, Sacrifice, Pickup, Boss, Door, Paper, Creak, BookOpen, BookClose, Metal, Mystic, CaseClosed, Pin, Thread, Toll, CycleEnd, CycleStop, CycleShatter, CycleRewind }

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
    // Темы меню, кабинета и Лондона (tools/music/make_music.py); в остальных локациях пока прежняя синтезированная.
    public static readonly string[] Themes = { "theme_menu", "theme_office", "theme_london" };
    readonly AudioSource[] themes = new AudioSource[3];
    float quietUntil; // после стука музыка молчит, чтобы стук и голос вели сцену
    Vector3 lastStep;
    float walked, nextCreak = 2f;

    // Группы AudioMixer: Master → Music и SFX, внутри SFX — Ambience. Ползунки двигают Master, Music и SFX.
    AudioMixer mixer;
    AudioMixerGroup musicGroup, sfxGroup, ambienceGroup;

    public float Master { get => Saved("MasterVolume", 0.8f); set => Store("MasterVolume", value); }
    public float Music { get => Saved("MusicVolume", 0.55f); set => Store("MusicVolume", value); }
    public float Effects { get => Saved("SFXVolume", 0.7f); set => Store("SFXVolume", value); }
    public float Hurry { get; set; } // 0..1: меню разгоняет часы перед переходом в игру

    // Выбранная игроком громкость с проверкой: в сохранённых настройках может оказаться что угодно.
    public static float Saved(string key, float fallback)
    {
        var value = PlayerPrefs.GetFloat(key, fallback);
        return float.IsNaN(value) ? fallback : Mathf.Clamp01(value);
    }

    // Линейная громкость в децибелы микшера; -80 дБ у Unity означает тишину.
    public static float Decibels(float volume) => volume > 0.0001f ? Mathf.Max(-80f, 20f * Mathf.Log10(volume)) : -80f;

    void Store(string key, float value)
    {
        PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
        ApplyVolumes();
    }

    public void ApplyVolumes()
    {
        if (!mixer) return;
        mixer.SetFloat("MasterVolume", Decibels(Master));
        mixer.SetFloat("MusicVolume", Decibels(Music));
        mixer.SetFloat("SFXVolume", Decibels(Effects));
        AudioListener.volume = Master > 0f ? 1f : 0f;
    }

    // В Awake значения микшера ещё перезаписываются начальным снимком, поэтому применяем здесь.
    void Start() => ApplyVolumes();

    // Группа для звуков, расставленных по локациям.
    public static AudioMixerGroup Place => instance ? instance.ambienceGroup : null;

    // Для игрового кода: молчит, если звуковой системы нет (тесты).
    public static void Play(Sfx sfx)
    {
        if (instance) instance.effects.PlayOneShot(instance.clips[(int)sfx]);
    }

    // Петли для источников в самой локации (часы, стекло под дождём, пламя, механизмы).
    public static AudioClip Ambient(string kind) => instance && instance.ambient.TryGetValue(kind, out var clip) ? clip : null;

    void Awake()
    {
        instance = this;
        mixer = Resources.Load<AudioMixer>("GameMixer");
        AudioMixerGroup Group(string name) => mixer ? Array.Find(mixer.FindMatchingGroups(name), g => g.name == name) : null;
        musicGroup = Group("Music");
        sfxGroup = Group("SFX");
        ambienceGroup = Group("Ambience");
        var random = new System.Random(13);
        float Noise() => (float)random.NextDouble() * 2f - 1f;
        var low = 0f;
        rain = Loop(Make("rain", 3f, t => low = low * 0.7f + Noise() * 0.15f), ambienceGroup);
        drone = Loop(Make("drone", 4f, t => (Wave(55, t) + Wave(82.5f, t) * 0.6f + Wave(110.25f, t) * 0.2f) * 0.12f), musicGroup);
        tick = Loop(Make("tick", 1f, t => t < 0.02f ? Wave(1800, t) * (1 - t / 0.02f) * 0.25f : 0f), ambienceGroup);
        bell = Make("bell", 1.6f, t => (Wave(196, t) + Wave(392, t) * 0.5f + Wave(587, t) * 0.25f) * Mathf.Exp(-3f * t) * 0.25f);
        click = Make("click", 0.25f, t => Wave(660 + 900 * t, t) * Mathf.Exp(-14f * t) * 0.3f);

        // Ветер: тихий шум с медленными порывами, целое число порывов на петлю.
        var gust = 0f;
        wind = Loop(Make("wind", 8f, t => (gust = gust * 0.985f + Noise() * 0.015f) * (1.1f + 0.8f * Wave(0.25f, t)) * 0.9f), ambienceGroup);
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
        }), musicGroup);
        // Меню: дальний гул ночного города с редким цокотом копыт, гром и механические звуки кнопок.
        var murmur = 0f;
        city = Loop(Make("city", 8f, t =>
        {
            murmur = murmur * 0.996f + Noise() * 0.004f;
            var hoof = t > 2f && t < 5.5f && t % 0.62f % 0.17f < 0.012f && t % 0.62f < 0.2f;
            return murmur * 1.4f + (hoof ? Noise() * 0.07f * Mathf.Sin(Mathf.PI * (t - 2f) / 3.5f) : 0f);
        }), ambienceGroup);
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
            // Инвентарь: скрип кожи с шелестом, мягкий хлопок обложки, звон ключа и тихий аккорд магии.
            Make("book-open", 0.55f, t => (Wave(70 + 45 * t, t) > 0.8f ? 0.07f : 0f) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t / 0.3f)) + Noise() * 0.11f * Mathf.Max(0, Wave(7, t)) * Mathf.Exp(-4f * t)),
            Make("book-close", 0.35f, t => (Wave(85, t) * 0.8f + Noise() * 0.4f) * Mathf.Exp(-17f * t) * 0.35f),
            Make("metal", 0.35f, t => (Wave(2140, t) + Wave(3170, t) * 0.6f + Wave(4490, t) * 0.3f) * Mathf.Exp(-17f * t) * 0.09f),
            Make("mystic", 0.9f, t => (Wave(523.3f, t) + Wave(785.9f, t) * 0.7f + Wave(1052f, t) * 0.4f) * Mathf.Sin(Mathf.PI * t / 0.9f) * Mathf.Exp(-2f * t) * 0.09f),
            // Дело закрыто: глухой удар печати и две низкие ноты.
            Make("case-closed", 1.4f, t => (t < 0.06f ? Noise() * (1f - t / 0.06f) * 0.3f : 0f) + Wave(293.7f, t) * Mathf.Exp(-3f * t) * 0.12f
                + (t > 0.22f ? (Wave(440f, t) + Wave(880f, t) * 0.25f) * Mathf.Exp(-3f * (t - 0.22f)) * Mathf.Min(1f, (t - 0.22f) * 60f) * 0.12f : 0f)),
            // Доска: укол кнопки, натянутая нить и удар колокола на верный вывод.
            Make("pin", 0.12f, t => (Noise() * 0.5f + Wave(900, t)) * Mathf.Exp(-60f * t) * 0.25f),
            Make("thread", 0.35f, t => (Wave(176 + 50 * Mathf.Exp(-25f * t), t) + Wave(358, t) * 0.4f) * Mathf.Exp(-11f * t) * 0.2f),
            bell,
            // «Время истекло»: удары сердца и замедляющееся тиканье; глухая остановка механизма с гулом; треск и звон бронзы; завод и обратный ход.
            Make("cycle-end", 1.2f, t => Wave(54, t) * (Struck(t, 0.05f, 20) + Struck(t, 0.27f, 22) * 0.7f + Struck(t, 0.78f, 20) + Struck(t, 1f, 22) * 0.6f) * 0.4f
                + Wave(1800, t) * (Struck(t, 0, 180) + Struck(t, 0.2f, 180) + Struck(t, 0.48f, 180) + Struck(t, 0.88f, 180)) * 0.22f),
            Make("cycle-stop", 1.4f, t => (Noise() * 0.35f + Wave(950, t) * 0.4f) * Struck(t, 0, 40) + Wave(62, t) * Struck(t, 0, 5) * 0.45f + Wave(46.5f, t) * Mathf.Sin(Mathf.PI * t / 1.4f) * 0.14f),
            Make("cycle-shatter", 1.6f, t => Noise() * (Struck(t, 0, 55) + Struck(t, 0.05f, 70) * 0.7f + Struck(t, 0.13f, 45) * 0.5f + Struck(t, 0.27f, 80) * 0.25f) * 0.4f
                + (Wave(733, t) + Wave(1181, t) * 0.6f + Wave(1907, t) * 0.35f) * Mathf.Exp(-3.2f * t) * 0.08f),
            Make("cycle-rewind", 1.8f, t => ((t * (5f + 8f * t) % 1f < 0.1f ? Noise() * 0.35f + Wave(1500, t) * 0.35f : 0f) * (0.3f + 0.5f * t / 1.8f)
                + Wave(70f + 55f * t, t) * 0.07f + Wave(180f + 190f * t, t) * t * t * 0.035f + Wave(784, t) * Struck(t, 1.45f, 7) * 0.12f) * Mathf.Min(1f, (1.8f - t) * 6f)),
        };
        for (var i = 0; i < Themes.Length; i++)
        {
            themes[i] = gameObject.AddComponent<AudioSource>();
            themes[i].outputAudioMixerGroup = musicGroup;
            themes[i].clip = Resources.Load<AudioClip>("Music/" + Themes[i]);
            themes[i].loop = true;
            themes[i].playOnAwake = false;
            themes[i].volume = 0;
        }
        effects = gameObject.AddComponent<AudioSource>();
        effects.outputAudioMixerGroup = sfxGroup;
        effects.ignoreListenerPause = true;
    }

    static float Wave(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);
    static float Struck(float t, float at, float decay) => t < at ? 0f : Mathf.Exp(-decay * (t - at)); // затухающий удар в миг at

    static AudioClip Make(string name, float seconds, Func<float, float> sample)
    {
        var data = new float[(int)(Rate * seconds)];
        for (var i = 0; i < data.Length; i++) data[i] = sample(i / (float)Rate);
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    AudioSource Loop(AudioClip clip, AudioMixerGroup group)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = group;
        source.clip = clip;
        source.loop = true;
        source.Play();
        return source;
    }

    float hush; // 1 — экран «Время истекло»: мир стих и замер, звучит только сам экран

    void Update()
    {
        var main = Main.I;
        var stopped = TimeController.Stopped;
        hush = Mathf.MoveTowards(hush, main.UI.Panel == "death" ? 1f : 0f, Time.unscaledDeltaTime / ExpiredLayout.WorldStops);
        AudioListener.pause = hush >= 1f; // эффекты ignoreListenerPause, замолкает всё остальное, включая источники локации
        if (!main.Playing)
        {
            MenuMix();
            Theme(0, 0.85f);
            return;
        }
        city.volume = 0;
        var place = main.LoadedLocation;
        var outdoors = place == "London";
        var muffle = stopped ? 0.08f : 1f;
        rain.volume = (outdoors ? 0.6f : place == "Office" ? 0.2f : 0.08f) * muffle;
        wind.volume = (outdoors ? 0.5f : place == "Cathedral" ? 0.35f : 0.14f) * muffle;
        music.volume = stopped ? 0.15f : 0.9f;
        music.pitch = WorldClock.Rewinding ? -1.6f : TimeController.Slowed ? 0.6f : place == "Cathedral" ? 0.89f : 1f;
        drone.volume = stopped ? 0.1f : 0.5f;
        Creaks(place);
        drone.pitch = main.LoadedLocation == "Cathedral" ? 1.35f : TimeController.Slowed ? 0.7f : 1f;
        tick.volume = stopped ? 0f : 0.5f;
        tick.pitch = TimeController.Slowed ? 0.5f : 1f;
        var theme = place == "Office" ? 1 : place == "London" ? 2 : -1;
        if (theme >= 0) music.volume = 0; // тема вместо прежней синтезированной музыки
        var level = place == "Office" ? 0.65f : 0.8f;
        var panel = main.UI.Panel;
        if (main.UI.CutsceneId == "palm" || Time.unscaledTime < quietUntil) level = 0;
        else if (panel == "sync") level *= 0.15f; // слышен колокол
        else if (panel != "") level *= 0.5f;
        if (stopped) level *= 0.15f;
        Theme(theme, level * (1f - hush));
        foreach (var loop in new[] { rain, wind, music, drone, tick }) loop.volume *= 1f - hush;
    }

    // Плавный переход между темами; умолкшая встаёт на паузу и продолжает с того же места.
    void Theme(int wanted, float level)
    {
        for (var i = 0; i < themes.Length; i++)
        {
            var source = themes[i];
            if (!source.clip) continue;
            var target = i == wanted ? level : 0f;
            source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * (target < source.volume ? 0.9f : 0.35f));
            if (source.volume > 0 && !source.isPlaying) { source.UnPause(); if (!source.isPlaying) source.Play(); Debug.Log("МУЗЫКА: " + source.clip.name); }
            else if (source.volume <= 0 && source.isPlaying) source.Pause();
        }
    }

    // Главное меню: дождь, ветер, город, тиканье, редкие гром и колокол.
    void MenuMix()
    {
        rain.volume = 0.55f;
        wind.volume = 0.3f;
        city.volume = 0.55f;
        tick.volume = 0.32f + 0.68f * Hurry;
        tick.pitch = 1f + Hurry * 1.6f;
        music.volume = themes[0].clip ? 0f : 0.75f;
        music.pitch = 1f;
        drone.volume = 0.45f;
        drone.pitch = 1f;
        if (Time.unscaledTime > nextThunder)
        {
            nextThunder = Time.unscaledTime + UnityEngine.Random.Range(18f, 40f);
            effects.PlayOneShot(thunder, UnityEngine.Random.Range(0.35f, 0.7f));
        }
        if (Time.unscaledTime > nextToll)
        {
            nextToll = Time.unscaledTime + UnityEngine.Random.Range(40f, 75f);
            effects.PlayOneShot(bell, 0.3f);
        }
    }

    public void Hover() => effects.PlayOneShot(hover, 0.7f);
    public void Press() => effects.PlayOneShot(press);
    public void Windup() => effects.PlayOneShot(windup);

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
        effects.PlayOneShot(clips[(int)Sfx.Creak], UnityEngine.Random.Range(0.4f, 0.9f));
    }

    public void Click() => effects.PlayOneShot(click);

    // Сюжетные звуки. Каждый сопровождается надписью на экране: головоломки проходимы без звука.
    public static void Bell(float volume = 1f)
    {
        if (instance) instance.effects.PlayOneShot(instance.bell, volume);
    }

    public static void Knock()
    {
        if (!instance) return;
        instance.quietUntil = Time.unscaledTime + 6f;
        instance.StartCoroutine(instance.Knocks());
    }

    IEnumerator Knocks()
    {
        for (var i = 0; i < 3; i++)
        {
            effects.pitch = 0.7f;
            effects.PlayOneShot(clips[(int)Sfx.Door], 0.9f);
            yield return new WaitForSecondsRealtime(0.32f);
        }
        effects.pitch = 1f;
    }

    public IEnumerator ThirteenBells()
    {
        for (var i = 0; i < 13; i++)
        {
            effects.PlayOneShot(bell);
            yield return new WaitForSecondsRealtime(0.55f);
        }
    }
}
