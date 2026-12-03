using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace MarsOutpost.Data
{
    /// <summary>
    /// Loads embedded real NASA datasets (DONKI archive, OSDR findings, Perseverance MEDA, Glossary)
    /// and attempts a live NASA DONKI space weather fetch with transparent LIVE vs ARCHIVED attribution.
    /// </summary>
    public class NasaDataClient : MonoBehaviour
    {
        public bool IsLive { get; private set; }
        public string StatusBadgeEn { get; private set; } = "LOADING NASA DONKI...";
        public string StatusBadgeUz { get; private set; } = "NASA DONKI YUKLANMOQDA...";

        public List<DonkiEvent> Events { get; private set; } = new List<DonkiEvent>();
        public List<OsdrFinding> OsdrFindings { get; private set; } = new List<OsdrFinding>();
        public List<GlossaryTerm> GlossaryTerms { get; private set; } = new List<GlossaryTerm>();
        public MarsMedaDataset MarsMeda { get; private set; } = new MarsMedaDataset();

        public event Action OnDataUpdated;

        private int _weatherSeedOffset;

        public void CycleWeatherScenario()
        {
            _weatherSeedOffset = (_weatherSeedOffset + 2) % 7;
            OnDataUpdated?.Invoke();
        }

        private void Awake()
        {
            LoadLocalDatasets();
        }

        public void LoadLocalDatasets()
        {
            var donkiAsset = Resources.Load<TextAsset>("Data/donki_archive");
            if (donkiAsset != null)
            {
                var parsed = JsonUtility.FromJson<DonkiArchiveWrapper>(donkiAsset.text);
                if (parsed != null && parsed.events != null)
                    Events = parsed.events;
            }

            var osdrAsset = Resources.Load<TextAsset>("Data/osdr_findings");
            if (osdrAsset != null)
            {
                var parsed = JsonUtility.FromJson<OsdrWrapper>(osdrAsset.text);
                if (parsed != null && parsed.findings != null)
                    OsdrFindings = parsed.findings;
            }

            var glossaryAsset = Resources.Load<TextAsset>("Data/glossary");
            if (glossaryAsset != null)
            {
                var parsed = JsonUtility.FromJson<GlossaryWrapper>(glossaryAsset.text);
                if (parsed != null && parsed.terms != null)
                    GlossaryTerms = parsed.terms;
            }

            var medaAsset = Resources.Load<TextAsset>("Data/mars_meda");
            if (medaAsset != null)
            {
                var parsed = JsonUtility.FromJson<MarsMedaDataset>(medaAsset.text);
                if (parsed != null)
                    MarsMeda = parsed;
            }

            IsLive = false;
            StatusBadgeEn = "ARCHIVED NASA DATA";
            StatusBadgeUz = "ARXIV NASA MA'LUMOTI";
        }

        public void FetchLiveDonki()
        {
            StartCoroutine(FetchDonkiRoutine());
        }

        public MarsSolWeather GetWeatherForSol(int sol)
        {
            if (MarsMeda != null && MarsMeda.solWeather != null && MarsMeda.solWeather.Count > 0)
            {
                int count = MarsMeda.solWeather.Count;
                int idx = ((sol - 1 + _weatherSeedOffset) % count + count) % count;
                return MarsMeda.solWeather[idx];
            }

            return new MarsSolWeather
            {
                sol = sol,
                tempMinC = -80,
                tempMaxC = -20,
                pressurePa = 730,
                dustOpacity = 0.4f,
                conditionEn = "Jezero Baseline",
                conditionUz = "Jezero Oddiy Ob-havo"
            };
        }

        private IEnumerator FetchDonkiRoutine()
        {
            string endDate = DateTime.UtcNow.ToString("yyyy-MM-dd");
            string startDate = DateTime.UtcNow.AddDays(-30).ToString("yyyy-MM-dd");
            string url = $"https://api.nasa.gov/DONKI/FLR?startDate={startDate}&endDate={endDate}&api_key=DEMO_KEY";

            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 5;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success && !string.IsNullOrEmpty(req.downloadHandler.text))
                {
                    string raw = req.downloadHandler.text.Trim();
                    if (raw.StartsWith("[") && raw.Length > 4)
                    {
                        string wrapped = "{\"items\":" + raw + "}";
                        var parsed = JsonUtility.FromJson<LiveDonkiFlrWrapper>(wrapped);
                        if (parsed != null && parsed.items != null && parsed.items.Count > 0)
                        {
                            var liveList = new List<DonkiEvent>();
                            int startIdx = Mathf.Max(0, parsed.items.Count - 5);
                            for (int i = parsed.items.Count - 1; i >= startIdx; i--)
                            {
                                var item = parsed.items[i];
                                string cls = string.IsNullOrEmpty(item.classType) ? "C2.0" : item.classType;
                                string sev = cls.StartsWith("X") ? "extreme" : (cls.StartsWith("M") ? "high" : "moderate");
                                string peak = string.IsNullOrEmpty(item.peakTime) ? item.beginTime : item.peakTime;
                                string region = item.activeRegionNum > 0 ? $"AR{item.activeRegionNum}" : "Solar Disk";

                                liveList.Add(new DonkiEvent
                                {
                                    id = item.flrID,
                                    type = "FLR",
                                    classType = cls,
                                    severity = sev,
                                    peakTime = peak,
                                    activeRegion = region,
                                    noteEn = $"Live NASA DONKI flare ({cls}) observed at {peak}.",
                                    noteUz = $"Jonli NASA DONKI quyosh chaqnashi ({cls}) — {peak}.",
                                    source = "NASA DONKI Live API (api.nasa.gov/DONKI/FLR)",
                                    isLive = true
                                });
                            }

                            Events = liveList;
                            IsLive = true;
                            StatusBadgeEn = $"LIVE NASA DONKI ({liveList.Count})";
                            StatusBadgeUz = $"JONLI NASA DONKI ({liveList.Count})";
                            OnDataUpdated?.Invoke();
                            yield break;
                        }
                    }
                }
            }

            IsLive = false;
            StatusBadgeEn = "ARCHIVED NASA DATA";
            StatusBadgeUz = "ARXIV NASA MA'LUMOTI";
            OnDataUpdated?.Invoke();
        }
    }
}
