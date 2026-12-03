using UnityEngine;

namespace MarsOutpost.UI
{
    /// <summary>
    /// Procedural sound synthesizer (no external audio files needed):
    /// NASA Quindar radio chirps, regolith footsteps, 0.38g jump thrusts,
    /// field scanner pings, launch countdown tones, and mission chimes.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SfxPlayer : MonoBehaviour
    {
        private AudioSource _src;
        private AudioClip _clickClip;
        private AudioClip _jumpClip;
        private AudioClip _radioClip;
        private AudioClip _alertClip;
        private AudioClip _solClip;
        private AudioClip _victoryClip;
        private AudioClip _footstepClip;
        private AudioClip _scanClip;
        private AudioClip _questClip;
        private AudioClip _tickClip;
        private AudioClip _launchGoClip;
        private AudioClip _doorClip;
        private AudioClip _laserZapClip;
        private AudioClip _meteorBoomClip;
        private AudioClip _stormAlertClip;
        private AudioClip _stampThumpClip;
        private AudioClip _houstonChimeClip;
        private AudioClip _rocketRoarClip;
        private AudioClip _shutterClip;

        private void Awake()
        {
            _src = GetComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.spatialBlend = 0f;

            _clickClip = CreateTone("Click", 680f, 920f, 0.06f, 0.22f);
            _jumpClip = CreateTone("Jump", 210f, 490f, 0.18f, 0.20f);
            _radioClip = CreateQuindarRadio("Radio");
            _alertClip = CreateTone("Alert", 520f, 340f, 0.35f, 0.25f);
            _solClip = CreateTone("SolDone", 440f, 660f, 0.26f, 0.22f);
            _victoryClip = CreateTone("Victory", 523f, 1046f, 0.45f, 0.25f);
            _footstepClip = CreateFootstepCrunch();
            _scanClip = CreateDualTone("ScanPing", 740f, 1180f, 0.28f, 0.22f);
            _questClip = CreateDualTone("QuestComplete", 587f, 880f, 0.36f, 0.24f);
            _tickClip = CreateTone("CountdownTick", 880f, 880f, 0.09f, 0.22f);
            _launchGoClip = CreateTone("LaunchIgnition", 320f, 960f, 0.42f, 0.26f);
            _doorClip = CreateDualTone("AirlockDoor", 240f, 410f, 0.24f, 0.22f);
            _laserZapClip = CreateTone("SuperCamLaser", 1680f, 390f, 0.22f, 0.26f);
            _meteorBoomClip = CreateMeteorBoom();
            _stormAlertClip = CreateDualTone("SolarStormKlaxon", 440f, 290f, 0.55f, 0.28f);
            _stampThumpClip = CreateStampThump();
            _houstonChimeClip = CreateDualTone("HoustonUplink", 987f, 1318f, 0.38f, 0.22f);
            _rocketRoarClip = CreateRocketRoar();
            _shutterClip = CreateDualTone("PhotoShutter", 2400f, 1200f, 0.08f, 0.28f);
        }

        public void PlayClick() => Play(_clickClip);
        public void PlayJump() => Play(_jumpClip);
        public void PlayRadioBlip() => Play(_radioClip);
        public void PlayAlert() => Play(_alertClip);
        public void PlaySolComplete() => Play(_solClip);
        public void PlayVictory() => Play(_victoryClip);
        public void PlayScanPing() => Play(_scanClip);
        public void PlayQuestComplete() => Play(_questClip);
        public void PlayCountdownTick(bool finalGo) => Play(finalGo ? _launchGoClip : _tickClip);
        public void PlayDoorSlide() => Play(_doorClip);
        public void PlayLaserZap() => Play(_laserZapClip);
        public void PlayMeteorBoom() => Play(_meteorBoomClip);
        public void PlaySolarStormAlert() => Play(_stormAlertClip);
        public void PlayStampThump() => Play(_stampThumpClip);
        public void PlayHoustonChime() => Play(_houstonChimeClip);
        public void PlayLaunchRocketRoar() => Play(_rocketRoarClip);
        public void PlayShutterClick() => Play(_shutterClip);

        public void PlayFootstep()
        {
            if (_src == null || _footstepClip == null) return;
            _src.pitch = Random.Range(0.90f, 1.12f);
            _src.PlayOneShot(_footstepClip, 0.36f);
            _src.pitch = 1f;
        }

        private void Play(AudioClip clip)
        {
            if (_src != null && clip != null)
            {
                _src.pitch = 1f;
                _src.PlayOneShot(clip);
            }
        }

        private static AudioClip CreateTone(string name, float fStart, float fEnd, float duration, float volume)
        {
            const int sampleRate = 22050;
            int count = Mathf.Max(64, Mathf.RoundToInt(sampleRate * duration));
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * volume;
            }

            var clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDualTone(string name, float f1, float f2, float duration, float volume)
        {
            const int sr = 22050;
            int count = Mathf.RoundToInt(sr * duration);
            float[] data = new float[count];
            float p1 = 0f, p2 = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float freq = t < 0.45f ? f1 : f2;
                p1 += 2f * Mathf.PI * freq / sr;
                p2 += 2f * Mathf.PI * (freq * 1.5f) / sr;
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = (Mathf.Sin(p1) * 0.72f + Mathf.Sin(p2) * 0.28f) * env * volume;
            }

            var clip = AudioClip.Create(name, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateQuindarRadio(string name)
        {
            // Signature NASA mission control ~2524 Hz / 2475 Hz telemetry chirp
            const int sr = 22050;
            int count = Mathf.RoundToInt(sr * 0.14f);
            float[] data = new float[count];
            float p = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float freq = t < 0.5f ? 2524f : 2475f;
                p += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = Mathf.Sin(p) * env * 0.14f;
            }
            var clip = AudioClip.Create(name, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateFootstepCrunch()
        {
            // Crisp Martian regolith boot crunch + subtle low thud
            const int sr = 22050;
            int count = Mathf.RoundToInt(sr * 0.11f);
            float[] data = new float[count];
            var rng = new System.Random(909);
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Pow(1f - t, 1.8f);
                float grit = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (grit - lp) * 0.28f;
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 55f, t) * (i / (float)sr));
                data[i] = Mathf.Clamp((lp * 0.55f + thud * 0.45f) * env * 0.42f, -0.7f, 0.7f);
            }

            var clip = AudioClip.Create("MarsFootstep", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateMeteorBoom()
        {
            const int sr = 22050;
            int count = Mathf.RoundToInt(sr * 0.55f);
            float[] data = new float[count];
            var rng = new System.Random(2026);
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Pow(1f - t, 1.55f);
                float rumble = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 34f, t) * (i / (float)sr));
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.14f;
                data[i] = Mathf.Clamp((rumble * 0.55f + lp * 0.65f) * env * 0.55f, -0.8f, 0.8f);
            }
            var clip = AudioClip.Create("MeteorBoom", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateStampThump()
        {
            const int sr = 22050;
            int count = Mathf.RoundToInt(sr * 0.30f);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float punch = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(170f, 48f, t) * (i / (float)sr)) * Mathf.Exp(-t * 14f);
                float sealPing = Mathf.Sin(2f * Mathf.PI * 1046f * (i / (float)sr)) * Mathf.Exp(-t * 9f) * 0.32f;
                data[i] = Mathf.Clamp((punch * 0.65f + sealPing) * 0.55f, -0.75f, 0.75f);
            }
            var clip = AudioClip.Create("StampThump", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateRocketRoar()
        {
            const int sr = 22050;
            int count = Mathf.RoundToInt(sr * 2.4f);
            float[] data = new float[count];
            var rng = new System.Random(1969);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float swell = Mathf.Clamp01(t / 0.18f) * Mathf.Clamp01((1f - t) / 0.22f + 0.35f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 += (white - lp1) * 0.18f;
                lp2 += (lp1 - lp2) * 0.08f;
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(42f, 68f, t) * (i / (float)sr)) * 0.35f;
                data[i] = Mathf.Clamp((lp2 * 1.4f + lp1 * 0.45f + sub) * swell * 0.52f, -0.82f, 0.82f);
            }
            var clip = AudioClip.Create("MarsRocketRoar", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
