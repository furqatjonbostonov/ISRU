using System;
using System.Collections.Generic;
using UnityEngine;
using MarsOutpost.Data;

namespace MarsOutpost.Gameplay
{
    [Serializable]
    public class DilemmaOption
    {
        public string labelUz;
        public string labelEn;
        public string costHintUz;
        public string costHintEn;
        public float dPower;
        public float dLife;
        public float dShield;
        public float dScience;
        public float dFuel;
        public float dMorale;
        public bool wiltCrops;
        public bool clearDust;
        public bool addRegolith;
        public bool triggerRadioPulse;
        public bool activateBunker;
        public bool triggerMeteorDamage;
        public bool triggerAntennaTilt;
    }

    [Serializable]
    public class MarsDilemma
    {
        public string tagUz;
        public string tagEn;
        public string titleUz;
        public string titleEn;
        public string descUz;
        public string descEn;
        public string sourceLabel;
        public string scienceLessonUz;
        public string scienceLessonEn;
        public bool isSolarFlare;
        public bool isCommDelay;
        public bool isMeteorStrike;
        public bool isSuitLeak;
        public List<DilemmaOption> options = new List<DilemmaOption>();
    }

    /// <summary>
    /// Generates replayable, real-NASA-data Mars engineering trade-offs (DONKI, OSDR, Perseverance MEDA).
    /// Zero "free safe" choices: every option trades one critical resource for another.
    /// </summary>
    public class MarsDilemmaEngine : MonoBehaviour
    {
        public MarsDilemma BuildDilemmaForSol(int sol, NasaDataClient data, OutpostResourceSystem res)
        {
            var weather = data != null ? data.GetWeatherForSol(sol) : new MarsSolWeather { sol = sol, tempMinC = -80, tempMaxC = -20 };
            DonkiEvent flare = PickDonkiEvent(sol, data);
            OsdrFinding veggie = FindOsdr(data, "OSD-120");
            OsdrFinding radStudy = FindOsdr(data, "OSD-436");
            OsdrFinding crewStudy = FindOsdr(data, "OSD-253");

            // Ensure every Sol delivers rich variety: Solar Flare + Bunker, Dust/Wind + Antenna Tilt, Meteor Hazard, Suit Leak Rescue, OSDR Hydroponics
            if (sol == 2 || (flare != null && flare.severity == "extreme" && sol == 6))
                return BuildSolarFlareDilemma(sol, flare, data != null && data.IsLive, radStudy);

            if (sol == 3)
                return BuildMeteorImpactDilemma(sol);

            if (sol == 4)
                return BuildSuitLeakDilemma(sol);

            if (sol == 5 || weather.dustOpacity >= 0.72f)
                return BuildDustStormDilemma(sol, weather);

            int roll = (sol + UnityEngine.Random.Range(0, 2)) % 4;
            if (roll == 0)
                return BuildCommDelayDilemma(sol, data != null ? data.MarsMeda.oneWayCommDelayMinutes : 12);

            if (roll == 1 || res.cropsWilted)
                return BuildHydroponicDilemma(sol, veggie, res.cropsWilted);

            return BuildCrewIsruDilemma(sol, crewStudy, weather);
        }

        private MarsDilemma BuildSolarFlareDilemma(int sol, DonkiEvent flare, bool isLive, OsdrFinding radStudy)
        {
            string cls = flare != null ? flare.classType : "X8.7";
            string peak = flare != null ? flare.peakTime : "2024-05-14";
            string liveTag = isLive ? "LIVE NASA DONKI" : "ARCHIVED NASA DONKI";
            string src = flare != null ? $"{flare.source} ({cls})" : "NASA DONKI Archive";

            return new MarsDilemma
            {
                tagUz = $"SOLAR FLARE • {liveTag}",
                tagEn = $"SOLAR FLARE • {liveTag}",
                titleUz = $"Quyosh Chaqnashi ({cls}) Marsga Yetib Keldi!",
                titleEn = $"Solar Flare ({cls}) Hits Jezero Crater!",
                descUz = $"NASA DONKI {cls} sinfli quyosh chaqnashini qayd etdi ({peak}). Marsda magnit qalqon yo'q — radiatsiya keskin oshmoqda!",
                descEn = $"NASA DONKI recorded a {cls} solar flare ({peak}). Mars lacks a strong magnetic field, so cosmic radiation is spiking!",
                sourceLabel = src,
                scienceLessonUz = radStudy != null ? radStudy.summaryUz : "Suv devorlari va regolit tuprog'i zararli nurlarni to'sadi (OSDR OSD-436).",
                scienceLessonEn = radStudy != null ? radStudy.summaryEn : "Water walls and Mars regolith block harmful space rays (OSDR OSD-436).",
                isSolarFlare = true,
                options = new List<DilemmaOption>
                {
                    new DilemmaOption
                    {
                        labelUz = "1. Energiya qalqonini maksimal ko'tarish",
                        labelEn = "1. Boost Energy Shield Dome to Max",
                        costHintUz = "+12% Shield, lekin -18% Power",
                        costHintEn = "+12% Shield, but -18% Power",
                        dPower = -18f, dLife = -2f, dShield = 12f, dScience = 4f
                    },
                    new DilemmaOption
                    {
                        labelUz = "2. Hamma tizimni o'chirib yer osti QUTQARUV BUNKERIGA yashirish",
                        labelEn = "2. Shut Down Modules & Hide in Underground BUNKER",
                        costHintUz = "+18% Qalqon (Ekipaj 100% omon), lekin -12% Power va ekinlar charchaydi",
                        costHintEn = "+18% Shield (100% Crew Safe), but -12% Power & crops stressed",
                        dPower = -12f, dLife = -4f, dShield = 18f, dScience = 2f, dMorale = 6f, addRegolith = true, activateBunker = true
                    },
                    new DilemmaOption
                    {
                        labelUz = "3. Bo'ron paytida radiatsiyani o'lchash",
                        labelEn = "3. Run Outside Sensor Measurements",
                        costHintUz = "+18% Science, lekin -16% Shield va -5% Life",
                        costHintEn = "+18% Science, but -16% Shield & -5% Life",
                        dPower = -5f, dLife = -5f, dShield = -16f, dScience = 18f
                    }
                }
            };
        }

        private MarsDilemma BuildDustStormDilemma(int sol, MarsSolWeather w)
        {
            return new MarsDilemma
            {
                tagUz = "MARS CHANG BO'RONI • MEDA",
                tagEn = "MARS DUST STORM • MEDA",
                titleUz = "Jezero Kraterida Qalin Chang Bo'roni!",
                titleEn = "Thick Dust Storm Over Jezero Crater!",
                descUz = $"Bugungi harorat {w.tempMinC}°C .. {w.tempMaxC}°C. Qizil chang quyosh panellarini to'sib, quvvatni keskin kamaytirdi.",
                descEn = $"Temperatures range {w.tempMinC}°C to {w.tempMaxC}°C. Red dust is coating solar panels and dimming sunlight.",
                sourceLabel = "NASA Perseverance / MEDA Jezero Weather",
                scienceLessonUz = "Chang bo'ronlari Marsda haftalab davom etishi mumkin — shuning uchun batareya va tozalash rejasi juda muhim!",
                scienceLessonEn = "Martian dust storms can last weeks — engineers must trade cleaning time against battery reserves!",
                options = new List<DilemmaOption>
                {
                    new DilemmaOption
                    {
                        labelUz = "1. Astronavt chiqib panellarni tozalaydi",
                        labelEn = "1. Send Astronaut Outside to Brush Panels",
                        costHintUz = "+16% Power, lekin -10% Life (O2) va -9% Shield",
                        costHintEn = "+16% Power, but -10% Life (O2) & -9% Shield",
                        dPower = 16f, dLife = -10f, dShield = -9f, dScience = 4f, clearDust = true
                    },
                    new DilemmaOption
                    {
                        labelUz = "2. Quvvatni tejash: Issiqxona chiroqlarini o'chirish",
                        labelEn = "2. Ration Power: Dim Greenhouse Grow-Lights",
                        costHintUz = "+10% Power, lekin o'simliklar so'ladi (ertaga O2 -50%!)",
                        costHintEn = "+10% Power, but crops wilt (tomorrow O2 recovery -50%!)",
                        dPower = 10f, dLife = -6f, dShield = 0f, dScience = 3f, wiltCrops = true
                    },
                    new DilemmaOption
                    {
                        labelUz = "3. Bo'ronga bardosh berish (lekin shamol antennani qiyshaytirishi mumkin)",
                        labelEn = "3. Hunker Inside (Warning: High Winds May Tilt Earth Dish)",
                        costHintUz = "+8% Power, lekin tashqi antenna qiyshayadi (EVA ta'mir kerak)",
                        costHintEn = "+8% Power, but exterior Earth Dish tilts (needs EVA wrench!)",
                        dPower = 8f, dLife = 2f, dShield = -4f, dScience = 4f, triggerAntennaTilt = true
                    }
                }
            };
        }

        private MarsDilemma BuildCommDelayDilemma(int sol, int delayMinutes)
        {
            return new MarsDilemma
            {
                tagUz = $"ALOQA KECHIKISHI • ~{delayMinutes} DAQIQA",
                tagEn = $"LIGHT-SPEED DELAY • ~{delayMinutes} MIN",
                titleUz = "O2 Filtrida Nosozlik — Yerni Kutamizmi?",
                titleEn = "O2 Scrubber Glitch — Wait for Earth?",
                descUz = $"Kislorod filtri qizib ketdi! Yerga radio signal borib-qaytishi ~{delayMinutes * 2} daqiqa oladi. Qanday yo'l tutasiz?",
                descEn = $"An O2 filter is overheating! Round-trip radio to Earth takes ~{delayMinutes * 2} minutes at light speed. What is your call?",
                sourceLabel = "NASA Deep Space Network • Light-Speed Delay",
                scienceLessonUz = "Yorug'lik tezligi cheklangan: Yer va Mars orasida real vaqtda gaplashib bo'lmaydi!",
                scienceLessonEn = "Even light speed takes ~12 minutes one way to Mars — Mars crews must solve emergencies themselves!",
                isCommDelay = true,
                options = new List<DilemmaOption>
                {
                    new DilemmaOption
                    {
                        labelUz = "1. Hozir o'zimiz muhandislik ta'miri qilamiz",
                        labelEn = "1. Fix It Ourselves Right Now",
                        costHintUz = "+9% Life, +10% Science, lekin -11% Power va -4% Shield",
                        costHintEn = "+9% Life, +10% Science, but -11% Power & -4% Shield",
                        dPower = -11f, dLife = 9f, dShield = -4f, dScience = 10f, triggerRadioPulse = true
                    },
                    new DilemmaOption
                    {
                        labelUz = "2. Yerdan ko'rsatma kelishini kutish",
                        labelEn = "2. Send Signal & Wait for Earth Instructions",
                        costHintUz = "+6% Science, -3% Power, lekin kutguncha -14% Life",
                        costHintEn = "+6% Science, -3% Power, but waiting loses -14% Life",
                        dPower = -3f, dLife = -14f, dShield = 0f, dScience = 6f, triggerRadioPulse = true
                    },
                    new DilemmaOption
                    {
                        labelUz = "3. Zaxira kislorod bakiga o'tkazish",
                        labelEn = "3. Reroute to Backup O2 Tanks",
                        costHintUz = "+4% Life, lekin -9% Shield (suv devori bosimi tushdi)",
                        costHintEn = "+4% Life, but -9% Shield (less water in wall tanks)",
                        dPower = -5f, dLife = 4f, dShield = -9f, dScience = 4f, triggerRadioPulse = true
                    }
                }
            };
        }

        private MarsDilemma BuildHydroponicDilemma(int sol, OsdrFinding veggie, bool alreadyWilted)
        {
            string noteUz = veggie != null ? veggie.summaryUz : "NASA Veggie tajribasiga ko'ra o'simliklar suv tanqisligida tez so'ladi.";
            string noteEn = veggie != null ? veggie.summaryEn : "NASA Veggie research shows space crops wilt quickly under water/light stress.";

            return new MarsDilemma
            {
                tagUz = "BIOLOGIYA & SUV • NASA OSDR OSD-120",
                tagEn = "BIOLOGY & WATER • NASA OSDR OSD-120",
                titleUz = alreadyWilted ? "So'lgan Issiqxonani Qutqarish!" : "Suv Taqsimoti: Issiqxonami yoki Qalqon?",
                titleEn = alreadyWilted ? "Rescue Wilted Greenhouse Crops!" : "Water Trade-Off: Plants or Shield Wall?",
                descUz = "Qayta ishlangan suv zaxirasi cheklangan. Uni issiqxonaga quyamizmi yoki radiatsiya devori baklarigami?",
                descEn = "Recycled water is tight today. Do we pump it to the Hydroponic crops or into the Radiation Shield water walls?",
                sourceLabel = "NASA OSDR Dataset OSD-120 / OSD-436",
                scienceLessonUz = noteUz,
                scienceLessonEn = noteEn,
                options = new List<DilemmaOption>
                {
                    new DilemmaOption
                    {
                        labelUz = "1. Suvni Issiqxona o'simliklariga berish",
                        labelEn = "1. Pump Water to Hydroponic Greenhouse",
                        costHintUz = "+12% Life, +8% Science, lekin -9% Power va -6% Shield",
                        costHintEn = "+12% Life, +8% Science, but -9% Power & -6% Shield",
                        dPower = -9f, dLife = 12f, dShield = -6f, dScience = 8f
                    },
                    new DilemmaOption
                    {
                        labelUz = "2. Suvni Radiatsiya devori baklariga quyish",
                        labelEn = "2. Fill Radiation Shield Water Walls",
                        costHintUz = "+13% Shield, lekin o'simliklar so'ladi (-7% Life)",
                        costHintEn = "+13% Shield, but crops wilt (-7% Life)",
                        dPower = -4f, dLife = -7f, dShield = 13f, dScience = 5f, wiltCrops = true
                    },
                    new DilemmaOption
                    {
                        labelUz = "3. Roverni kraterdagi muzni qazishga shoshirish",
                        labelEn = "3. Overdrive Rover to Drill Crater Ice",
                        costHintUz = "+6% Life, +12% Science, lekin -14% Power",
                        costHintEn = "+6% Life, +12% Science, but -14% Power",
                        dPower = -14f, dLife = 6f, dShield = -3f, dScience = 12f
                    }
                }
            };
        }

        private MarsDilemma BuildCrewIsruDilemma(int sol, OsdrFinding crewStudy, MarsSolWeather w)
        {
            return new MarsDilemma
            {
                tagUz = "EKIPAJ & TADQIQOT • NASA OSDR OSD-253",
                tagEn = "CREW & SCIENCE • NASA OSDR OSD-253",
                titleUz = "Ilmiy Namuna Olish vs Ekipaj Dam Olishi",
                titleEn = "Science Expedition vs Crew Recovery",
                descUz = $"Bugun Mars harorati {w.tempMaxC}°C. Yangi kristall namunalar topildi, lekin ekipaj charchagan va isitish ko'p tok yeyapti.",
                descEn = $"Mars reaches {w.tempMaxC}°C today. Rare crater crystals were spotted, but the crew needs rest and heaters draw power.",
                sourceLabel = "NASA OSDR OSD-253 & Jezero Science",
                scienceLessonUz = crewStudy != null ? crewStudy.summaryUz : "Past gravitatsiyada ekipaj sog'lig'i ilmiy ishlardan ustun turishi kerak.",
                scienceLessonEn = crewStudy != null ? crewStudy.summaryEn : "In 0.38g Mars gravity, crew nutrition and rest protect mission success.",
                options = new List<DilemmaOption>
                {
                    new DilemmaOption
                    {
                        labelUz = "1. Ekspeditsiya: Roverni va skanerni ishlatish",
                        labelEn = "1. Run Full Crystal Science Scan",
                        costHintUz = "+17% Science, lekin -11% Power va -8% Life",
                        costHintEn = "+17% Science, but -11% Power & -8% Life",
                        dPower = -11f, dLife = -8f, dShield = -5f, dScience = 17f
                    },
                    new DilemmaOption
                    {
                        labelUz = "2. Ekipaj dam oladi, regolit devor quriladi",
                        labelEn = "2. Rest Crew & Stack Regolith Wall",
                        costHintUz = "+10% Life, +9% Shield, lekin -6% Power, +4% Science",
                        costHintEn = "+10% Life, +9% Shield, but -6% Power, +4% Science",
                        dPower = -6f, dLife = 10f, dShield = 9f, dScience = 4f, addRegolith = true
                    },
                    new DilemmaOption
                    {
                        labelUz = "3. Laboratoriyani o'chirib batareyani to'ldirish",
                        labelEn = "3. Shut Down Lab to Recharge Batteries",
                        costHintUz = "+14% Power, +5% Life, lekin +0% Science",
                        costHintEn = "+14% Power, +5% Life, but +0% Science",
                        dPower = 14f, dLife = 5f, dShield = -2f, dScience = 0f
                    }
                }
            };
        }

        private MarsDilemma BuildMeteorImpactDilemma(int sol)
        {
            return new MarsDilemma
            {
                tagUz = "METEORIT XAVFI • MICRO-IMPACT ALERT",
                tagEn = "METEOR IMPACT HAZARD • HULL ALERT",
                titleUz = "Kichik Meteorit Baza Yoniga Tushdi!",
                titleEn = "Small Meteoroid Struck Near Outpost Hull!",
                descUz = "Mars atmosferasi yupqa bo'lgani uchun mayda meteoritlar yerga tez yetib keladi! Baza qalqonida yoriq paydo bo'ldi.",
                descEn = "Mars's thin atmosphere lets micrometeoroids reach the surface! Shockwave cracked an outer hull seal.",
                sourceLabel = "NASA InSight Seismic & Meteor Impact Network",
                scienceLessonUz = "Mars atmosferasi Yernikidan 100 barobar yupqa — shuning uchun meteorit zarbalari tez-tez uchrab turadi.",
                scienceLessonEn = "Mars's air is 100x thinner than Earth's, so small meteoroids hit the surface and form fresh craters!",
                isMeteorStrike = true,
                options = new List<DilemmaOption>
                {
                    new DilemmaOption
                    {
                        labelUz = "1. Kislorod va energiya sarflab darhol muhrlash",
                        labelEn = "1. Spend O2 & Power to Seal Hull Immediately",
                        costHintUz = "+12% Qalqon, +8% Ilm, lekin -10% Power & -8% Hayot",
                        costHintEn = "+12% Shield, +8% Science, but -10% Power & -8% Life",
                        dPower = -10f, dLife = -8f, dShield = 12f, dScience = 8f
                    },
                    new DilemmaOption
                    {
                        labelUz = "2. Tashqarida o'zimiz EVA ta'mir qilamiz (Tashqariga chiqib tuzatish)",
                        labelEn = "2. Leave for Manual EVA Repair Outside",
                        costHintUz = "+12% Ilm (yangi meteorit namunasi!), lekin tashqarida ta'mir kerak (-8% Qalqon)",
                        costHintEn = "+12% Science (fresh crater data!), but hull leaks until patched (-8% Shield)",
                        dPower = -2f, dLife = -2f, dShield = -8f, dScience = 12f, triggerMeteorDamage = true
                    },
                    new DilemmaOption
                    {
                        labelUz = "3. Energiya qalqonini vaqtincha yoriqqa qaratish",
                        labelEn = "3. Focus Energy Shield Dome Over Impact Spot",
                        costHintUz = "+6% Qalqon, -14% Power, -4% Ilm",
                        costHintEn = "+6% Shield, -14% Power",
                        dPower = -14f, dLife = 0f, dShield = 6f, dScience = 2f
                    }
                }
            };
        }

        private MarsDilemma BuildSuitLeakDilemma(int sol)
        {
            return new MarsDilemma
            {
                tagUz = "SKAFANDR OQISHI • EVA EMERGENCY",
                tagEn = "SPACESUIT LEAK ALERT • EVA CREW",
                titleUz = "DIQQAT! Tashqaridagi Astronavt Skafandridan Kislorod Oqmoqda!",
                titleEn = "ALERT! Outside Astronaut's Spacesuit Oxygen Dropping Fast!",
                descUz = "Krater yaqinidagi astronavt skafandrida kichik yoriq aniqlandi! Darhol qanday qaror qabul qilasiz?",
                descEn = "An EVA astronaut patrolling outside has an urgent suit seal leak! Choose your rescue command now:",
                sourceLabel = "NASA Artemis xEMU Suit Telemetry",
                scienceLessonUz = "Skafandr bosimi tushsa bir necha daqiqada xavf tug'iladi — tez evakuatsiya va yordam hayotni saqlaydi!",
                scienceLessonEn = "A spacesuit leak drops air pressure fast — NASA crews train for rapid airlock return & buddy rescues!",
                isSuitLeak = true,
                options = new List<DilemmaOption>
                {
                    new DilemmaOption
                    {
                        labelUz = "1. Zudlik bilan havo qulfiga qaytarish (Xavfsiz tanlov)",
                        labelEn = "1. Abort EVA & Rush Back to Airlock Safely",
                        costHintUz = "+6% Kayfiyat, ekipaj xavfsiz qaytadi, lekin -5% Ilm & -4% Power",
                        costHintEn = "+6% Morale, crew safe inside, but -5% Science & -4% Power",
                        dPower = -4f, dLife = -2f, dShield = 4f, dScience = -5f, dMorale = 6f
                    },
                    new DilemmaOption
                    {
                        labelUz = "2. Yordamchi astronavtni zaxira ballon bilan yuborish (Qahramonona qutqaruv)",
                        labelEn = "2. Dispatch Buddy Astronaut with Spare O2 Tank (Dual Rescue)",
                        costHintUz = "+15% Ilm & +14% Kayfiyat, lekin ikkalasi ham -12% Qalqon va -8% Hayot yo'qotadi",
                        costHintEn = "+15% Science & +14% Morale, but both risk -12% Shield & -8% Life",
                        dPower = -5f, dLife = -8f, dShield = -12f, dScience = 15f, dMorale = 14f
                    },
                    new DilemmaOption
                    {
                        labelUz = "3. Masofadan yamoq kapsulasini ishga tushirish",
                        labelEn = "3. Trigger Remote Suit Foam Sealant & Drone Escort",
                        costHintUz = "+6% Hayot & +6% Ilm, lekin -12% Power & -5% Yoqilg'i",
                        costHintEn = "+6% Life & +6% Science, but -12% Power & -5% Fuel",
                        dPower = -12f, dLife = 6f, dShield = -3f, dScience = 6f, dFuel = -5f
                    }
                }
            };
        }

        private static DonkiEvent PickDonkiEvent(int sol, NasaDataClient data)
        {
            if (data == null || data.Events == null || data.Events.Count == 0) return null;
            return data.Events[(sol - 1) % data.Events.Count];
        }

        private static OsdrFinding FindOsdr(NasaDataClient data, string id)
        {
            if (data == null || data.OsdrFindings == null) return null;
            foreach (var f in data.OsdrFindings)
            {
                if (f.id == id) return f;
            }
            return null;
        }
    }
}
