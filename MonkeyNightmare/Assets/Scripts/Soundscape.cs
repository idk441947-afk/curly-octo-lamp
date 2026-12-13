using System;
using UnityEngine;

namespace Mines
{
    public enum Cue { Click, Denied, Pick, Crack, Break, Grab, Drop, Sell, Level, Secret, Roar,
        Heart, Scare, Threat, Chime, Step, Jump, Warp, Buy, Rustle }

    // Fixed voice budget. Spatial effects are mono samples, while three phase-
    // matched ambient stems fade between shelter, forest and the lower workings.
    public sealed class Soundscape : IDisposable
    {
        readonly AudioSource[] voices = new AudioSource[14], loops = new AudioSource[3];
        readonly AudioClip[] samples;
        readonly Transform root;
        int next;
        public Soundscape(Transform parent)
        {
            root = Art.Group(parent, "Acoustics", Vector3.zero);
            string[] keys = Enum.GetNames(typeof(Cue));
            samples = new AudioClip[keys.Length];
            for (int i = 0; i < keys.Length; i++) samples[i] = Resources.Load<AudioClip>("Audio/" + keys[i]);
            for (int i = 0; i < voices.Length; i++)
            {
                var s = Source("Echo " + i);
                s.minDistance = 1.4f;
                s.maxDistance = 28;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                voices[i] = s;
            }
            for (int i = 0; i < loops.Length; i++)
            {
                var s = Source("Undertone " + i);
                s.clip = Resources.Load<AudioClip>("Audio/Bed" + i);
                s.volume = 0;
                s.loop = true;
                s.Play();
                loops[i] = s;
            }
        }

        AudioSource Source(string label)
        {
            var s = Art.Group(root,label,Vector3.zero).gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0;
            return s;
        }
        public void Tick(bool sound, int depth, bool forest)
        {
            AudioListener.volume = sound ? .88f : 0;
            float below = Mathf.Clamp01(.21f * depth);
            float rate = Time.deltaTime * .22f;
            for (int i = 0; i < 3; i++)
            {
                float volume = i == 0 ? (1 - below) * (forest ? .06f : .19f)
                             : i == 1 ? (forest ? .29f : 0) : below * .31f;
                loops[i].volume = Mathf.MoveTowards(loops[i].volume, volume, rate);
            }
        }
        public void Play(Cue cue, Vector3 point, float volume, float pitch, bool positional)
        {
            var source = voices[next++ % voices.Length];
            source.Stop();
            source.clip = samples[(int)cue];
            source.transform.position = point;
            source.spatialBlend = positional ? 1 : 0;
            source.volume = Mathf.Clamp01(volume);
            source.pitch = Mathf.Clamp(pitch, .25f, 2.5f);
            source.Play();
        }
        public void Dispose()
        {
            AudioListener.volume = 1;
            if (root) UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
