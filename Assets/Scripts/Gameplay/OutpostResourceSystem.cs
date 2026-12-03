using System;
using System.Collections.Generic;
using UnityEngine;
using MarsOutpost.Core;

namespace MarsOutpost.Gameplay
{
    [Serializable]
    public class SolDecisionLog
    {
        public int sol;
        public string summaryUz;
        public string summaryEn;
        public bool isWarning;
    }

    [Serializable]
    public class SolTelemetryPoint
    {
        public int sol;
        public float power;
        public float life;
        public float shield;
        public float science;
    }

    /// <summary>
    /// Tracks core survival bars (Power, LifeSupport, Shielding, ScienceGoal),
    /// Sabatier Return Rocket Fuel, Crew Morale (Food Printer), -80C Night Freeze heaters,
    /// Telescope Dark-Sky mode, Emergency Bunker, Antenna/Meteor damage, and Time Capsule archive.
    /// </summary>
    public class OutpostResourceSystem : MonoBehaviour
    {
        [Header("Core Resources + Science + Rocket Fuel + Morale")]
        [Range(0f, 100f)] public float power = 78f;
        [Range(0f, 100f)] public float lifeSupport = 82f;
        [Range(0f, 100f)] public float shielding = 76f;
        [Range(0f, 100f)] public float scienceGoal = 0f;
        [Range(0f, 100f)] public float rocketFuel = 18f;
        [Range(0f, 100f)] public float crewMorale = 74f;

        [Header("Compounding Mars States")]
        public bool cropsWilted;
        [Range(0f, 1f)] public float solarDust = 0.15f;
        [Range(0, 4)] public int regolithBlocks = 1;

        [Header("Active Engineering & Hazard Flags")]
        public bool heatersEnabled;
        public bool telescopeMode;
        public bool antennaMisaligned;
        public bool meteorDamaged;
        public bool nightFreezeActive;
        public bool timeCapsuleSealed;
        public float bunkerTimer;

        [Header("Mission Report Metrics")]
        public int crystalsScannedCount;
        public int pizzaPrintedCount;
        public int trashRecycledCount;
        public int bunkerUsedCount;
        public int evaRepairsCount;
        public float telescopeObsSeconds;
        public bool paleBlueDotCaptured;
        public int dustDevilsWeathered;

        // Power levels (0..3) for controllable modules
        public int habitatLevel = 2;     // O2 & Water Recycler
        public int greenhouseLevel = 2;  // Hydroponic Greenhouse
        public int shieldLevel = 2;      // Radiation Shield Tower
        public int labLevel = 1;         // Science & Comms Lab

        public RoverTaskType currentRoverTask = RoverTaskType.IdlePatrol;
        public List<SolDecisionLog> DecisionHistory { get; private set; } = new List<SolDecisionLog>();
        public List<SolTelemetryPoint> BlackBoxTimeline { get; private set; } = new List<SolTelemetryPoint>();
        public List<string> TimeCapsuleUz { get; private set; } = new List<string>();
        public List<string> TimeCapsuleEn { get; private set; } = new List<string>();

        public bool IsBunkerActive => bunkerTimer > 0f;
        public float EfficiencyMultiplier => crewMorale >= 85f ? 1.30f : 1.0f;

        public void ResetMission()
        {
            power = 78f;
            lifeSupport = 82f;
            shielding = 76f;
            scienceGoal = 0f;
            rocketFuel = 18f;
            crewMorale = 74f;

            cropsWilted = false;
            solarDust = 0.15f;
            regolithBlocks = 1;

            heatersEnabled = false;
            telescopeMode = false;
            antennaMisaligned = false;
            meteorDamaged = false;
            nightFreezeActive = false;
            timeCapsuleSealed = false;
            bunkerTimer = 0f;

            crystalsScannedCount = 0;
            pizzaPrintedCount = 0;
            trashRecycledCount = 0;
            bunkerUsedCount = 0;
            evaRepairsCount = 0;
            telescopeObsSeconds = 0f;
            paleBlueDotCaptured = false;
            dustDevilsWeathered = 0;

            habitatLevel = 2;
            greenhouseLevel = 2;
            shieldLevel = 2;
            labLevel = 1;
            currentRoverTask = RoverTaskType.IdlePatrol;

            DecisionHistory.Clear();
            BlackBoxTimeline.Clear();
            TimeCapsuleUz.Clear();
            TimeCapsuleEn.Clear();
            RecordBlackBoxPoint(1);
        }

        public void RecordBlackBoxPoint(int sol)
        {
            var existing = BlackBoxTimeline.Find(p => p.sol == sol);
            if (existing != null)
            {
                existing.power = power;
                existing.life = lifeSupport;
                existing.shield = shielding;
                existing.science = scienceGoal;
            }
            else
            {
                BlackBoxTimeline.Add(new SolTelemetryPoint
                {
                    sol = sol,
                    power = power,
                    life = lifeSupport,
                    shield = shielding,
                    science = scienceGoal
                });
            }
        }

        public void AddTimeCapsuleArtifact(string uz, string en)
        {
            if (TimeCapsuleUz.Count < 8 && !TimeCapsuleUz.Contains(uz))
            {
                TimeCapsuleUz.Add(uz);
                TimeCapsuleEn.Add(en);
            }
        }

        public int GetPowerLevel(ModuleType type)
        {
            switch (type)
            {
                case ModuleType.Habitat: return habitatLevel;
                case ModuleType.Greenhouse: return greenhouseLevel;
                case ModuleType.ShieldTower: return shieldLevel;
                case ModuleType.CommsLab: return labLevel;
                default: return solarDust < 0.45f ? 2 : 1;
            }
        }

        public void SetPowerLevel(ModuleType type, int level)
        {
            level = Mathf.Clamp(level, 0, 3);
            switch (type)
            {
                case ModuleType.Habitat: habitatLevel = level; break;
                case ModuleType.Greenhouse: greenhouseLevel = level; break;
                case ModuleType.ShieldTower: shieldLevel = level; break;
                case ModuleType.CommsLab: labLevel = level; break;
            }
        }

        public int TotalPowerDemand()
        {
            return habitatLevel + greenhouseLevel + shieldLevel + labLevel;
        }

        public float EstimateSolarGeneration(float dustOpacity)
        {
            float skyTransmission = 1f - dustOpacity * 0.48f;
            float panelCleanliness = 1f - solarDust * 0.55f;
            return 9.0f * skyTransmission * panelCleanliness;
        }

        public void ApplyDirectDelta(float dPower, float dLife, float dShield, float dScience, float dFuel = 0f, float dMorale = 0f)
        {
            power = Mathf.Clamp(power + dPower, 0f, 100f);
            lifeSupport = Mathf.Clamp(lifeSupport + dLife, 0f, 100f);
            shielding = Mathf.Clamp(shielding + dShield, 0f, 100f);
            scienceGoal = Mathf.Clamp(scienceGoal + dScience, 0f, 100f);
            rocketFuel = Mathf.Clamp(rocketFuel + dFuel, 0f, 100f);
            crewMorale = Mathf.Clamp(crewMorale + dMorale, 0f, 100f);
        }

        public void ActivateEmergencyBunker(float duration = 14f)
        {
            bunkerTimer = Mathf.Max(bunkerTimer, duration);
            bunkerUsedCount++;
            nightFreezeActive = false;
        }

        public void AddLog(int sol, string uz, string en, bool warning = false)
        {
            DecisionHistory.Add(new SolDecisionLog
            {
                sol = sol,
                summaryUz = uz,
                summaryEn = en,
                isWarning = warning
            });
        }

        public void TickRealtime(float dt, float dustOpacity, bool isNight = false)
        {
            float gen = isNight ? 1.2f : EstimateSolarGeneration(dustOpacity);
            float demand = IsBunkerActive ? 1.5f : TotalPowerDemand();
            float powerNetPerSec = (gen - demand) * 0.06f;

            if (currentRoverTask == RoverTaskType.CleanSolar)
                solarDust = Mathf.Max(0f, solarDust - dt * 0.025f);
            else
                solarDust = Mathf.Clamp01(solarDust + dustOpacity * dt * 0.008f);

            float lifeRate = habitatLevel == 0 ? -0.30f : (habitatLevel >= 2 ? 0.05f : -0.08f);
            if (greenhouseLevel == 0) lifeRate -= 0.10f;
            if (labLevel >= 3) lifeRate -= 0.05f;

            // -80C Martian Night Freeze mechanic: heaters keep O2 & water pipes from bursting
            nightFreezeActive = isNight && !heatersEnabled && !IsBunkerActive;
            if (isNight)
            {
                if (heatersEnabled)
                    powerNetPerSec -= 0.24f;
                else if (!IsBunkerActive)
                    lifeRate -= 0.36f;
            }

            float shieldRate = (shieldLevel - 1) * 0.06f + regolithBlocks * 0.015f - 0.05f;
            if (meteorDamaged) shieldRate -= 0.18f;

            if (IsBunkerActive)
            {
                bunkerTimer = Mathf.Max(0f, bunkerTimer - dt);
                shieldRate += 0.75f;
                lifeRate -= 0.05f;
                powerNetPerSec -= 0.15f;
            }

            float eff = EfficiencyMultiplier;
            float scienceRate = (labLevel * 0.09f + (currentRoverTask == RoverTaskType.MineWaterIce ? 0.08f : 0f)) * eff;
            if (antennaMisaligned) scienceRate *= 0.25f;

            // Dark-Sky Telescope Mode: turns off base exterior lights to observe Earth & asteroids cleanly
            if (telescopeMode && !IsBunkerActive)
            {
                scienceRate += (isNight ? 0.42f : 0.14f) * eff;
                telescopeObsSeconds += dt;
            }

            // Sabatier ISRU Fuel passive generation when CommsLab / Cargo powered
            float fuelRate = (labLevel >= 1 && power > 28f && !IsBunkerActive) ? (0.14f * eff) : 0f;
            if (currentRoverTask == RoverTaskType.MineWaterIce) fuelRate += 0.08f;

            float moraleRate = -0.10f;
            if (greenhouseLevel >= 2 && !cropsWilted) moraleRate += 0.04f;

            ApplyDirectDelta(powerNetPerSec * dt, lifeRate * dt, shieldRate * dt, scienceRate * dt, fuelRate * dt, moraleRate * dt);
        }

        public void ResolveEndOfSol(int sol, float dustOpacity)
        {
            float gen = EstimateSolarGeneration(dustOpacity);
            float demand = TotalPowerDemand();
            float powerDelta = (gen - demand) * 4.2f;

            if (heatersEnabled)
                powerDelta -= 4.5f;

            float lifeDelta = 0f;
            switch (habitatLevel)
            {
                case 0: lifeDelta -= 22f; break;
                case 1: lifeDelta -= 6f; break;
                case 2: lifeDelta += 5f; break;
                case 3: lifeDelta += 10f; break;
            }

            bool wasWilted = cropsWilted;
            if (greenhouseLevel == 0)
            {
                cropsWilted = true;
                lifeDelta -= 9f;
                AddLog(sol,
                    $"Sol {sol}: Issiqxona o'chirildi -> o'simliklar so'ldi (ertangi O2/oziq tiklanishi 50% kamayadi!).",
                    $"Sol {sol}: Greenhouse shut off -> crops wilted (next Sol O2/food recovery cut 50%!).",
                    true);
            }
            else
            {
                float cropGain = greenhouseLevel == 1 ? 2f : (greenhouseLevel == 2 ? 6f : 10f);
                if (wasWilted) cropGain *= 0.5f;
                lifeDelta += cropGain;
                cropsWilted = greenhouseLevel < 2 && wasWilted;
            }

            if (labLevel == 3)
                lifeDelta -= 4f;

            float shieldDelta = (shieldLevel - 1.5f) * 6.5f + regolithBlocks * 2.2f;
            if (meteorDamaged) shieldDelta -= 6f;
            float scienceDelta = labLevel * 6.5f * EfficiencyMultiplier;
            float fuelDelta = 5.5f * EfficiencyMultiplier;

            switch (currentRoverTask)
            {
                case RoverTaskType.CleanSolar:
                    solarDust = Mathf.Max(0f, solarDust - 0.55f);
                    powerDelta += 6f;
                    AddLog(sol,
                        $"Sol {sol}: Rover quyosh panellarini changdan tozaladi (+Power, lekin muz qazilmadi).",
                        $"Sol {sol}: Rover cleaned solar panels (+Power, skipped ice mining).");
                    break;

                case RoverTaskType.MineWaterIce:
                    lifeDelta += 7f;
                    scienceDelta += 6f;
                    fuelDelta += 6f;
                    AddLog(sol,
                        $"Sol {sol}: Rover kraterdan suv-muz qazidi (+Life, +Science & +Yoqilg'i).",
                        $"Sol {sol}: Rover mined crater water-ice (+Life, +Science & +Fuel).");
                    break;

                case RoverTaskType.HaulRegolith:
                    if (regolithBlocks < 4) regolithBlocks++;
                    shieldDelta += 7f;
                    AddLog(sol,
                        $"Sol {sol}: Rover regolit tuprog'i tashib himoya devorini kuchaytirdi (+Shield).",
                        $"Sol {sol}: Rover hauled Mars regolith blocks to reinforce radiation walls (+Shield).");
                    break;
            }

            if (power + powerDelta < 25f)
            {
                AddLog(sol,
                    $"Sol {sol}: Quvvat taqchilligi! Talab ({demand:0}) quyosh ishlab chiqarishidan ({gen:0.0}) yuqori.",
                    $"Sol {sol}: Power deficit! Demand ({demand:0}) exceeded solar output ({gen:0.0}).",
                    true);
            }

            ApplyDirectDelta(powerDelta, lifeDelta, shieldDelta, scienceDelta, fuelDelta, -3f);
            RecordBlackBoxPoint(sol);
        }

        public bool IsFailed(out string failReasonUz, out string failReasonEn)
        {
            if (power <= 0.01f)
            {
                failReasonUz = "Batareya va quyosh quvvati 0% ga tushdi — baza isitish tizimi to'xtadi (-80°C Mars kechasi).";
                failReasonEn = "Power dropped to 0% — base heaters failed during the -80°C Martian night.";
                return true;
            }
            if (lifeSupport <= 0.01f)
            {
                failReasonUz = "Hayot ta'minoti (O2 va suv) 0% ga tushdi — ekipaj zudlik bilan evakuatsiya qilindi.";
                failReasonEn = "Life Support (O2 & water) dropped to 0% — emergency crew evacuation ordered.";
                return true;
            }
            if (shielding <= 0.01f)
            {
                failReasonUz = "Radiatsiya himoyasi 0% ga tushdi — quyosh nurlanishi xavfsiz chegaradan oshdi.";
                failReasonEn = "Radiation Shielding reached 0% — radiation dose exceeded safe crew limits.";
                return true;
            }

            failReasonUz = "";
            failReasonEn = "";
            return false;
        }
    }
}
