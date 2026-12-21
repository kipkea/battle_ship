using UnityEngine;

namespace Battleship.Visuals
{
    /// <summary>
    /// Generates simple procedural sound effects at runtime so no external audio files are needed.
    /// </summary>
    public class ProceduralSoundManager : MonoBehaviour
    {
        public bool Muted { get; set; }

        private AudioSource _source;
        private AudioClip _clickClip;
        private AudioClip _cannonClip;
        private AudioClip _splashClip;
        private AudioClip _hitClip;
        private AudioClip _sunkClip;

        private void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.volume = 0.55f;

            _clickClip = CreateToneClip("Click", 0.05f, 720f, 520f, false);
            _cannonClip = CreateNoiseBurstClip("Cannon", 0.16f, 180f, 0.85f);
            _splashClip = CreateNoiseBurstClip("Splash", 0.28f, 900f, 0.55f);
            _hitClip = CreateNoiseBurstClip("Hit", 0.35f, 120f, 1.0f);
            _sunkClip = CreateToneClip("Sunk", 0.55f, 440f, 140f, true);
        }

        public void PlayClick() => Play(_clickClip, 0.45f);
        public void PlayCannon() => Play(_cannonClip, 0.55f);
        public void PlaySplash() => Play(_splashClip, 0.50f);
        public void PlayHit() => Play(_hitClip, 0.75f);
        public void PlaySunk() => Play(_sunkClip, 0.80f);

        private void Play(AudioClip clip, float vol)
        {
            if (Muted || _source == null || clip == null) return;
            _source.PlayOneShot(clip, vol);
        }

        private AudioClip CreateToneClip(string name, float duration, float startFreq, float endFreq, bool addNoise)
        {
            int sampleRate = 22050;
            int samples = Mathf.Max(1, (int)(sampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += (2f * Mathf.PI * freq) / sampleRate;
                float env = 1f - t;
                float sample = Mathf.Sin(phase) * env;
                if (addNoise)
                    sample += (Random.value * 2f - 1f) * 0.25f * env;
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateNoiseBurstClip(string name, float duration, float lowToneHz, float punch)
        {
            int sampleRate = 22050;
            int samples = Mathf.Max(1, (int)(sampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float env = Mathf.Pow(1f - t, 1.8f);
                phase += (2f * Mathf.PI * lowToneHz * (1f - 0.5f * t)) / sampleRate;
                float noise = (Random.value * 2f - 1f) * 0.65f;
                float thump = Mathf.Sin(phase) * 0.55f;
                data[i] = Mathf.Clamp((noise + thump) * env * punch, -1f, 1f);
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
