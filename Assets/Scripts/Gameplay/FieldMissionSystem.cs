using System;
using System.Collections.Generic;
using UnityEngine;
using MarsOutpost.Core;
using MarsOutpost.Data;
using MarsOutpost.World3D;

namespace MarsOutpost.Gameplay
{
    public enum QuestKind
    {
        ScanIceDrill,
        ScanMeteorSite,
        ScanLakebedFossil,
        CalibrateWeatherMast,
        HaulQuarryRegolith,
        CollectSupplyCrate,
        LowGravJumps,
        GreetCrewmates,
        RoverCleanSolar,
        RoverMineIce,
        // 3D Indoor Pod Quests
        CommandHoloSync,
        PrintCosmicPizza,
        HydroBioNurture,
        GeoCrystalAnalysis,
        TrashToGasRecycle,
        SabatierRocketFuel,
        SuitPressurize,
        MedBioScan,
        TelemetryEarthSync
    }

    [Serializable]
    public class ActiveFieldQuest
    {
        public QuestKind kind;
        public string titleUz;
        public string titleEn;
        public int targetCount;
        public int currentCount;
        public bool completed;
        public float rewardScience;
        public float rewardPower;
        public float rewardLife;
        public float rewardShield;
    }

    /// <summary>
    /// Stores player cadet profile (name, selected human hero, mission specialization)
    /// and drives interactive Mars field quests (Zadaniyalar) so kids stay engaged exploring.
    /// </summary>
    public class FieldMissionSystem : MonoBehaviour
    {
        public string CadetName { get; private set; } = "Kadet";
        public int SelectedHeroIndex { get; private set; }
        public CadetSpecialization Specialization { get; private set; } = CadetSpecialization.BotanyLife;

        public List<ActiveFieldQuest> ActiveQuests { get; } = new List<ActiveFieldQuest>();
        public int CompletedTotalCount { get; private set; }

        public event Action<string, string, bool> OnToastNotification;
        public event Action OnQuestsChanged;

        private readonly List<QuestKind> _questDeck = new List<QuestKind>
        {
            QuestKind.CommandHoloSync,
            QuestKind.PrintCosmicPizza,
            QuestKind.HydroBioNurture,
            QuestKind.GeoCrystalAnalysis,
            QuestKind.SabatierRocketFuel,
            QuestKind.ScanIceDrill,
            QuestKind.TrashToGasRecycle,
            QuestKind.SuitPressurize,
            QuestKind.MedBioScan,
            QuestKind.GreetCrewmates,
            QuestKind.TelemetryEarthSync,
            QuestKind.ScanMeteorSite,
            QuestKind.RoverCleanSolar,
            QuestKind.CalibrateWeatherMast,
            QuestKind.ScanLakebedFossil,
            QuestKind.HaulQuarryRegolith,
            QuestKind.CollectSupplyCrate,
            QuestKind.LowGravJumps,
            QuestKind.RoverMineIce
        };

        private int _deckCursor;

        public void SetCadetProfile(string cadetName, int heroIndex, CadetSpecialization spec)
        {
            CadetName = string.IsNullOrWhiteSpace(cadetName)
                ? LocalizationMgr.Pick("Kadet", "Cadet")
                : cadetName.Trim();
            if (CadetName.Length > 18) CadetName = CadetName.Substring(0, 18);
            SelectedHeroIndex = Mathf.Clamp(heroIndex, 0, 3);
            Specialization = spec;
        }

        public void ApplySpecializationBonus(OutpostResourceSystem res)
        {
            if (res == null) return;
            switch (Specialization)
            {
                case CadetSpecialization.BotanyLife:
                    res.ApplyDirectDelta(0f, 10f, 0f, 3f);
                    break;
                case CadetSpecialization.SolarRobotics:
                    res.ApplyDirectDelta(10f, 0f, 0f, 3f);
                    break;
                case CadetSpecialization.ShieldEngineer:
                    res.ApplyDirectDelta(0f, 0f, 10f, 2f);
                    res.regolithBlocks = Mathf.Min(4, res.regolithBlocks + 1);
                    break;
                case CadetSpecialization.DeepScience:
                    res.ApplyDirectDelta(0f, 0f, 0f, 10f);
                    break;
            }
        }

        public void ResetQuests()
        {
            ActiveQuests.Clear();
            CompletedTotalCount = 0;
            _deckCursor = 0;
            for (int i = 0; i < 3; i++)
                EnqueueNextQuest();
            OnQuestsChanged?.Invoke();
        }

        public void RecordJump(OutpostResourceSystem res) => ProgressQuest(QuestKind.LowGravJumps, res);
        public void RecordCrewGreeting(OutpostResourceSystem res) => ProgressQuest(QuestKind.GreetCrewmates, res);

        public void RecordRoverTask(RoverTaskType task, OutpostResourceSystem res)
        {
            if (task == RoverTaskType.CleanSolar) ProgressQuest(QuestKind.RoverCleanSolar, res);
            else if (task == RoverTaskType.MineWaterIce) ProgressQuest(QuestKind.RoverMineIce, res);
        }

        public void RecordLandmarkScan(FieldLandmarkType landmark, OutpostResourceSystem res)
        {
            switch (landmark)
            {
                case FieldLandmarkType.IceCoreDrill: ProgressQuest(QuestKind.ScanIceDrill, res); break;
                case FieldLandmarkType.MeteorSampleSite: ProgressQuest(QuestKind.ScanMeteorSite, res); break;
                case FieldLandmarkType.AncientLakebedFossil: ProgressQuest(QuestKind.ScanLakebedFossil, res); break;
                case FieldLandmarkType.MarsWeatherMast: ProgressQuest(QuestKind.CalibrateWeatherMast, res); break;
                case FieldLandmarkType.RegolithQuarry: ProgressQuest(QuestKind.HaulQuarryRegolith, res); break;
                case FieldLandmarkType.SupplyDropCrate: ProgressQuest(QuestKind.CollectSupplyCrate, res); break;
            }
        }

        public void RecordInteriorTask(InteriorTaskKind task, OutpostResourceSystem res)
        {
            switch (task)
            {
                case InteriorTaskKind.CommandMap: ProgressQuest(QuestKind.CommandHoloSync, res); break;
                case InteriorTaskKind.FoodPrinter: ProgressQuest(QuestKind.PrintCosmicPizza, res); break;
                case InteriorTaskKind.HydroControl: ProgressQuest(QuestKind.HydroBioNurture, res); break;
                case InteriorTaskKind.GeoLab: ProgressQuest(QuestKind.GeoCrystalAnalysis, res); break;
                case InteriorTaskKind.TrashReactor: ProgressQuest(QuestKind.TrashToGasRecycle, res); break;
                case InteriorTaskKind.SabatierFuel: ProgressQuest(QuestKind.SabatierRocketFuel, res); break;
                case InteriorTaskKind.SuitLocker: ProgressQuest(QuestKind.SuitPressurize, res); break;
                case InteriorTaskKind.MedBay: ProgressQuest(QuestKind.MedBioScan, res); break;
                case InteriorTaskKind.TelemetryRack: ProgressQuest(QuestKind.TelemetryEarthSync, res); break;
            }
        }

        private void ProgressQuest(QuestKind kind, OutpostResourceSystem res)
        {
            bool anyChanged = false;
            for (int i = 0; i < ActiveQuests.Count; i++)
            {
                var q = ActiveQuests[i];
                if (q.completed || q.kind != kind) continue;

                q.currentCount = Mathf.Min(q.targetCount, q.currentCount + 1);
                anyChanged = true;

                if (q.currentCount >= q.targetCount)
                {
                    q.completed = true;
                    CompletedTotalCount++;
                    res?.ApplyDirectDelta(q.rewardPower, q.rewardLife, q.rewardShield, q.rewardScience);

                    string uz = $"ZADANIYA BAJARILDI: {q.titleUz} (+{q.rewardScience:0}% Ilm)";
                    string en = $"QUEST COMPLETE: {q.titleEn} (+{q.rewardScience:0}% Sci)";
                    OnToastNotification?.Invoke(uz, en, true);

                    ActiveQuests.RemoveAt(i);
                    EnqueueNextQuest();
                    break;
                }
            }

            if (anyChanged) OnQuestsChanged?.Invoke();
        }

        private void EnqueueNextQuest()
        {
            for (int attempt = 0; attempt < _questDeck.Count; attempt++)
            {
                QuestKind k = _questDeck[_deckCursor % _questDeck.Count];
                _deckCursor++;
                bool alreadyActive = false;
                foreach (var a in ActiveQuests)
                {
                    if (a.kind == k) { alreadyActive = true; break; }
                }
                if (!alreadyActive)
                {
                    ActiveQuests.Add(CreateQuest(k));
                    return;
                }
            }
        }

        private static ActiveFieldQuest CreateQuest(QuestKind kind)
        {
            switch (kind)
            {
                case QuestKind.ScanIceDrill:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Shimoli-G'arbda Muz Qudug'ini skanerlang [E]",
                        titleEn = "Scan NW Ice Core Drill Rig [E]",
                        targetCount = 1, rewardScience = 6f, rewardLife = 4f
                    };
                case QuestKind.ScanMeteorSite:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Meteorit Krateridan namuna oling [E]",
                        titleEn = "Inspect NE Meteorite Crater [E]",
                        targetCount = 1, rewardScience = 7f, rewardShield = 3f
                    };
                case QuestKind.ScanLakebedFossil:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Qadimgi Jezero ko'li toshini o'rganing [E]",
                        titleEn = "Study Ancient Lakebed Delta Rock [E]",
                        targetCount = 1, rewardScience = 7f
                    };
                case QuestKind.CalibrateWeatherMast:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Mars Ob-havo Minorasini sozlang [E]",
                        titleEn = "Calibrate Mars Weather Mast [E]",
                        targetCount = 1, rewardScience = 5f, rewardPower = 5f
                    };
                case QuestKind.HaulQuarryRegolith:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Janubi-Sharqda Regolit Karyerini tekshiring",
                        titleEn = "Inspect SE Regolith Quarry [E]",
                        targetCount = 1, rewardScience = 4f, rewardShield = 6f
                    };
                case QuestKind.CollectSupplyCrate:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Yuk Kemasi yonidagi ta'minotni oching [E]",
                        titleEn = "Open Cargo Pad Supply Crate [E]",
                        targetCount = 1, rewardScience = 4f, rewardPower = 6f, rewardLife = 4f
                    };
                case QuestKind.LowGravJumps:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "0.38g Mars tortishida [Space] bilan sakrang",
                        titleEn = "Test 0.38g Mars Jump with [Space]",
                        targetCount = 3, rewardScience = 5f
                    };
                case QuestKind.GreetCrewmates:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Ekipaj oldiga borib [F] bilan salomlashing",
                        titleEn = "Wave [F] near your Mars Crewmates",
                        targetCount = 2, rewardScience = 5f, rewardLife = 5f
                    };
                case QuestKind.RoverCleanSolar:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Roverga quyosh panelini tozalashni buyuring",
                        titleEn = "Order Rover to Clean Solar Panels",
                        targetCount = 1, rewardScience = 4f, rewardPower = 6f
                    };
                case QuestKind.CommandHoloSync:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Bosh Markaz ichiga kirib 3D Gologrammani sozlang [E]",
                        titleEn = "Enter Command Pod: Sync 3D Mars Hologram [E]",
                        targetCount = 1, rewardScience = 6f, rewardPower = 5f
                    };
                case QuestKind.PrintCosmicPizza:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Yashash Podida 3D Kosmik Pitsa chiqaring [E]",
                        titleEn = "Crew Pod: Print 3D Cosmic Pizza [E]",
                        targetCount = 1, rewardScience = 4f, rewardLife = 5f
                    };
                case QuestKind.HydroBioNurture:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Issiqxona ichida 3D O'simliklarga ozuqa bering [E]",
                        titleEn = "Bio-Dome Inside: Boost 3D Hydroponic Crops [E]",
                        targetCount = 1, rewardScience = 5f, rewardLife = 8f
                    };
                case QuestKind.GeoCrystalAnalysis:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Geo-Lab ichida Lazer bilan Kristallni tekshiring [E]",
                        titleEn = "Geo-Lab Inside: Laser-Scan 3D Crystal [E]",
                        targetCount = 1, rewardScience = 9f
                    };
                case QuestKind.TrashToGasRecycle:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Yuk Podida Chiqindidan Metan/Suv oling [E]",
                        titleEn = "Cargo Pod Inside: Run Trash-to-Gas Reactor [E]",
                        targetCount = 1, rewardScience = 5f, rewardLife = 5f
                    };
                case QuestKind.SabatierRocketFuel:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Yuk Podida Sabatier Raketa Yoqilg'i yig'ing [E]",
                        titleEn = "Cargo Pod Inside: Synthesize Sabatier Fuel [E]",
                        targetCount = 1, rewardScience = 5f, rewardPower = 4f
                    };
                case QuestKind.SuitPressurize:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Shlyuz ichida Artemis Skafandrini tekshiring [E]",
                        titleEn = "Airlock Pod: Pressurize EVA Suit Dock [E]",
                        targetCount = 1, rewardScience = 4f, rewardShield = 6f
                    };
                case QuestKind.MedBioScan:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Med-Bay ichida Bio-Kapsula skanerini yoqing [E]",
                        titleEn = "Med-Bay Pod: Run Bio-Recovery Vitals Scan [E]",
                        targetCount = 1, rewardScience = 5f, rewardLife = 7f
                    };
                case QuestKind.TelemetryEarthSync:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Aloqa Podida Deep-Space Telemetriya yuboring [E]",
                        titleEn = "Comms Pod: Transmit Deep-Space Telemetry [E]",
                        targetCount = 1, rewardScience = 8f
                    };
                default:
                    return new ActiveFieldQuest
                    {
                        kind = kind,
                        titleUz = "Roverga Muz Qazish missiyasini yuboring",
                        titleEn = "Dispatch Rover to Mine Water-Ice",
                        targetCount = 1, rewardScience = 6f, rewardLife = 4f
                    };
            }
        }
    }
}
