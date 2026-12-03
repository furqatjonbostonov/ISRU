using UnityEngine;
using MarsOutpost.Core;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;
using MarsOutpost.UI;

namespace MarsOutpost.World3D
{
    public enum InteriorTaskKind
    {
        CommandMap,
        SuitLocker,
        MedBay,
        GeoLab,
        CrewQuarters,
        CargoBay,
        HydroControl,
        TelemetryRack,
        FoodPrinter,
        TrashReactor,
        SabatierFuel,
        EmergencyBunker
    }

    /// <summary>
    /// Interactive workstation inside walkable Mars dome pods (Hologram Table, Cosmic Food Printer,
    /// Trash-to-Gas Reactor, Sabatier Fuel Unit, Emergency Bunker Hatch, Bio-Dome Hydroponics, etc.).
    /// </summary>
    public class InteriorWorkstation : MonoBehaviour
    {
        public InteriorTaskKind taskKind;
        public Transform approachSpot;
        public Transform animatedSpinner;
        public Renderer ringRenderer;

        [Header("Rewards & Costs")]
        public float rewardPower;
        public float rewardLife;
        public float rewardShield;
        public float rewardScience;
        public float rewardFuel;
        public float rewardMorale;

        private float _cooldownTimer;
        private bool _highlighted;
        private Color _baseRingCol = new Color(0.25f, 0.85f, 1f, 0.35f);

        public bool IsReady => _cooldownTimer <= 0f;
        public float CooldownRemaining => Mathf.Max(0f, _cooldownTimer);

        private void Start()
        {
            if (ringRenderer != null && ringRenderer.sharedMaterial != null)
                _baseRingCol = ringRenderer.sharedMaterial.color;
        }

        public Vector3 GetApproachPoint()
        {
            return approachSpot != null ? approachSpot.position : transform.position + transform.forward * 2.2f;
        }

        public void SetHighlighted(bool on)
        {
            _highlighted = on;
            RefreshVisual();
        }

        public bool TryExecute(OutpostResourceSystem res, out string msgUz, out string msgEn)
        {
            if (!IsReady)
            {
                int sec = Mathf.CeilToInt(_cooldownTimer);
                msgUz = $"{GetTitleUz()} tayyorlanmoqda ({sec}s)...";
                msgEn = $"{GetTitleEn()} recharging ({sec}s)...";
                return false;
            }

            float eff = res != null ? res.EfficiencyMultiplier : 1f;
            _cooldownTimer = res != null && res.crewMorale >= 85f ? 14f : 20f;

            if (res != null)
            {
                res.ApplyDirectDelta(
                    rewardPower,
                    rewardLife,
                    rewardShield,
                    rewardScience * eff,
                    rewardFuel * eff,
                    rewardMorale);

                if (taskKind == InteriorTaskKind.FoodPrinter)
                {
                    res.crewMorale = 100f;
                    res.pizzaPrintedCount++;
                }
                else if (taskKind == InteriorTaskKind.TrashReactor)
                {
                    res.trashRecycledCount++;
                }
                else if (taskKind == InteriorTaskKind.HydroControl)
                {
                    res.cropsWilted = false;
                }
                else if (taskKind == InteriorTaskKind.EmergencyBunker)
                {
                    res.bunkerTimer = 14f;
                    res.bunkerUsedCount++;
                }
            }

            RefreshVisual();
            msgUz = GetDoneToastUz();
            msgEn = GetDoneToastEn();
            return true;
        }

        public string GetPromptLabel()
        {
            if (!IsReady)
                return LocalizationMgr.Pick(
                    $"{GetTitleUz()} ({Mathf.CeilToInt(_cooldownTimer)}s)",
                    $"{GetTitleEn()} ({Mathf.CeilToInt(_cooldownTimer)}s)");

            return LocalizationMgr.Pick($"[E] {GetTitleUz()}", $"[E] {GetTitleEn()}");
        }

        private void Update()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer <= 0f)
                {
                    _cooldownTimer = 0f;
                    RefreshVisual();
                }
            }

            if (animatedSpinner != null)
            {
                float spd = IsReady ? 55f : 12f;
                animatedSpinner.Rotate(Vector3.up, spd * Time.deltaTime, Space.World);
            }
        }

        private void RefreshVisual()
        {
            if (ringRenderer == null || ringRenderer.sharedMaterial == null) return;
            Color c = !IsReady
                ? new Color(0.45f, 0.50f, 0.58f, 0.25f)
                : (_highlighted ? MarsPalette.PowerGold : _baseRingCol);
            var m = ringRenderer.material;
            m.color = c;
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * (_highlighted ? 2.1f : 0.9f));
            }
        }

        private string GetTitleUz() => taskKind switch
        {
            InteriorTaskKind.CommandMap      => "Mars Gologrammasini Sozlash",
            InteriorTaskKind.SuitLocker      => "Skafandr Kislorodini To'ldirish",
            InteriorTaskKind.MedBay          => "Ekipaj Tibbiy Tekshiruvi",
            InteriorTaskKind.GeoLab          => "Kristall & Tog' Jinsi Tahlili",
            InteriorTaskKind.CrewQuarters    => "Ekipaj Dam & Ozuqa Nazorati",
            InteriorTaskKind.CargoBay        => "Yuk & Batareyalarni Tekshirish",
            InteriorTaskKind.HydroControl    => "Issiqxona O'simliklariga Suv & UV",
            InteriorTaskKind.TelemetryRack   => "Yerga Aloqa Signalini Sozlash",
            InteriorTaskKind.FoodPrinter     => "3D Printer: Kosmik Pitsa Tayyorlash!",
            InteriorTaskKind.TrashReactor    => "Chiqindini Metan & Suvga Aylantirish",
            InteriorTaskKind.SabatierFuel    => "Sabatier Raketa Yoqilg'isi Olish",
            InteriorTaskKind.EmergencyBunker => "Qutqaruv Bunkeri Lyukini Ochish",
            _ => "Ichki Qurilma"
        };

        private string GetTitleEn() => taskKind switch
        {
            InteriorTaskKind.CommandMap      => "Calibrate Mars Holo-Map",
            InteriorTaskKind.SuitLocker      => "Recharge EVA Suit O2",
            InteriorTaskKind.MedBay          => "Run Crew Health Scan",
            InteriorTaskKind.GeoLab          => "Analyze Mars Crystal Core",
            InteriorTaskKind.CrewQuarters    => "Check Crew Rations & Rest",
            InteriorTaskKind.CargoBay        => "Sort Cargo & Power Cells",
            InteriorTaskKind.HydroControl    => "Water & UV-Light Bio-Dome Crops",
            InteriorTaskKind.TelemetryRack   => "Tune Earth Telemetry Rack",
            InteriorTaskKind.FoodPrinter     => "3D Print Cosmic Pizza / Burger!",
            InteriorTaskKind.TrashReactor    => "Trash-to-Gas Methane Recycler",
            InteriorTaskKind.SabatierFuel    => "Run Sabatier Rocket Fuel Reactor",
            InteriorTaskKind.EmergencyBunker => "Activate Emergency Bunker Hatch",
            _ => "Station Terminal"
        };

        private string GetDoneToastUz() => taskKind switch
        {
            InteriorTaskKind.CommandMap      => "Mars xaritasi kalibrlandi! (+5% Quvvat, +6% Ilm)",
            InteriorTaskKind.SuitLocker      => "Skafandr bosimi va O2 to'ldirildi! (+8% Hayot, +5% Qalqon)",
            InteriorTaskKind.MedBay          => "Ekipaj sog'lig'i a'lo! (+9% Hayot, +4% Ilm)",
            InteriorTaskKind.GeoLab          => "Mars kristalli tahlil qilindi! (+10% Ilm)",
            InteriorTaskKind.CrewQuarters    => "Ekipaj dam oldi va ozuqa yangilandi! (+7% Hayot, +4% Quvvat)",
            InteriorTaskKind.CargoBay        => "Zaxira batareyalar ulandi! (+10% Quvvat)",
            InteriorTaskKind.HydroControl    => "OSDR Issiqxona sug'orildi va tiklandi! (+11% Hayot, +4% Ilm)",
            InteriorTaskKind.TelemetryRack   => "Yerga ma'lumot uzatildi! (+10% Ilm)",
            InteriorTaskKind.FoodPrinter     => "KOSMIK PITSA TAYYOR! Ekipaj kayfiyati 100% — ishlash +30% tezlashdi!",
            InteriorTaskKind.TrashReactor    => "Chiqindi qayta ishlandi: +16% Metan Yoqilg'i & +7% Suv!",
            InteriorTaskKind.SabatierFuel    => "Sabatier zavodi +20% Raketa Yoqilg'isi tayyorladi!",
            InteriorTaskKind.EmergencyBunker => "QUTQARUV BUNKERI YOQILDI (14s)! Ekipaj yer osti himoyasida!",
            _ => "Vazifa bajarildi!"
        };

        private string GetDoneToastEn() => taskKind switch
        {
            InteriorTaskKind.CommandMap      => "Mars Holo-Map calibrated! (+5% Power, +6% Science)",
            InteriorTaskKind.SuitLocker      => "EVA suit O2 & seal recharged! (+8% Life, +5% Shield)",
            InteriorTaskKind.MedBay          => "Crew medical vitals green! (+9% Life, +4% Science)",
            InteriorTaskKind.GeoLab          => "Martian crystal sample analyzed! (+10% Science)",
            InteriorTaskKind.CrewQuarters    => "Crew rations & rest checked! (+7% Life, +4% Power)",
            InteriorTaskKind.CargoBay        => "Spare batteries routed! (+10% Power)",
            InteriorTaskKind.HydroControl    => "OSDR Bio-Dome watered & lit! (+11% Life, +4% Sci)",
            InteriorTaskKind.TelemetryRack   => "Deep-space Earth packet sent! (+10% Science)",
            InteriorTaskKind.FoodPrinter     => "COSMIC PIZZA SERVED! Crew Morale 100% — +30% Faster Work!",
            InteriorTaskKind.TrashReactor    => "Trash-to-Gas success: +16% Methane Fuel & +7% Recycled Water!",
            InteriorTaskKind.SabatierFuel    => "Sabatier Reactor synthesized +20% Return Rocket Fuel!",
            InteriorTaskKind.EmergencyBunker => "EMERGENCY BUNKER ACTIVE (14s)! Crew shielded underground!",
            _ => "Interior task complete!"
        };
    }
}
