using System;
using System.Collections.Generic;

namespace MarsOutpost.Data
{
    [Serializable]
    public class DonkiEvent
    {
        public string id;
        public string type;
        public string classType;
        public string severity;
        public string peakTime;
        public string activeRegion;
        public string noteEn;
        public string noteUz;
        public string source;
        public bool isLive;
    }

    [Serializable]
    public class DonkiArchiveWrapper
    {
        public List<DonkiEvent> events = new List<DonkiEvent>();
    }

    [Serializable]
    public class LiveDonkiFlrItem
    {
        public string flrID;
        public string beginTime;
        public string peakTime;
        public string classType;
        public int activeRegionNum;
    }

    [Serializable]
    public class LiveDonkiFlrWrapper
    {
        public List<LiveDonkiFlrItem> items = new List<LiveDonkiFlrItem>();
    }

    [Serializable]
    public class OsdrFinding
    {
        public string id;
        public string titleEn;
        public string titleUz;
        public string summaryEn;
        public string summaryUz;
        public string source;
    }

    [Serializable]
    public class OsdrWrapper
    {
        public List<OsdrFinding> findings = new List<OsdrFinding>();
    }

    [Serializable]
    public class GlossaryTerm
    {
        public string term;
        public string descEn;
        public string descUz;
    }

    [Serializable]
    public class GlossaryWrapper
    {
        public List<GlossaryTerm> terms = new List<GlossaryTerm>();
    }

    [Serializable]
    public class MarsSolWeather
    {
        public int sol;
        public int tempMinC;
        public int tempMaxC;
        public int pressurePa;
        public float dustOpacity;
        public string conditionEn;
        public string conditionUz;
    }

    [Serializable]
    public class MarsMedaDataset
    {
        public string siteName;
        public string missionSource;
        public float gravityEarthRatio;
        public string solDuration;
        public int oneWayCommDelayMinutes;
        public List<MarsSolWeather> solWeather = new List<MarsSolWeather>();
    }
}
