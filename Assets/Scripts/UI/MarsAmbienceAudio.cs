using UnityEngine;

namespace MarsOutpost.UI
{
    /// <summary>
    /// Synthesizes authentic live Martian atmosphere audio (no music):
    /// - Continuous thin low-pressure Martian wind gusts across Jezero Crater
    /// - Heavier dust-storm sand hiss during storms
    /// - Subtle pressurized spacesuit helmet O2 circulation hum so players feel on Mars
    /// </summary>
    public class MarsAmbienceAudio : MonoBehaviour
    {
        private AudioSource _windSrc;
        private AudioSource _stormSrc;
        private AudioSource _helmetSrc;
        private float _targetDust;
        private float _currentDust;
        private bool _radiationAlert;

        private void Awake()
        {
            _windSrc = CreateLoopSource("MarsWindLoop", CreateMarsWindClip(), 0.24f);
            _stormSrc = CreateLoopSource("MarsStormLoop", CreateDustStormClip(), 0.02f);
            _helmetSrc = CreateLoopSource("HelmetO2Loop", CreateHelmetHumClip(), 0.08f);
        }

        private void Start()
        {
            if (_windSrc != null && !_windSrc.isPlaying) _windSrc.Play();
            if (_stormSrc != null && !_stormSrc.isPlaying) _stormSrc.Play();
            if (_helmetSrc != null && !_helmetSrc.isPlaying) _helmetSrc.Play();
        }

        public void SetDustIntensity(float dust01)
        {
            _targetDust = Mathf.Clamp01(dust01);
        }

        public void SetRadiationAlert(bool active)
        {
            _radiationAlert = active;
        }

        private void Update()
        {
            _currentDust = Mathf.Lerp(_currentDust, _targetDust, Time.deltaTime * 1.2f);
            float gustMod = 0.85f + 0.15f * Mathf.Sin(Time.time * 0.42f);

            if (_windSrc != null)
                _windSrc.volume = Mathf.Lerp(0.18f, 0.34f, _currentDust) * gustMod;

            if (_stormSrc != null)
                _stormSrc.volume = Mathf.Lerp(0.015f, 0.28f, Mathf.Pow(_currentDust, 1.3f));

            if (_helmetSrc != null)
            {
                float targetPitch = _radiationAlert ? 1.18f + 0.05f * Mathf.Sin(Time.time * 7f) : 1.0f;
                _helmetSrc.pitch = Mathf.Lerp(_helmetSrc.pitch, targetPitch, Time.deltaTime * 4f);
                _helmetSrc.volume = _radiationAlert ? 0.13f : 0.08f;
            }
        }

        private AudioSource CreateLoopSource(string childName, AudioClip clip, float initialVol)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = initialVol;
            return src;
        }

        private static AudioClip CreateMarsWindClip()
        {
            const int sr = 22050;
            const int len = sr * 10; // Seamless 10-second loop
            float[] data = new float[len];
            var rng = new System.Random(1976);

            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float twoPi = t * Mathf.PI * 2f;

                // Two slow seamless gust swells per loop + thin hollow crater resonance
                float gust = 0.55f + 0.30f * Mathf.Sin(twoPi * 2f) + 0.15f * Mathf.Cos(twoPi * 5f + 0.7f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Smooth double low-pass for authentic Perseverance-like thin Martian breeze
                float cutoff = Mathf.Lerp(0.025f, 0.085f, gust);
                lp1 += (white - lp1) * cutoff;
                lp2 += (lp1 - lp2) * (cutoff * 0.85f);

                float subBreath = Mathf.Sin(twoPi * 68f) * 0.015f * gust;
                data[i] = Mathf.Clamp((lp2 * 2.3f * gust) + subBreath, -0.8f, 0.8f);
            }

            // Crossfade seam gently just in case filter state shifted
            int seam = sr / 2;
            for (int i = 0; i < seam; i++)
            {
                float w = i / (float)seam;
                data[i] = Mathf.Lerp(data[len - seam + i], data[i], w);
            }

            var clip = AudioClip.Create("MarsWind", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDustStormClip()
        {
            const int sr = 22050;
            const int len = sr * 8;
            float[] data = new float[len];
            var rng = new System.Random(2021);

            float lp = 0f, hpPrev = 0f, prevIn = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float twoPi = t * Mathf.PI * 2f;
                float swirl = 0.6f + 0.4f * Mathf.Sin(twoPi * 3f + 1.1f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Bandpass sand-whistle character
                lp += (white - lp) * 0.18f;
                float hp = lp - prevIn + 0.94f * hpPrev;
                prevIn = lp;
                hpPrev = hp;

                float whistle = Mathf.Sin(twoPi * (190f + 45f * Mathf.Sin(twoPi * 2f))) * 0.025f * swirl;
                data[i] = Mathf.Clamp((hp * 1.1f * swirl) + whistle, -0.8f, 0.8f);
            }

            int seam = sr / 3;
            for (int i = 0; i < seam; i++)
            {
                float w = i / (float)seam;
                data[i] = Mathf.Lerp(data[len - seam + i], data[i], w);
            }

            var clip = AudioClip.Create("MarsDustStorm", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHelmetHumClip()
        {
            const int sr = 22050;
            const int len = sr * 6;
            float[] data = new float[len];
            var rng = new System.Random(42);
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float twoPi = t * Mathf.PI * 2f;

                // Soft cabin O2 fan hum + calm 2-cycle astronaut breath cadence per 6s
                float hum = Mathf.Sin(twoPi * 110f * 6f) * 0.045f + Mathf.Sin(twoPi * 220f * 6f) * 0.015f;
                float breathCycle = Mathf.Max(0f, Mathf.Sin(twoPi * 2f));
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.055f;
                float breath = lp * 0.35f * breathCycle * breathCycle;

                data[i] = Mathf.Clamp(hum + breath, -0.5f, 0.5f);
            }

            var clip = AudioClip.Create("HelmetO2Hum", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
