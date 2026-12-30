using System;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// All prototype audio, synthesised when the game starts. Nothing is sampled, so there is no
    /// licence to track. Recorded sounds replace these in the vertical slice.
    /// </summary>
    public sealed class Sound : MonoBehaviour
    {
        private const int Rate = 22050;

        private AudioSource effects, loop, music;
        private AudioClip[] impacts;
        private AudioClip pick, wrong, chime, fanfare, build;

        public void Initialise()
        {
            effects = gameObject.AddComponent<AudioSource>();
            loop = gameObject.AddComponent<AudioSource>();
            music = gameObject.AddComponent<AudioSource>();

            impacts = new AudioClip[MaterialKinds.Count];
            impacts[(int)MaterialKind.Wood] = Strike("Wood", 0.22f, 26f, 0.35f, 210f, 470f, 830f);
            impacts[(int)MaterialKind.Metal] = Strike("Metal", 0.9f, 6f, 0.1f, 523f, 1187f, 1993f, 2741f);
            impacts[(int)MaterialKind.Glass] = Strike("Glass", 0.6f, 10f, 0.2f, 2093f, 3271f, 4519f, 5333f);
            impacts[(int)MaterialKind.Concrete] = Strike("Concrete", 0.35f, 16f, 0.8f, 82f, 131f);
            pick = Notes("Pick", 0.05f, 0.12f, 523f, 784f);
            wrong = Notes("Wrong", 0.1f, 0.18f, 233f, 185f);
            chime = Notes("Chime", 0.07f, 0.5f, 659f, 784f, 988f);
            fanfare = Notes("Fanfare", 0.13f, 1.4f, 392f, 523f, 659f, 784f, 1047f);
            build = Strike("Build", 0.12f, 40f, 0.5f, 320f, 610f);

            loop.clip = Machine();
            loop.loop = true;
            music.clip = Music();
            music.loop = true;
            ApplySettings();
        }

        public void ApplySettings()
        {
            effects.volume = loop.volume = GameSettings.Effects / 10f;
            music.volume = GameSettings.Music * 0.05f;
            if (GameSettings.Music > 0 && !music.isPlaying) music.Play();
            else if (GameSettings.Music == 0) music.Stop();
        }

        /// <summary>A quiet tap for buttons.</summary>
        public void Tap() => Play(build, 0.25f);
        public void Pick() => Play(pick, 0.5f);
        public void Wrong() => Play(wrong, 0.6f);
        public void Chime() => Play(chime, 0.5f);
        public void Fanfare() => Play(fanfare, 0.7f);
        public void Build() => Play(build, 0.45f);
        public void Impact(MaterialKind kind, float strength) => Play(impacts[(int)kind], Mathf.Clamp01(strength));

        public void SetMachine(bool running)
        {
            if (running && !loop.isPlaying) loop.Play();
            else if (!running) loop.Stop();
        }

        private void Play(AudioClip clip, float volume)
        {
            // A small pitch change keeps repeated sounds from feeling mechanical.
            effects.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
            effects.PlayOneShot(clip, volume);
        }

        private static AudioClip Clip(string name, float seconds, Func<int, float, float> sample)
        {
            var data = new float[(int)(Rate * seconds)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(sample(i, (float)i / Rate), -1f, 1f);
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip Strike(string name, float seconds, float decay, float noise, params float[] partials)
        {
            var random = new System.Random(7);
            float low = 0f;
            return Clip(name, seconds, (i, t) =>
            {
                float tone = 0f;
                for (int p = 0; p < partials.Length; p++)
                    tone += Mathf.Sin(2f * Mathf.PI * partials[p] * t) * Mathf.Exp(-decay * (1f + p * 0.5f) * t) / (p + 1.5f);
                low += ((float)random.NextDouble() * 2f - 1f - low) * 0.35f;
                float fadeOut = Mathf.Clamp01((seconds - t) * 60f);
                return (tone * (1f - noise * 0.5f) + low * noise * Mathf.Exp(-decay * 1.6f * t)) * fadeOut * 0.8f;
            });
        }

        private static AudioClip Notes(string name, float step, float tail, params float[] pitches)
        {
            float seconds = step * pitches.Length + tail;
            return Clip(name, seconds, (i, t) =>
            {
                float sum = 0f;
                for (int n = 0; n < pitches.Length; n++) sum += Bell(pitches[n], t - n * step, 5f);
                return sum * 0.35f * Mathf.Clamp01((seconds - t) * 40f);
            });
        }

        private static float Bell(float pitch, float t, float decay)
        {
            if (t < 0f) return 0f;
            float attack = Mathf.Clamp01(t * 200f);
            float phase = 2f * Mathf.PI * pitch * t;
            return attack * Mathf.Exp(-decay * t) * (Mathf.Sin(phase) + 0.3f * Mathf.Sin(2f * phase) + 0.1f * Mathf.Sin(3f * phase));
        }

        private static AudioClip Machine()
        {
            // Whole cycles per second, so the one-second loop has no click.
            return Clip("Machine", 1f, (i, t) =>
            {
                float hum = Mathf.Sin(2f * Mathf.PI * 70f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 140f * t);
                float chug = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 8f * t);
                return hum * chug * 0.22f;
            });
        }

        private static AudioClip Music()
        {
            // Four calm bars: C, Am, F, G. Soft chords with a sparse melody that wraps around the loop.
            const float bar = 4f;
            float[][] chords =
            {
                new[] { 130.8f, 164.8f, 196.0f }, new[] { 110.0f, 130.8f, 164.8f },
                new[] { 87.3f, 130.8f, 174.6f }, new[] { 98.0f, 146.8f, 196.0f }
            };
            (float at, float pitch)[] melody =
            {
                (0f, 659.3f), (1.5f, 784f), (3f, 523.3f), (4f, 659.3f), (6f, 440f), (8f, 523.3f),
                (9.5f, 698.5f), (11f, 659.3f), (12f, 587.3f), (14f, 493.9f)
            };
            float length = bar * chords.Length;
            return Clip("Music", length, (i, t) =>
            {
                int index = (int)(t / bar) % chords.Length;
                float inBar = t - index * bar;
                float swell = Mathf.Sin(Mathf.PI * inBar / bar);
                float sum = 0f;
                foreach (float pitch in chords[index]) sum += Mathf.Sin(2f * Mathf.PI * pitch * t) * 0.16f * swell;
                foreach ((float at, float pitch) in melody) sum += Bell(pitch, Mathf.Repeat(t - at, length), 1.8f) * 0.16f;
                return sum;
            });
        }
    }
}
