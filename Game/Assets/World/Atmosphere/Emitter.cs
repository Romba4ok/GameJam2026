using UnityEngine;

// Звук, привязанный к месту: часы, дождь по стеклу, пламя, механизмы.
public class Emitter : MonoBehaviour
{
    public string kind = "clock";
    public float volume = 0.5f, range = 8f;
    AudioSource source;

    void Start()
    {
        var clip = Sounds.Ambient(kind);
        if (!clip || !Main.I) return;
        source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.outputAudioMixerGroup = Sounds.Place;
        source.loop = true;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 0.6f;
        source.maxDistance = range;
        source.volume = 0;
        source.time = Mathf.Repeat(transform.position.z * 0.37f, clip.length * 0.9f);
        source.Play();
    }

    void Update()
    {
        if (!source) return;
        source.volume = TimeController.Stopped || !Main.I.Playing ? 0f : volume;
        source.pitch = WorldClock.Rewinding ? -1.8f : TimeController.Slowed ? 0.55f : 1f;
    }
}
