using UnityEngine;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;

namespace MarsOutpost.World3D
{
    public enum OutdoorToolKind
    {
        AntennaManualAlign,
        MeteorRepairSite,
        TimeCapsuleMonument,
        SabatierFuelPlant
    }

    /// <summary>
    /// Interactive Mars rock_crystals outcrop: Astronaut fires a Perseverance SuperCam
    /// laser beam on [E] or click to uncover subsurface water-ice or rare minerals.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class CrystalScanTarget : MonoBehaviour
    {
        public string sampleNameUz = "Gematit Kristalli";
        public string sampleNameEn = "Hematite Crystal";
        public bool yieldsWaterIce = true;
        public Transform approachSpot;
        public Renderer ringRenderer;

        private float _cooldown;
        private bool _highlighted;

        public bool IsReady => _cooldown <= 0f;

        public Vector3 GetApproachPoint()
        {
            return approachSpot != null ? approachSpot.position : transform.position + transform.forward * 2.6f;
        }

        public void SetHighlighted(bool on)
        {
            _highlighted = on;
            RefreshRing();
        }

        private void Update()
        {
            if (_cooldown > 0f)
            {
                _cooldown = Mathf.Max(0f, _cooldown - Time.deltaTime);
                if (_cooldown <= 0f) RefreshRing();
            }
        }

        public bool TryLaserScan(OutpostResourceSystem res, int sol, out string msgUz, out string msgEn)
        {
            if (!IsReady)
            {
                int sec = Mathf.CeilToInt(_cooldown);
                msgUz = $"{sampleNameUz} qayta zaryadlanmoqda ({sec}s)...";
                msgEn = $"{sampleNameEn} cooling down ({sec}s)...";
                return false;
            }

            _cooldown = 35f;
            if (res != null)
            {
                res.crystalsScannedCount++;
                if (yieldsWaterIce)
                {
                    res.ApplyDirectDelta(0f, 6f, 0f, 9f, 4f, 2f);
                    res.AddTimeCapsuleArtifact(
                        $"Sol {sol}: {sampleNameUz} ichidan yer osti suv-muzi topildi!",
                        $"Sol {sol}: Subsurface water-ice detected inside {sampleNameEn}!");
                    msgUz = $"LAZER SKANER ({sampleNameUz}): Yer osti SUV-MUZ topildi! (+6% Hayot, +9% Ilm, +4% Yoqilg'i)";
                    msgEn = $"LASER SCAN ({sampleNameEn}): Subsurface WATER-ICE found! (+6% Life, +9% Sci, +4% Fuel)";
                }
                else
                {
                    res.ApplyDirectDelta(3f, 0f, 2f, 11f, 6f, 2f);
                    res.AddTimeCapsuleArtifact(
                        $"Sol {sol}: Nodir {sampleNameUz} minerali lazer bilan tahlil qilindi!",
                        $"Sol {sol}: Rare {sampleNameEn} mineral analyzed via SuperCam laser!");
                    msgUz = $"LAZER SKANER ({sampleNameUz}): Nodir mineral topildi! (+11% Ilm, +6% Yoqilg'i)";
                    msgEn = $"LASER SCAN ({sampleNameEn}): Rare mineral discovered! (+11% Sci, +6% Fuel)";
                }
            }
            else
            {
                msgUz = "Lazer skanerlash yakunlandi!";
                msgEn = "Laser scan complete!";
            }

            RefreshRing();
            return true;
        }

        public string GetPromptLabel()
        {
            if (!IsReady)
                return LocalizationMgr.Pick($"{sampleNameUz} ({Mathf.CeilToInt(_cooldown)}s)", $"{sampleNameEn} ({Mathf.CeilToInt(_cooldown)}s)");
            return LocalizationMgr.Pick($"[E] Lazer Skaner: {sampleNameUz}", $"[E] Laser Scan: {sampleNameEn}");
        }

        private void RefreshRing()
        {
            if (ringRenderer == null || ringRenderer.material == null) return;
            Color c = !IsReady
                ? new Color(0.4f, 0.45f, 0.5f, 0.18f)
                : (_highlighted ? MarsPalette.PowerGold : MarsPalette.IceCrystal);
            c.a = _highlighted ? 0.72f : (IsReady ? 0.35f : 0.15f);
            ringRenderer.material.color = c;
        }
    }

    /// <summary>
    /// Interactive outdoor NASA engineering stations:
    /// - EVA Antenna Manual Wrench Alignment
    /// - Meteoroid Impact Crater Repair
    /// - Mars Historic Time Capsule Monument
    /// - Sabatier ISRU Rocket Fuel Reactor
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class OutdoorEngineeringTarget : MonoBehaviour
    {
        public OutdoorToolKind toolKind;
        public Transform approachSpot;
        public Renderer indicatorRenderer;
        public Renderer ringRenderer;

        private float _cooldown;
        private bool _highlighted;

        public Vector3 GetApproachPoint()
        {
            return approachSpot != null ? approachSpot.position : transform.position + transform.forward * 2.5f;
        }

        public void SetHighlighted(bool on)
        {
            _highlighted = on;
        }

        private void Update()
        {
            if (_cooldown > 0f)
                _cooldown = Mathf.Max(0f, _cooldown - Time.deltaTime);

            if (indicatorRenderer != null && indicatorRenderer.material != null)
            {
                float p = 0.65f + 0.35f * Mathf.Sin(Time.time * (_highlighted ? 6f : 2.5f));
                Color col = toolKind switch
                {
                    OutdoorToolKind.AntennaManualAlign => MarsPalette.WarningAmber,
                    OutdoorToolKind.MeteorRepairSite   => MarsPalette.DangerRed,
                    OutdoorToolKind.TimeCapsuleMonument=> MarsPalette.PowerGold,
                    _ => MarsPalette.ShieldCyan
                };
                if (indicatorRenderer.material.HasProperty("_EmissionColor"))
                    indicatorRenderer.material.SetColor("_EmissionColor", col * (p * 1.6f));
            }
        }

        public bool TryInteract(OutpostResourceSystem res, int sol, out string msgUz, out string msgEn)
        {
            if (res == null)
            {
                msgUz = "Tayyor";
                msgEn = "Ready";
                return false;
            }

            switch (toolKind)
            {
                case OutdoorToolKind.AntennaManualAlign:
                    if (!res.antennaMisaligned && _cooldown > 0f)
                    {
                        msgUz = "Aloqa antennasi hozir Yer tomonga aniq yo'naltirilgan!";
                        msgEn = "Earth Deep-Space Antenna is already cleanly aligned!";
                        return false;
                    }
                    res.antennaMisaligned = false;
                    res.evaRepairsCount++;
                    _cooldown = 25f;
                    // EVA spacewalk outside exposes astronaut to high cosmic radiation (-10% Shield)
                    res.ApplyDirectDelta(6f, 0f, -10f, 14f, 0f, 3f);
                    res.AddLog(sol,
                        $"Sol {sol}: Astronavt EVA chiqib antennani kalit bilan to'g'riladi (+14% Ilm, -10% Qalqon).",
                        $"Sol {sol}: Astronaut aligned Earth Dish via EVA spacewalk (+14% Sci, -10% Shield).");
                    res.AddTimeCapsuleArtifact(
                        $"Sol {sol}: Kuchli Mars bo'ronidan keyin antenna EVA kaliti bilan tuzatildi.",
                        $"Sol {sol}: Earth dish repaired manually during EVA windstorm.");
                    msgUz = "EVA TA'MIR: Asosiy antenna Yerga to'g'rilandi! (+14% Ilm, +6% Quvvat, -10% Radiatsiya)";
                    msgEn = "EVA REPAIR: Earth Dish realigned! (+14% Science, +6% Power, -10% Shield rads)";
                    return true;

                case OutdoorToolKind.MeteorRepairSite:
                    if (!res.meteorDamaged && _cooldown > 0f)
                    {
                        msgUz = "Baza korpusida meteorit shikasti yo'q.";
                        msgEn = "No unpatched meteoroid hull damage detected.";
                        return false;
                    }
                    res.meteorDamaged = false;
                    res.evaRepairsCount++;
                    _cooldown = 22f;
                    res.ApplyDirectDelta(-8f, -5f, 15f, 8f, 0f, 2f);
                    res.AddLog(sol,
                        $"Sol {sol}: Meteorit zarbasi oqibati tuzatildi (-8% Power, -5% O2 -> +15% Qalqon).",
                        $"Sol {sol}: Meteorite hull impact sealed (-8% Power, -5% O2 -> +15% Shield).");
                    msgUz = "METEORIT TA'MIRI: Modul korpusi muhrlandi! (+15% Qalqon, +8% Ilm)";
                    msgEn = "METEOR PATCHED: Module hull sealed! (+15% Shield, +8% Science)";
                    return true;

                case OutdoorToolKind.TimeCapsuleMonument:
                    int count = res.TimeCapsuleUz.Count;
                    res.timeCapsuleSealed = true;
                    if (_cooldown > 0f)
                    {
                        msgUz = $"Tarixiy Xotira Kapsulasi yangilandi ({count} ta kashfiyot saqlangan).";
                        msgEn = $"Historic Time Capsule updated ({count} Mars artifacts stored).";
                        return false;
                    }
                    _cooldown = 30f;
                    res.ApplyDirectDelta(0f, 0f, 0f, 14f, 0f, 8f);
                    res.AddTimeCapsuleArtifact(
                        $"Sol {sol}: Kadet missiyaning oltin Xotira Kapsulasini Jezero Kraterida muhrladi!",
                        $"Sol {sol}: Cadet sealed the Golden Mars Time Capsule at Jezero Crater!");
                    msgUz = $"TARIXIY XOTIRA KAPSULASI MUHRLANDI! ({res.TimeCapsuleUz.Count} ta kashfiyot & surat saqlandi, +14% Ilm)";
                    msgEn = $"MARS TIME CAPSULE SEALED! ({res.TimeCapsuleEn.Count} discoveries archived for future colonists, +14% Sci)";
                    return true;

                case OutdoorToolKind.SabatierFuelPlant:
                    if (_cooldown > 0f)
                    {
                        msgUz = $"Sabatier zavodi sovimoqda ({Mathf.CeilToInt(_cooldown)}s)...";
                        msgEn = $"Sabatier reactor cooling ({Mathf.CeilToInt(_cooldown)}s)...";
                        return false;
                    }
                    _cooldown = 18f;
                    res.ApplyDirectDelta(-6f, -5f, 0f, 5f, 22f, 2f);
                    msgUz = $"SABATIER YOQILG'I ZAVODI: +22% Raketa Yoqilg'isi tayyorlandi! (Jami: {res.rocketFuel:0}%)";
                    msgEn = $"SABATIER ISRU PLANT: +22% Return Rocket Fuel synthesized! (Total: {res.rocketFuel:0}%)";
                    return true;
            }

            msgUz = "Vazifa bajarildi!";
            msgEn = "Completed!";
            return true;
        }

        public string GetPromptLabel(OutpostResourceSystem res)
        {
            switch (toolKind)
            {
                case OutdoorToolKind.AntennaManualAlign:
                    return res != null && res.antennaMisaligned
                        ? LocalizationMgr.Pick("[E] Antennani Kalit Bilan To'g'rilash (EVA!)", "[E] Align Tilted Dish (EVA Wrench!)")
                        : LocalizationMgr.Pick("[E] Antennani Tekshirish", "[E] Inspect Earth Dish");
                case OutdoorToolKind.MeteorRepairSite:
                    return res != null && res.meteorDamaged
                        ? LocalizationMgr.Pick("[E] Meteorit Zararini Tuzatish!", "[E] Patch Meteor Impact Damage!")
                        : LocalizationMgr.Pick("[E] Meteorit Kraterini Tekshirish", "[E] Inspect Impact Crater");
                case OutdoorToolKind.TimeCapsuleMonument:
                    return LocalizationMgr.Pick("[E] NASA Xotira Kapsulasini Muhrlash", "[E] Seal Mars Time Capsule");
                case OutdoorToolKind.SabatierFuelPlant:
                    return _cooldown > 0f
                        ? LocalizationMgr.Pick($"Sabatier Zavodi ({Mathf.CeilToInt(_cooldown)}s)", $"Sabatier Plant ({Mathf.CeilToInt(_cooldown)}s)")
                        : LocalizationMgr.Pick("[E] Sabatier Raketa Yoqilg'isi Ishlab Chiqarish", "[E] Synthesize Rocket Fuel (Sabatier)");
                default:
                    return "[E] Interact";
            }
        }
    }
}
