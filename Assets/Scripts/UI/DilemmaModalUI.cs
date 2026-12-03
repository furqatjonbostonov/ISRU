using System;
using UnityEngine;
using UnityEngine.UI;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;

namespace MarsOutpost.UI
{
    public class DilemmaModalUI : MonoBehaviour
    {
        public GameObject modalRoot;
        public Text tagText;
        public Text sourceText;
        public Text titleText;
        public Text descText;
        public Text commDelayText;
        public Text scienceLessonText;

        public Button[] optionButtons;
        public Text[] optionLabels;
        public Text[] optionHints;

        private MarsDilemma _current;
        private Action<DilemmaOption, MarsDilemma> _onSelect;

        public void Show(MarsDilemma dilemma, Action<DilemmaOption, MarsDilemma> onSelect)
        {
            _current = dilemma;
            _onSelect = onSelect;
            if (modalRoot != null) modalRoot.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            if (modalRoot != null) modalRoot.SetActive(false);
        }

        public void Refresh()
        {
            if (modalRoot == null || !modalRoot.activeSelf || _current == null) return;

            if (tagText != null) tagText.text = LocalizationMgr.Pick(_current.tagUz, _current.tagEn);
            if (sourceText != null) sourceText.text = LocalizationMgr.Pick("Manba: ", "Source: ") + _current.sourceLabel;
            if (titleText != null) titleText.text = LocalizationMgr.Pick(_current.titleUz, _current.titleEn);
            if (descText != null) descText.text = LocalizationMgr.Pick(_current.descUz, _current.descEn);

            if (commDelayText != null)
            {
                commDelayText.gameObject.SetActive(_current.isCommDelay || _current.isSolarFlare);
                commDelayText.text = _current.isCommDelay
                    ? LocalizationMgr.Pick("MARS RADIO KECHIKISHI: ~12 daqiqa bir tomonga (~24 daqiqa javob kutish!)", "MARS RADIO DELAY: ~12 min one way (~24 min round-trip!)")
                    : LocalizationMgr.Pick("Yorug'lik tezligi kechikishi sabab baza jamoasi tez qaror qilishi shart (~12 min kechikish).", "Because of ~12 min Mars radio delay, your outpost crew must decide now.");
            }

            if (scienceLessonText != null)
                scienceLessonText.text = LocalizationMgr.Pick("NASA Ilmi: ", "NASA Science: ") + LocalizationMgr.Pick(_current.scienceLessonUz, _current.scienceLessonEn);

            for (int i = 0; i < optionButtons.Length; i++)
            {
                if (optionButtons[i] == null) continue;
                bool active = i < _current.options.Count;
                optionButtons[i].gameObject.SetActive(active);
                if (!active) continue;

                var opt = _current.options[i];
                if (optionLabels[i] != null) optionLabels[i].text = LocalizationMgr.Pick(opt.labelUz, opt.labelEn);
                if (optionHints[i] != null) optionHints[i].text = LocalizationMgr.Pick(opt.costHintUz, opt.costHintEn);

                int idx = i;
                optionButtons[i].onClick.RemoveAllListeners();
                optionButtons[i].onClick.AddListener(() => _onSelect?.Invoke(_current.options[idx], _current));
            }
        }
    }
}
