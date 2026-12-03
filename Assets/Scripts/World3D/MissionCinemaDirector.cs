using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using MarsOutpost.UI;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Orchestrates realistic 3D in-engine cinematics without breaking existing scene hierarchy:
    /// - Intro Step 3: Sleek NASA Mars Entry Capsule descending smoothly from the upper atmosphere
    ///   with soft volumetric exhaust & Martian dust clouds (proper particle materials, zero neon blowouts).
    /// - Outro Victory Sequence: Base lights flare, Earth comms dish aims skyward, deep-space cyan/green
    ///   telemetry beam & glowing packet orbs launch to Earth, then opens the Commander Certificate.
    /// </summary>
    public class MissionCinemaDirector : MonoBehaviour
    {
        public bool IsPlayingCutscene { get; private set; }

        private GameObject _capsuleRoot;
        private Transform _capsuleHatchPivot;
        private GameObject _thrusterPlume;
        private Light _thrusterLight;
        private ParticleSystem _dustBurstVfx;
        private ParticleSystem _exhaustTrailVfx;
        private Material _softParticleMat;
        private Material _additiveParticleMat;

        private LineRenderer _earthBeam;
        private readonly List<Transform> _packetOrbs = new List<Transform>();
        private Transform _rocketLaunchPivot;
        private GameObject _rocketFlameObj;
        private Light _rocketFlameLight;
        private ParticleSystem _rocketPadSmoke;

        public IEnumerator PlayCapsuleLandingRoutine(
            AstronautController astronaut,
            HybridCameraController cameraController,
            SfxPlayer sfx,
            Vector3 astronautExitPos,
            Action<string, string> showSubtitleBanner)
        {
            IsPlayingCutscene = true;
            EnsureLandingCapsuleBuilt();

            Vector3 touchPos = astronautExitPos + new Vector3(-2.6f, 0f, -3.6f);
            touchPos.y = MarsTerrainBuilder.SampleHeight(touchPos.x, touchPos.z) + 0.04f;
            Vector3 startPos = touchPos + new Vector3(10f, 52f, 14f);

            _capsuleRoot.SetActive(true);
            _capsuleRoot.transform.position = startPos;
            Vector3 exitFlat = new Vector3(astronautExitPos.x - touchPos.x, 0f, astronautExitPos.z - touchPos.z);
            Quaternion upright = exitFlat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(exitFlat.normalized, Vector3.up) : Quaternion.identity;
            Quaternion tilted = upright * Quaternion.Euler(16f, 0f, -10f);
            _capsuleRoot.transform.rotation = tilted;

            if (_capsuleHatchPivot != null) _capsuleHatchPivot.localRotation = Quaternion.identity;
            if (_thrusterPlume != null) _thrusterPlume.SetActive(true);
            if (_thrusterLight != null) _thrusterLight.intensity = 1.9f;
            if (_exhaustTrailVfx != null) _exhaustTrailVfx.Play();

            CharacterController astroCc = astronaut != null ? astronaut.GetComponent<CharacterController>() : null;
            if (astroCc != null) astroCc.enabled = false;
            if (astronaut != null)
            {
                astronaut.SetControlsEnabled(false);
                astronaut.gameObject.SetActive(false);
            }

            showSubtitleBanner?.Invoke(
                "ATMOSFERADAN KIRISH: Mars Qo'nish Kapsulasi Jezero Krateriga yaqinlashmoqda...",
                "ATMOSPHERIC ENTRY: Mars Crew Lander descending into Jezero Crater...");

            // Stage 1: Smooth high-altitude atmospheric descent (0 -> 3.0s)
            float descendDuration = 3.0f;
            float elapsed = 0f;
            sfx?.PlayAlert();

            while (elapsed < descendDuration)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                    break;

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / descendDuration);
                float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);

                Vector3 pos = Vector3.Lerp(startPos, touchPos, easeOut);
                _capsuleRoot.transform.position = pos;
                _capsuleRoot.transform.rotation = Quaternion.Slerp(tilted, upright, Mathf.SmoothStep(0f, 1f, t));

                if (_thrusterLight != null)
                    _thrusterLight.intensity = Mathf.Lerp(2.1f, 1.3f, t) + Mathf.Sin(Time.time * 32f) * 0.25f;

                if (_thrusterPlume != null)
                {
                    float flameScale = 1f + Mathf.Sin(Time.time * 42f) * 0.10f;
                    _thrusterPlume.transform.localScale = new Vector3(1f, flameScale, 1f);
                }

                // Trigger soft landing dust ring slightly before contact
                if (t > 0.78f && _dustBurstVfx != null && !_dustBurstVfx.isPlaying)
                {
                    _dustBurstVfx.transform.position = touchPos + Vector3.up * 0.35f;
                    _dustBurstVfx.Emit(24);
                }

                if (cameraController != null)
                {
                    Vector3 camOffset = Vector3.Lerp(new Vector3(16f, 6.5f, -21f), new Vector3(10.5f, 4.2f, -12.5f), Mathf.SmoothStep(0f, 1f, t));
                    cameraController.SetCinematicPose(pos + camOffset, pos + Vector3.up * 2.0f, 5.5f);
                }

                yield return null;
            }

            // Touchdown! Realistic soft terracotta Mars dust cloud + cut main engines
            _capsuleRoot.transform.position = touchPos;
            _capsuleRoot.transform.rotation = upright;
            if (_thrusterPlume != null) _thrusterPlume.SetActive(false);
            if (_thrusterLight != null) _thrusterLight.intensity = 0f;
            if (_exhaustTrailVfx != null) _exhaustTrailVfx.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            if (_dustBurstVfx != null)
            {
                _dustBurstVfx.transform.position = touchPos + Vector3.up * 0.32f;
                _dustBurstVfx.Emit(36);
            }
            sfx?.PlayDoorSlide();

            showSubtitleBanner?.Invoke(
                "MUVAFFAQIYATLI QO'NISH! Shlyuz eshigi ochilmoqda...",
                "TOUCHDOWN CONFIRMED! Depressurizing & Opening Entry Hatch...");

            // Stage 2: Open Capsule Hatch (0.9s)
            float hatchTime = 0.9f;
            elapsed = 0f;
            while (elapsed < hatchTime)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                    break;
                elapsed += Time.deltaTime;
                float ht = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / hatchTime));
                if (_capsuleHatchPivot != null)
                    _capsuleHatchPivot.localRotation = Quaternion.Euler(ht * 78f, 0f, 0f);
                if (cameraController != null)
                    cameraController.SetCinematicPose(touchPos + new Vector3(9.5f, 4.0f, -10.5f), astronautExitPos + Vector3.up * 1.8f, 4.5f);
                yield return null;
            }
            if (_capsuleHatchPivot != null) _capsuleHatchPivot.localRotation = Quaternion.Euler(78f, 0f, 0f);

            // Stage 3: Selected Hero Steps Out & Waves (1.5s)
            if (astronaut != null)
            {
                Vector3 hatchThreshold = touchPos + _capsuleRoot.transform.forward * 1.4f;
                hatchThreshold.y = MarsTerrainBuilder.SampleHeight(hatchThreshold.x, hatchThreshold.z);
                astronaut.gameObject.SetActive(true);
                astronaut.transform.position = hatchThreshold;
                Vector3 walkDir = (astronautExitPos - hatchThreshold);
                walkDir.y = 0f;
                if (walkDir.sqrMagnitude > 0.01f)
                    astronaut.transform.rotation = Quaternion.LookRotation(walkDir.normalized, Vector3.up);

                float stepDuration = 1.35f;
                elapsed = 0f;
                int speedHash = Animator.StringToHash("Speed");
                int waveHash = Animator.StringToHash("Wave");
                if (astronaut.animator != null) astronaut.animator.SetFloat(speedHash, 0.55f);

                while (elapsed < stepDuration)
                {
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                        break;
                    elapsed += Time.deltaTime;
                    float st = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / stepDuration));
                    Vector3 cur = Vector3.Lerp(hatchThreshold, astronautExitPos, st);
                    cur.y = MarsTerrainBuilder.SampleHeight(cur.x, cur.z);
                    astronaut.transform.position = cur;

                    if (cameraController != null)
                        cameraController.SetCinematicPose(astronautExitPos + new Vector3(7.5f, 3.8f, -10.0f), cur + Vector3.up * 1.9f, 5.2f);
                    yield return null;
                }

                astronaut.transform.position = astronautExitPos;
                if (astroCc != null) astroCc.enabled = true;
                if (astronaut.animator != null)
                {
                    astronaut.animator.SetFloat(speedHash, 0f);
                    astronaut.animator.SetTrigger(waveHash);
                }
                sfx?.PlayRadioBlip();
                yield return new WaitForSeconds(0.55f);
            }

            // Park capsule cleanly on landing zone west-south so airlock walkways stay open
            Vector3 parkedPad = new Vector3(-24f, MarsTerrainBuilder.SampleHeight(-24f, -35f), -35f);
            _capsuleRoot.transform.position = parkedPad;
            _capsuleRoot.transform.rotation = Quaternion.Euler(0f, 35f, 0f);

            if (cameraController != null) cameraController.ClearCinematicPose();
            showSubtitleBanner?.Invoke(null, null);
            IsPlayingCutscene = false;
        }

        public IEnumerator PlayOutroEarthSignalRoutine(
            BaseNightAndVfxController nightVfx,
            OutpostModuleVisual[] moduleVisuals,
            Transform outpostCenter,
            HybridCameraController cameraController,
            SfxPlayer sfx,
            Action<string, string> showSubtitleBanner)
        {
            IsPlayingCutscene = true;

            if (nightVfx != null) nightVfx.OutroShowcaseActive = true;
            if (moduleVisuals != null)
            {
                foreach (var mv in moduleVisuals)
                    mv?.TriggerRadioPulse();
            }

            Vector3 dishWorld = ResolveCommsDishOrigin(nightVfx, outpostCenter);
            Vector3 centerWorld = outpostCenter != null ? outpostCenter.position : new Vector3(0f, 2f, 12f);

            showSubtitleBanner?.Invoke(
                "Barcha baza chiroqlari yoqilmoqda • Aloqa antennasi Yer yo'nalishiga sozlanmoqda...",
                "Outpost beacon lights at full power • Aligning Deep-Space Dish toward Earth...");

            float t1 = 2.2f;
            float elapsed = 0f;
            sfx?.PlayHoustonChime();
            while (elapsed < t1)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                    break;
                elapsed += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / t1));

                if (cameraController != null)
                {
                    Vector3 camA = centerWorld + new Vector3(-26f, 13f, -28f);
                    Vector3 camB = dishWorld + new Vector3(-16f, 8.5f, -20f);
                    Vector3 lookA = centerWorld + Vector3.up * 3.5f;
                    Vector3 lookB = dishWorld + Vector3.up * 3.2f;
                    cameraController.SetCinematicPose(Vector3.Lerp(camA, camB, u), Vector3.Lerp(lookA, lookB, u), 5.0f);
                }
                yield return null;
            }

            EnsureEarthBeamCreated();
            Vector3 earthDir = new Vector3(0.28f, 0.90f, 0.34f).normalized;
            Vector3 beamStart = dishWorld + Vector3.up * 1.4f;
            Vector3 beamEnd = beamStart + earthDir * 170f;

            _earthBeam.enabled = true;
            _earthBeam.SetPosition(0, beamStart);
            _earthBeam.SetPosition(1, beamStart);

            foreach (var orb in _packetOrbs)
            {
                if (orb != null) orb.gameObject.SetActive(true);
            }

            showSubtitleBanner?.Invoke(
                "Data packet sent to NASA Earth Station (Distance: 225M km | Delay: 14 min)",
                "Data packet sent to NASA Earth Station (Distance: 225M km | Delay: 14 min)");

            sfx?.PlayHoustonChime();
            sfx?.PlayVictory();
            cameraController?.TriggerCameraShake(0.18f, 0.28f);
            float t2 = 4.6f;
            elapsed = 0f;
            float pingCooldown = 0.6f;
            while (elapsed < t2)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                    break;
                elapsed += Time.deltaTime;
                float extend = Mathf.Clamp01(elapsed / 1.15f);
                Vector3 curEnd = Vector3.Lerp(beamStart, beamEnd, extend);
                _earthBeam.SetPosition(0, beamStart);
                _earthBeam.SetPosition(1, curEnd);

                float pulseW = 0.34f + Mathf.Sin(elapsed * 9f) * 0.08f;
                _earthBeam.startWidth = pulseW * 1.4f;
                _earthBeam.endWidth = pulseW * 0.55f;

                for (int i = 0; i < _packetOrbs.Count; i++)
                {
                    var orb = _packetOrbs[i];
                    if (orb == null) continue;
                    float frac = Mathf.Repeat(elapsed * 0.85f + i * 0.2f, 1f);
                    orb.position = Vector3.Lerp(beamStart, curEnd, frac);
                    orb.localScale = Vector3.one * (0.75f + Mathf.Sin(elapsed * 12f + i) * 0.18f);
                }

                pingCooldown -= Time.deltaTime;
                if (pingCooldown <= 0f)
                {
                    pingCooldown = 1.1f;
                    sfx?.PlayRadioBlip();
                }

                if (cameraController != null)
                {
                    float panT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / t2));
                    Vector3 camStart = dishWorld + new Vector3(-16f, 8.5f, -20f);
                    Vector3 camEnd = dishWorld + new Vector3(12f, 12f, -24f);
                    Vector3 lookPt = Vector3.Lerp(dishWorld + Vector3.up * 3.2f, beamStart + earthDir * 36f, panT * 0.72f);
                    cameraController.SetCinematicPose(Vector3.Lerp(camStart, camEnd, panT), lookPt, 4.2f);
                }

                yield return null;
            }

            if (_earthBeam != null) _earthBeam.enabled = false;
            foreach (var orb in _packetOrbs)
            {
                if (orb != null) orb.gameObject.SetActive(false);
            }

            // Phase 3: Real 3D Mars Ascent Rocket Ignition & Orbital Liftoff!
            EnsureRocketLaunchAssembly();
            if (_rocketLaunchPivot != null && !Input.GetKey(KeyCode.Space) && !Input.GetKey(KeyCode.Escape))
            {
                _rocketLaunchPivot.localPosition = Vector3.zero;
                _rocketLaunchPivot.gameObject.SetActive(true);
                Vector3 padWorld = _rocketLaunchPivot.position;

                showSubtitleBanner?.Invoke(
                    "MARS ASCENT RAKETASI ISHGA TUSHMOQDA!  •  T-0 IGNITION -> ORBITAGA UCHISH!",
                    "MARS ASCENT VEHICLE IGNITION!  •  LIFTOFF FROM JEZERO LAUNCHPAD!");

                if (_rocketFlameObj != null) _rocketFlameObj.SetActive(true);
                if (_rocketFlameLight != null) _rocketFlameLight.intensity = 10f;
                if (_rocketPadSmoke != null) _rocketPadSmoke.Play();
                sfx?.PlayLaunchRocketRoar();
                cameraController?.TriggerCameraShake(0.45f, 2.2f);

                float liftDur = 4.2f;
                float liftElapsed = 0f;
                while (liftElapsed < liftDur)
                {
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                        break;

                    liftElapsed += Time.deltaTime;
                    float rumblePhase = Mathf.Clamp01(liftElapsed / 0.85f);
                    float flyT = Mathf.Max(0f, liftElapsed - 0.75f);

                    // Pre-liftoff vibration -> quadratic rocket acceleration straight up!
                    float jitterX = rumblePhase < 1f ? Mathf.Sin(liftElapsed * 55f) * 0.14f : 0f;
                    float jitterZ = rumblePhase < 1f ? Mathf.Cos(liftElapsed * 48f) * 0.14f : 0f;
                    float height = flyT * flyT * 11.5f;
                    _rocketLaunchPivot.localPosition = new Vector3(jitterX, height, jitterZ);

                    if (_rocketFlameObj != null)
                    {
                        float fPulse = 0.88f + Mathf.Sin(liftElapsed * 38f) * 0.18f;
                        _rocketFlameObj.transform.localScale = new Vector3(1.6f * fPulse, 4.4f * fPulse, 1.6f * fPulse);
                    }
                    if (_rocketFlameLight != null)
                        _rocketFlameLight.intensity = 9f + Mathf.Sin(liftElapsed * 30f) * 2.5f;

                    if (cameraController != null)
                    {
                        Vector3 camPos = padWorld + new Vector3(-22f, 9f + height * 0.25f, 26f);
                        Vector3 lookAt = _rocketLaunchPivot.position + Vector3.up * 6f;
                        cameraController.SetCinematicPose(camPos, lookAt, 5.2f);
                    }
                    yield return null;
                }

                if (_rocketFlameObj != null) _rocketFlameObj.SetActive(false);
                if (_rocketFlameLight != null) _rocketFlameLight.intensity = 0f;
                if (_rocketPadSmoke != null) _rocketPadSmoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            if (nightVfx != null) nightVfx.OutroShowcaseActive = false;
            if (cameraController != null) cameraController.ClearCinematicPose();
            showSubtitleBanner?.Invoke(null, null);

            IsPlayingCutscene = false;
        }

        public void ResetMarsRocketPose()
        {
            if (_rocketLaunchPivot != null)
            {
                _rocketLaunchPivot.gameObject.SetActive(true);
                _rocketLaunchPivot.localPosition = Vector3.zero;
            }
            if (_rocketFlameObj != null) _rocketFlameObj.SetActive(false);
            if (_rocketFlameLight != null) _rocketFlameLight.intensity = 0f;
            if (_rocketPadSmoke != null) _rocketPadSmoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void EnsureRocketLaunchAssembly()
        {
            if (_rocketLaunchPivot != null) return;
            var pad = GameObject.Find("MarsLandingPad");
            if (pad == null) return;

            var pivotGo = new GameObject("MarsAscentRocketAssembly");
            pivotGo.transform.SetParent(pad.transform, false);
            pivotGo.transform.localPosition = Vector3.zero;
            _rocketLaunchPivot = pivotGo.transform;

            // Reparent the rocket sections (leave ground platform, stairs & fuel barrels on the pad)
            var toMove = new List<Transform>();
            for (int i = 0; i < pad.transform.childCount; i++)
            {
                var ch = pad.transform.GetChild(i);
                if (ch.name.StartsWith("rocket_", StringComparison.OrdinalIgnoreCase))
                    toMove.Add(ch);
            }
            foreach (var r in toMove)
                r.SetParent(_rocketLaunchPivot, true);

            EnsureParticleMaterials();

            // Glowing fiery rocket exhaust cone beneath the nozzle
            var flame = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            flame.name = "RocketThrusterPlume";
            flame.transform.SetParent(_rocketLaunchPivot, false);
            flame.transform.localPosition = new Vector3(0f, -1.6f, 0f);
            flame.transform.localScale = new Vector3(1.6f, 4.4f, 1.6f);
            var fc = flame.GetComponent<Collider>();
            if (fc != null) Destroy(fc);
            var fr = flame.GetComponent<Renderer>();
            if (fr != null)
            {
                var mat = new Material(Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Standard"));
                mat.color = new Color(1f, 0.58f, 0.14f, 0.92f);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(1f, 0.50f, 0.08f) * 3.2f);
                }
                fr.sharedMaterial = mat;
            }
            flame.SetActive(false);
            _rocketFlameObj = flame;

            var lightGo = new GameObject("RocketIgnitionLight");
            lightGo.transform.SetParent(_rocketLaunchPivot, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            _rocketFlameLight = lightGo.AddComponent<Light>();
            _rocketFlameLight.type = LightType.Point;
            _rocketFlameLight.color = new Color(1f, 0.62f, 0.22f);
            _rocketFlameLight.range = 42f;
            _rocketFlameLight.intensity = 0f;

            var smokeGo = new GameObject("LaunchPadExhaustSmoke");
            smokeGo.transform.SetParent(pad.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            _rocketPadSmoke = smokeGo.AddComponent<ParticleSystem>();
            var main = _rocketPadSmoke.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 12f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.6f);
            main.startColor = new Color(0.90f, 0.72f, 0.56f, 0.72f);
            var shape = _rocketPadSmoke.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 3.2f;
            var em = _rocketPadSmoke.emission;
            em.rateOverTime = 55f;
            var psr = smokeGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null && _softParticleMat != null)
                psr.sharedMaterial = _softParticleMat;
        }

        private static Vector3 ResolveCommsDishOrigin(BaseNightAndVfxController nightVfx, Transform outpostCenter)
        {
            if (nightVfx != null && nightVfx.commsDishPivot != null)
                return nightVfx.commsDishPivot.position;

            var commsGo = GameObject.Find("Module_CommsLab");
            if (commsGo != null)
                return commsGo.transform.position + Vector3.up * 7.5f;

            return (outpostCenter != null ? outpostCenter.position : new Vector3(28f, 0f, 30f)) + Vector3.up * 7.5f;
        }

        private void EnsureParticleMaterials()
        {
            if (_softParticleMat != null && _additiveParticleMat != null) return;

            // Generate crisp radial soft-smoke circle texture so particles NEVER render as flat or pink squares
            const int sz = 64;
            var softTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            softTex.wrapMode = TextureWrapMode.Clamp;
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    softTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            softTex.Apply();

            Shader spriteShader = Shader.Find("Sprites/Default");
            _softParticleMat = new Material(spriteShader);
            _softParticleMat.mainTexture = softTex;
            _softParticleMat.renderQueue = 3010;

            Shader additiveShader = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
            _additiveParticleMat = new Material(additiveShader);
            _additiveParticleMat.mainTexture = softTex;
            _additiveParticleMat.renderQueue = 3020;
        }

        private void EnsureLandingCapsuleBuilt()
        {
            if (_capsuleRoot != null) return;
            EnsureParticleMaterials();

            _capsuleRoot = new GameObject("MarsEntryCapsule");
            var whiteMat = MakeStdMat(new Color(0.92f, 0.94f, 0.97f), 0.14f, 0.72f, Color.black);
            var darkMat = MakeStdMat(new Color(0.16f, 0.18f, 0.22f), 0.65f, 0.60f, Color.black);
            var nasaBlue = MakeStdMat(new Color(0.10f, 0.30f, 0.64f), 0.22f, 0.70f, Color.black);
            var goldMat = MakeStdMat(new Color(0.92f, 0.64f, 0.14f), 0.76f, 0.84f, Color.black);
            var glowCyan = MakeStdMat(new Color(0.24f, 0.86f, 1.0f), 0.1f, 0.92f, new Color(0.20f, 0.78f, 0.95f) * 1.4f);

            // Translucent layered plasma jet materials
            var flameInner = MakeTransparentStdMat(new Color(0.75f, 0.94f, 1.0f, 0.82f), new Color(0.60f, 0.88f, 1.0f) * 1.9f);
            var flameOuter = MakeTransparentStdMat(new Color(1.0f, 0.52f, 0.16f, 0.54f), new Color(1.0f, 0.45f, 0.10f) * 1.6f);

            // Carbon heatshield base + lower copper thermal ring
            BuildPart(PrimitiveType.Cylinder, "HeatShield", _capsuleRoot.transform, new Vector3(0f, 0.24f, 0f), new Vector3(3.65f, 0.20f, 3.65f), darkMat);
            BuildPart(PrimitiveType.Cylinder, "HeatShieldLip", _capsuleRoot.transform, new Vector3(0f, 0.44f, 0f), new Vector3(3.40f, 0.08f, 3.40f), goldMat);

            // Main pressurized white ceramic crew hull + blue NASA stripe + vertical titanium ribs
            BuildPart(PrimitiveType.Cylinder, "CrewHull", _capsuleRoot.transform, new Vector3(0f, 1.68f, 0f), new Vector3(2.96f, 1.18f, 2.96f), whiteMat);
            BuildPart(PrimitiveType.Cylinder, "NasaLiveryBand", _capsuleRoot.transform, new Vector3(0f, 2.22f, 0f), new Vector3(3.04f, 0.16f, 3.04f), nasaBlue);
            BuildPart(PrimitiveType.Cylinder, "ThermalCollar", _capsuleRoot.transform, new Vector3(0f, 2.86f, 0f), new Vector3(2.68f, 0.14f, 2.68f), goldMat);
            BuildPart(PrimitiveType.Sphere, "UpperNose", _capsuleRoot.transform, new Vector3(0f, 2.95f, 0f), new Vector3(2.45f, 1.38f, 2.45f), whiteMat);
            BuildPart(PrimitiveType.Cylinder, "DockingRing", _capsuleRoot.transform, new Vector3(0f, 3.62f, 0f), new Vector3(1.15f, 0.12f, 1.15f), darkMat);
            BuildPart(PrimitiveType.Sphere, "TopBeacon", _capsuleRoot.transform, new Vector3(0f, 3.82f, 0f), Vector3.one * 0.28f, glowCyan);

            // 6 sleek structural hull ribs + engine thruster bells around base
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f) * Mathf.Deg2Rad;
                Vector3 ribPos = new Vector3(Mathf.Sin(a) * 1.48f, 1.65f, Mathf.Cos(a) * 1.48f);
                var rib = BuildPart(PrimitiveType.Cube, $"HullRib_{i}", _capsuleRoot.transform, ribPos, new Vector3(0.14f, 2.0f, 0.14f), darkMat);
                rib.transform.localRotation = Quaternion.Euler(0f, i * 60f, 0f);
            }

            // Dual Viewport Portholes
            foreach (float side in new[] { -1f, 1f })
            {
                BuildPart(PrimitiveType.Sphere, "PortholeFrame", _capsuleRoot.transform, new Vector3(side * 1.12f, 2.02f, 0.88f), new Vector3(0.56f, 0.56f, 0.24f), darkMat);
                BuildPart(PrimitiveType.Sphere, "PortholeGlass", _capsuleRoot.transform, new Vector3(side * 1.16f, 2.02f, 0.92f), new Vector3(0.42f, 0.42f, 0.20f), glowCyan);
            }

            // 4 Telescopic Landing Legs + Round Footpads
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 legPos = new Vector3(Mathf.Sin(a) * 1.85f, 0.36f, Mathf.Cos(a) * 1.85f);
                var leg = BuildPart(PrimitiveType.Cylinder, $"LandingStrut_{i}", _capsuleRoot.transform, legPos, new Vector3(0.20f, 0.48f, 0.20f), darkMat);
                leg.transform.localRotation = Quaternion.Euler(Mathf.Cos(a) * 26f, 0f, -Mathf.Sin(a) * 26f);
                BuildPart(PrimitiveType.Cylinder, $"FootPad_{i}", _capsuleRoot.transform, new Vector3(Mathf.Sin(a) * 2.15f, 0.05f, Mathf.Cos(a) * 2.15f), new Vector3(0.52f, 0.06f, 0.52f), darkMat);
            }

            // Hinged front Hatch Ramp
            var pivotGo = new GameObject("HatchPivot");
            pivotGo.transform.SetParent(_capsuleRoot.transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, 0.45f, 1.48f);
            _capsuleHatchPivot = pivotGo.transform;
            var hatch = BuildPart(PrimitiveType.Cube, "AirlockHatch", pivotGo.transform, new Vector3(0f, 0.92f, 0.05f), new Vector3(1.42f, 1.82f, 0.14f), darkMat);
            BuildPart(PrimitiveType.Cube, "HatchGoldFrame", hatch.transform, new Vector3(0f, 0f, 0.12f), new Vector3(0.84f, 0.88f, 0.85f), goldMat);
            BuildPart(PrimitiveType.Cube, "HatchGlass", hatch.transform, new Vector3(0f, 0.22f, 0.36f), new Vector3(0.52f, 0.28f, 0.5f), glowCyan);

            // Soft Translucent Retro-Thruster Plume & Subtle Warm Light (no neon blowouts!)
            _thrusterPlume = new GameObject("ThrusterPlume");
            _thrusterPlume.transform.SetParent(_capsuleRoot.transform, false);
            _thrusterPlume.transform.localPosition = new Vector3(0f, -0.15f, 0f);
            BuildPart(PrimitiveType.Sphere, "FlameOuter", _thrusterPlume.transform, new Vector3(0f, -0.85f, 0f), new Vector3(1.35f, 2.4f, 1.35f), flameOuter);
            BuildPart(PrimitiveType.Sphere, "FlameInner", _thrusterPlume.transform, new Vector3(0f, -0.60f, 0f), new Vector3(0.75f, 1.7f, 0.75f), flameInner);

            var lGo = new GameObject("ThrusterPointLight");
            lGo.transform.SetParent(_capsuleRoot.transform, false);
            lGo.transform.localPosition = new Vector3(0f, -0.7f, 0f);
            _thrusterLight = lGo.AddComponent<Light>();
            _thrusterLight.type = LightType.Point;
            _thrusterLight.range = 14f;
            _thrusterLight.intensity = 1.9f;
            _thrusterLight.color = new Color(1.0f, 0.62f, 0.28f);

            // Soft Volumetric Mars Terracotta Touchdown Dust Cloud (with real sprite alpha material!)
            var dustGo = new GameObject("CapsuleDustBurst");
            dustGo.transform.SetParent(transform, false);
            _dustBurstVfx = dustGo.AddComponent<ParticleSystem>();
            var main = _dustBurstVfx.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.0f, 7.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.42f, 0.24f, 0.42f),
                new Color(0.62f, 0.34f, 0.20f, 0.30f));
            var dustColOverLife = _dustBurstVfx.colorOverLifetime;
            dustColOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.80f, 0.46f, 0.28f), 0f), new GradientColorKey(new Color(0.64f, 0.36f, 0.22f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.42f, 0.18f), new GradientAlphaKey(0f, 1f) });
            dustColOverLife.color = grad;
            var shape = _dustBurstVfx.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.0f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var dustRend = dustGo.GetComponent<ParticleSystemRenderer>();
            dustRend.sharedMaterial = _softParticleMat;
            dustRend.renderMode = ParticleSystemRenderMode.Billboard;

            // Soft Glowing Retro-Exhaust Trail Particles
            var trailGo = new GameObject("CapsuleExhaustTrail");
            trailGo.transform.SetParent(_capsuleRoot.transform, false);
            trailGo.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            _exhaustTrailVfx = trailGo.AddComponent<ParticleSystem>();
            var tm = _exhaustTrailVfx.main;
            tm.playOnAwake = false;
            tm.loop = true;
            tm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            tm.startSpeed = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            tm.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.85f);
            tm.startColor = new Color(1.0f, 0.62f, 0.24f, 0.55f);
            var tColLife = _exhaustTrailVfx.colorOverLifetime;
            tColLife.enabled = true;
            var tGrad = new Gradient();
            tGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.85f, 0.65f), 0f), new GradientColorKey(new Color(0.90f, 0.42f, 0.16f), 0.5f), new GradientColorKey(new Color(0.65f, 0.35f, 0.22f), 1f) },
                new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0f, 1f) });
            tColLife.color = tGrad;
            var tem = _exhaustTrailVfx.emission;
            tem.rateOverTime = 42f;
            var tsh = _exhaustTrailVfx.shape;
            tsh.shapeType = ParticleSystemShapeType.Cone;
            tsh.angle = 16f;
            tsh.radius = 0.75f;
            tsh.rotation = new Vector3(90f, 0f, 0f);
            var trailRend = trailGo.GetComponent<ParticleSystemRenderer>();
            trailRend.sharedMaterial = _softParticleMat;
            trailRend.renderMode = ParticleSystemRenderMode.Billboard;
        }

        private void EnsureEarthBeamCreated()
        {
            if (_earthBeam == null)
            {
                var beamGo = new GameObject("EarthTelemetryBeam");
                beamGo.transform.SetParent(transform, false);
                _earthBeam = beamGo.AddComponent<LineRenderer>();
                _earthBeam.positionCount = 2;
                _earthBeam.useWorldSpace = true;
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                var mat = new Material(shader);
                mat.color = new Color(0.20f, 0.96f, 0.72f, 0.92f);
                _earthBeam.sharedMaterial = mat;
                _earthBeam.startColor = new Color(0.22f, 0.96f, 0.65f, 0.95f);
                _earthBeam.endColor = new Color(0.28f, 0.82f, 1.0f, 0.15f);
                _earthBeam.startWidth = 0.45f;
                _earthBeam.endWidth = 0.22f;
                _earthBeam.enabled = false;
            }

            if (_packetOrbs.Count == 0)
            {
                var orbMat = MakeStdMat(new Color(0.32f, 1.0f, 0.76f), 0.1f, 0.95f, new Color(0.28f, 1.0f, 0.72f) * 2.2f);
                for (int i = 0; i < 5; i++)
                {
                    var orb = BuildPart(PrimitiveType.Sphere, $"DataPacketOrb_{i}", transform, Vector3.zero, Vector3.one * 0.75f, orbMat);
                    orb.SetActive(false);
                    _packetOrbs.Add(orb.transform);
                }
            }
        }

        private static GameObject BuildPart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            return go;
        }

        private static Material MakeStdMat(Color albedo, float metallic, float gloss, Color emission)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = albedo;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", gloss);
            if (emission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            return mat;
        }

        private static Material MakeTransparentStdMat(Color albedo, Color emission)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = albedo;
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3005;
            if (emission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            return mat;
        }
    }
}
