namespace MarsOutpost.Core
{
    public enum Language
    {
        UZ,
        EN
    }

    public enum GamePhase
    {
        Title,
        IntroLanding,
        Playing,
        DilemmaOpen,
        OutroSequence,
        Debrief
    }

    public enum ModuleType
    {
        Habitat,      // O2 & Water Recycler
        Greenhouse,   // Hydroponic Greenhouse Dome
        SolarField,   // Solar Power Array
        ShieldTower,  // Radiation Shield + Regolith Perimeter
        CommsLab      // Science Lab & Earth Comms Array
    }

    public enum RoverTaskType
    {
        IdlePatrol,
        CleanSolar,
        MineWaterIce,
        HaulRegolith
    }

    public enum CadetSpecialization
    {
        BotanyLife,     // +10% Start Life (O2)
        SolarRobotics,  // +10% Start Power
        ShieldEngineer, // +10% Start Shield + 1 Regolith block
        DeepScience     // +10% Start Science
    }

    public enum FieldLandmarkType
    {
        IceCoreDrill,
        MeteorSampleSite,
        AncientLakebedFossil,
        MarsWeatherMast,
        RegolithQuarry,
        SupplyDropCrate
    }
}
