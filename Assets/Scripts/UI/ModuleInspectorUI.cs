using System;
using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Core;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;

namespace MarsOutpost.UI
{
    public class ModuleInspectorUI : MonoBehaviour
    {
        public GameObject panelRoot;
        public Text titleText;
        public Text descText;
        public Text statusText;
        public Text powerLevelText;
        public Text tradeOffHintText;
        public GameObject powerControlsGroup;
        public Text roverDispatchBtnText;

        private ModuleType _currentModule;
        private OutpostResourceSystem _res;
        private Action<RoverTaskType> _onRoverTask;
        private Action _onChanged;

        public void Show(ModuleType module, OutpostResourceSystem res, Action<RoverTaskType> onRoverTask, Action onChanged)
        {
            _currentModule = module;
            _res = res;
            _onRoverTask = onRoverTask;
            _onChanged = onChanged;

            if (panelRoot != null) panelRoot.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        public void OnPowerDelta(int delta)
        {
            if (_res == null || _currentModule == ModuleType.SolarField) return;
            int cur = _res.GetPowerLevel(_currentModule);
            _res.SetPowerLevel(_currentModule, cur + delta);
            _onChanged?.Invoke();
            Refresh();
        }

        public void OnDispatchRoverClicked()
        {
            if (_res == null) return;
            RoverTaskType task = RoverTaskType.IdlePatrol;
            switch (_currentModule)
            {
                case ModuleType.SolarField: task = RoverTaskType.CleanSolar; break;
                case ModuleType.Greenhouse:
                case ModuleType.Habitat: task = RoverTaskType.MineWaterIce; break;
                case ModuleType.ShieldTower: task = RoverTaskType.HaulRegolith; break;
                case ModuleType.CommsLab: task = RoverTaskType.MineWaterIce; break;
            }
            _onRoverTask?.Invoke(task);
            Refresh();
        }

        public void Refresh()
        {
            if (panelRoot == null || !panelRoot.activeSelf || _res == null) return;

            if (titleText != null)
                titleText.text = LocalizationMgr.Pick(HudController.GetModuleNameUz(_currentModule), HudController.GetModuleNameEn(_currentModule));

            bool controllable = _currentModule != ModuleType.SolarField;
            if (powerControlsGroup != null) powerControlsGroup.SetActive(controllable);

            int lvl = _res.GetPowerLevel(_currentModule);
            if (powerLevelText != null)
                powerLevelText.text = $"{lvl} / 3";

            switch (_currentModule)
            {
                case ModuleType.Habitat:
                    if (descText != null) descText.text = LocalizationMgr.Pick(
                        "Ekipaj uchun kislorod (O2) va toza suv ishlab chiqaradi.",
                        "Recycles breathable O2 and water for the crew.");
                    if (statusText != null) statusText.text = LocalizationMgr.Pick(
                        $"Hayot: {_res.lifeSupport:0}%", $"Life: {_res.lifeSupport:0}%");
                    if (tradeOffHintText != null) tradeOffHintText.text = LocalizationMgr.Pick(
                        lvl == 0 ? "O'chiq! O2 tez tushadi (-22/Sol)" : $"Quvvat: {lvl}  •  O2: {(lvl >= 2 ? "+5..+10" : "-6")}/Sol",
                        lvl == 0 ? "OFF! O2 drops fast (-22/Sol)" : $"Power: {lvl}  •  O2: {(lvl >= 2 ? "+5..+10" : "-6")}/Sol");
                    if (roverDispatchBtnText != null) roverDispatchBtnText.text = LocalizationMgr.Pick("Rover: Muz Qazish", "Rover: Mine Ice");
                    break;

                case ModuleType.Greenhouse:
                    if (descText != null) descText.text = LocalizationMgr.Pick(
                        "Shaffof issiqxona (OSDR OSD-120): O2 va oziq beradi.",
                        "Hydroponic garden (OSDR OSD-120): fresh food & O2.");
                    if (statusText != null) statusText.text = _res.cropsWilted
                        ? LocalizationMgr.Pick("O'simlik: SO'LGAN (O2 -50%)", "Crops: WILTED (O2 -50%)")
                        : LocalizationMgr.Pick("O'simlik: Yashil va Sog'lom", "Crops: Healthy & Green");
                    if (tradeOffHintText != null) tradeOffHintText.text = LocalizationMgr.Pick(
                        lvl == 0 ? "O'chirsangiz ertaga hosil 50% ga tushadi!" : "2+ quvvat o'simliklarni sog'lom saqlaydi.",
                        lvl == 0 ? "Turning off cuts tomorrow's O2 in half!" : "Power 2+ keeps crops thriving.");
                    if (roverDispatchBtnText != null) roverDispatchBtnText.text = LocalizationMgr.Pick("Rover: Suv-Muz Olish", "Rover: Mine Water-Ice");
                    break;

                case ModuleType.SolarField:
                    if (descText != null) descText.text = LocalizationMgr.Pick(
                        "Quyosh panellari. Chang bo'ronida quvvat pasayadi!",
                        "Solar panels. Martian dust dims power output!");
                    if (statusText != null) statusText.text = LocalizationMgr.Pick(
                        $"Chang: {Mathf.RoundToInt(_res.solarDust * 100)}%", $"Dust: {Mathf.RoundToInt(_res.solarDust * 100)}%");
                    if (tradeOffHintText != null) tradeOffHintText.text = LocalizationMgr.Pick(
                        "Tozalash quvvatni oshiradi, lekin Rover muz qazimaydi.",
                        "Cleaning boosts Power, but Rover skips mining ice.");
                    if (roverDispatchBtnText != null) roverDispatchBtnText.text = LocalizationMgr.Pick("Rover: Panellarni Tozalash", "Rover: Clean Panels");
                    break;

                case ModuleType.ShieldTower:
                    if (descText != null) descText.text = LocalizationMgr.Pick(
                        "Radiatsiya gumbazi va regolit devor (OSDR OSD-436).",
                        "Energy dome + Mars regolith shield (OSDR OSD-436).");
                    if (statusText != null) statusText.text = LocalizationMgr.Pick(
                        $"Qalqon: {_res.shielding:0}%  •  Regolit: {_res.regolithBlocks}/4",
                        $"Shield: {_res.shielding:0}%  •  Regolith: {_res.regolithBlocks}/4");
                    if (tradeOffHintText != null) tradeOffHintText.text = LocalizationMgr.Pick(
                        "Regolit devor tekin himoya beradi; gumbaz tok yeydi.",
                        "Regolith protects for free; energy dome uses Power.");
                    if (roverDispatchBtnText != null) roverDispatchBtnText.text = LocalizationMgr.Pick("Rover: Regolit Tashish", "Rover: Haul Regolith");
                    break;

                case ModuleType.CommsLab:
                    if (descText != null) descText.text = LocalizationMgr.Pick(
                        "Ilmiy laboratoriya va Yer antennasi (~12 min kechikish).",
                        "Science lab & Earth comms (~12 min radio delay).");
                    if (statusText != null) statusText.text = LocalizationMgr.Pick(
                        $"Ilmiy ball: {_res.scienceGoal:0}%", $"Science: {_res.scienceGoal:0}%");
                    if (tradeOffHintText != null) tradeOffHintText.text = LocalizationMgr.Pick(
                        lvl == 3 ? "3-daraja: +Ilm, lekin sovutish uchun -4% Hayot/Sol!" : $"Quvvat {lvl}: har Sol +{lvl * 6.5f:0}% Ilm.",
                        lvl == 3 ? "Max power: +Science, but -4% Life/Sol cooling!" : $"Power {lvl}: +{lvl * 6.5f:0}% Science/Sol.");
                    if (roverDispatchBtnText != null) roverDispatchBtnText.text = LocalizationMgr.Pick("Rover: Muz & Namuna", "Rover: Mine Samples");
                    break;
            }
        }
    }
}
