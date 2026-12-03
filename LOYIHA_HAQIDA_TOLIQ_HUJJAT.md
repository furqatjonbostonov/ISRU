# MARS OUTPOST: SOL-7 — Loyiha Haqida To'liq Texnik va Ta'limiy Hujjat

**Dvigatel:** Unity `2022.3.62f3` (Built-in Render Pipeline, DX11 / Windows)  
**Janr:** 3D Kosmik Koloniya Boshqaruvi, Real NASA Ma'lumotlariga Asoslangan Simulyator (O'zbek / Ingliz tillarida)  
**Sahna:** Jezero Krateri, Mars (`MarsTerrainBuilder` — protsedural PBR relyef, `0.38g` Mars gravitatsiyasi)

---

## 1. Loyiha Maqsadi va Asosiy G'oya

**MARS OUTPOST: SOL-7** — bolalar va o'smirlar uchun mo'ljallangan ilmiy-ta'limiy 3D Mars missiyasi simulyatori. O'yinchi **"Junior Mars Commander"** sifatida 7 kun (Sol) davomida Jezero kraterida joylashgan 8 ta gumbazli Mars bazasini boshqaradi, real **NASA** ma'lumotlariga asoslangan qarorlar qabul qiladi, bazaning ichiga kirib 3D qurilmalar bilan ishlaydi va missiya yakunida rasmiy **Junior Mars Commander** sertifikatini (PNG rasm + ma'lumotlar hisoboti bilan) oladi.

---

## 2. Qahramonlar va Ekipaj (Personajlar Tizimi)

Barcha asosiy personajlar **Quaternius CC0** riglangan inson **FBX** modellari (`Assets/Models/AstronautHuman/*.fbx`) asosida qurilgan bo'lib, `AstronautRigSetup.cs` orqali **Generic Animator Controller** (`Idle`, `Idle_Neutral`, `Walk`, `Run`, `Jump`, `Roll/Wave`) ga ulangan. Har bir kosmonavt boshiga protsedural **shaffof kristall dubulg'a (Astro-Dome)** va **PLSS kosmik ryukzak + ion dvigatel nuri** biriktirilgan (`MarsSceneBuilder.AttachSpaceHelmet`).

### 2.1. O'yinchi tanlashi mumkin bo'lgan 4 ta Bosh Qahramon (`AstronautRigSetup.HeroPaths`)
Kirish oynasida (`HeroShowcaseStage.cs`) 4 ta qahramon yoritilgan 3D sahnada aylanib turadi — o'yinchi ham 3D model ustiga bosib, ham UI tugmasi orqali tanlaydi:

| # | Qahramon Nomi | 3D Model (`Assets/Models/AstronautHuman/`) | Hajmi | Roli va Tavsifi |
|---|---|---|---|---|
| 1 | **Komandir Atlas** *(Oltin Skafandr)* | `Spacesuit_SciFi.fbx` | ~8.19 MB | Og'ir Artemis bosimli skafandrda baza xavfsizligi va ekipajni boshqaradi |
| 2 | **Dr. Nova** *(Ilmiy Skafandr)* | `SciFi_Female.fbx` | ~8.17 MB | Issiqxona, muz burg'ulash va NASA OSDR biologik tajribalar ustasi |
| 3 | **Kapitan Orion** *(Ekzo-Muhandis)* | `Adventurer.fbx` | ~8.26 MB | Quyosh stansiyasi, rover va regolit himoya devorlari bosh muhandisi |
| 4 | **Leyt. Vega** *(Mars Uchuvchi)* | `Soldier.fbx` | ~8.16 MB | Aloqa antennalari, meteorit tadqiqoti va `0.38g` tezkor razvedkachisi |

*Tanlanadigan qobiliyat bonuslari (`CadetSpecialization`):*
- **Botanika & O2** (`+10% Hayot`)
- **Quyosh & Rover** (`+10% Quvvat`)
- **Qalqon Muhandisi** (`+10% Qalqon + Regolit blok`)
- **Kosmik Fan** (`+10% Ilm`)

### 2.2. Avtonom Ekipaj A'zolari (`CrewAstronautAI`) va Ichki Xodimlar
Baza hududida real vaqtda patrullik qiladigan va o'yinchi yaqinlashganda (`F` tugmasi bilan salomlashganda) to'xtab qo'l silkiydigan tirik ekipaj:
1. **`Crew_MedBay_Doctor` (`Doctor_Female_Young.fbx`, ~2.43 MB)** — Markaziy Med-Bay xonasida ekipaj sog'lig'ini kuzatuvchi shifokor (`CapsuleCollider` himoyali).
2. **`Crew_CargoAirlock_Leo` (`Worker_Male.fbx`, ~2.26 MB)** — Yuk va shlyuz hududi texnigi (oltin vizor).
3. **`Crew_IceGeo_Atlas` (`Spacesuit_SciFi.fbx`)** — Muz qudug'i va Geo-hudud patruli (ko'k vizor).
4. **`Crew_SolarTech_Elena` (`SciFi_Female.fbx`)** — Quyosh panellari maydoni muhandisi (oltin vizor).
5. **`Crew_CommsEng_Kael` (`Adventurer.fbx`)** — Aloqa va antenna hududi mutaxassisi (binafsha vizor).
6. **`Crew_MedBayOuter_Sora` (`Doctor_Female_Young.fbx`)** — Tashqi tibbiyot va baza oralig'i patruli (yashil vizor).

### 2.3. Avtonom Mars Roveri (`MarsRoverController`)
- **`rover.fbx`** modeli asosida 4 ta ish rejimida ishlaydi (`RoverTaskType`):
  - `IdlePatrol` (Baza atrofida patrul)
  - `CleanSolar` (Quyosh panellaridan Mars changini tozalash)
  - `MineWaterIce` (Muz qudug'idan suv/muz qazib olish)
  - `HaulRegolith` (Radiatsiya devorlari uchun regolit tashish)

---

## 3. Missiya Ketma-ketligi: Kirish, O'yin va Yakuniy Outro

### 3.1. Kirish Ssenariysi (`TitleAndDebriefUI` + `MissionCinemaDirector`)
1. **Haqiqiy NASA Video Kirishi (`RealPhotoTransitionRoutine`):**
   - `Assets/StreamingAssets/MarsEntryVideo.mp4` (`1280x720`, 30 fps, `8.90 s`, `2.23 MB`) — NASA/JPL **Perseverance EDL** haqiqiy video kadrlari (`UnityEngine.Video.VideoPlayer` + `RenderTexture` + original ovoz effektlari): kosmosdan Marsga uchib kirish -> atmosferaga olovli iz bilan sho'ng'ish -> Jezero krateri ustidan uchish. Video oxirida ekran mayin erib (`JezeroRealPhoto.jpg` zaxirasi ham mavjud), tepadan pastga tushayotgan 3D Mars kamerasiga (`HybridCameraController`) ulanadi.
2. **Komandir ID va Qahramon Tanlash:**
   - Kadet ismini kiritadi, yo'nalish va 3D qahramonni tanlaydi -> `CONFIRM MISSION` bosilganda **"NASA COMMANDER ID"** kartasi ekranga pechatlanadi (`ShowCommanderIdCardStampRoutine`).
3. **3D Kapsula Qo'nishi (`MissionCinemaDirector`):**
   - SpaceX/Orion uslubidagi qo'nish kapsulasi osmondan plazma olovi va yumshoq `64x64` alfa-zarrachali Mars chang buluti (`Sprites/Default` materialli `ParticleSystem`) bilan bazaga qo'nadi, telekopik oyoqchalari ochiladi va tanlangan qahramon kapsula oldidan o'yinga chiqadi.

### 3.2. Asosiy O'yin Mexanikalari (15 ta Professional NASA Tizim va 12 ta 3D Ichki Qurilma)
- **8-Gumbazli Yurish Mumkin Bo'lgan Baza (`WalkablePodInterior`):**
  Eshik (`AirlockDoorInteractable`) `[E]` bilan ochilib ichkariga kirilganda tom qismi (`roofGroup`) avtomatik shaffof/yashirin bo'ladi va kamera **1-shaxs (First-Person ko'z rejimi)**ga o'tadi (`HybridCameraController`); tashqariga chiqqanda yana 3-shaxsga qaytadi. Devor va kolonna to'qnashuvlari to'liq `BoxCollider` + `CharacterController` + shaxs-shaxs itarish fizikasi (`CrewAstronautAI`, `AstronautController`) bilan himoyalangan.
- **12 ta Interaktiv 3D Ichki Qurilma (`InteriorWorkstation`):**
  1. `CommandMap` — Mars 3D Gologrammasini sozlash
  2. `SuitLocker` — Skafandr O2 bosimini to'ldirish
  3. `MedBay` — Ekipaj tibbiy skaneri
  4. `GeoLab` — Mars kristall yadrosini lazer bilan tahlil qilish
  5. `CrewQuarters` — Ekipaj dam olishi va ozuqa nazorati
  6. `CargoBay` — Zaxira batareyalar va yuklarni tekshirish
  7. `HydroControl` — **OSDR Issiqxona** o'simliklariga suv va UV yorug'lik berish
  8. `TelemetryRack` — Yerga chuqur kosmik aloqa signalini sozlash
  9. `FoodPrinter` — **3D Kosmik Pitsa/Burger Printeri** (ekipaj kayfiyatini `100%` ga ko'tarib ishlash tezligini `+30%` oshiradi)
  10. `TrashReactor` — **Trash-to-Gas** chiqindidan metan yoqilg'isi va suv ajratish
  11. `SabatierFuel` — **Sabatier Reaktori** (uyga qaytish raketasi uchun `0% -> 100%` yoqilg'i yig'ish)
  12. `EmergencyBunker` — **Qutqaruv Bunkeri** lyuki (`14s` radiatsiya himoyasi)
- **Dinamik Hodisalar va Tizimlar:**
  - **Kun/Tun Sikli + Sol Hisoblagichi** (`BaseNightAndVfxController`: kechasi baza ustunlari va modullar chiroqlari yonadi)
  - **`-80°C` Tungi Sovuq (`heatersEnabled`)**: Isitish yoqilmasa suv va kislorod quvurlari muzlab yoriladi
  - **Teleskop Rejimi (`telescopeMode`)**: Baza chiroqlarini o'chirib yulduz/Yer kuzatuvi (`+Ilm`, qorong'ulik effekti)
  - **Meteorit zarbasi, Skafandr oqishi (Suit Leak), Antenna qiyshayishi (EVA Spacewalk), NASA Tarixiy Xotira Kapsulasi (Time Capsule)**
  - **NASA Real-Time Sol Taqqoslash**: O'yinchining joriy Soli Perseverance (`Jezero`) va Curiosity (`Gale`) real ob-havo ma'lumotlari bilan yonma-yon ko'rsatiladi (`HudController`).

### 3.3. Yakuniy Outro va Sertifikat (`TriggerOutroVictoryNow` / `F9`)
Istalgan vaqtda pastki o'ngdagi **`Yakunlash [F9]`** tugmasi (yoki 7 Sol yakuni) bosilganda:
1. **Outro 3D Kinematografiya (`OutroSequenceRoutine`):** Aloqa antennasi osmonga ko'tarilib aylanadi, baza chiroqlari yorqin yonadi va koinotga yashil/ko'k radio signal nuri (`EarthRadioPulse`) uchadi; ekranda: *"Data packet sent to NASA Earth Station (Distance: 225M km | Delay: 14 min)"*.
2. **Junior Mars Commander Sertifikati (`TitleAndDebriefUI.RefreshDebrief`):**
   - `Save Badge (PNG)` — Sertifikatni PNG rasm qilib yuklab olish (`ScreenCapture` / `Texture2D.EncodeToPNG`)
   - `New Mission` — Yangi ob-havo stsenariysi bilan qayta boshlash
   - `NASA Real Data Info` — Ishlatilgan NASA ma'lumotlar oynasini (`DataGlossaryModalUI`) ochish

---

## 4. Haqiqiy NASA Ma'lumotlari va Texnik Arxitektura

### 4.1. NASA API va Mahalliy JSON Bazalar (`Assets/Resources/Data/`)
- `NasaDataClient.cs` quyidagi real ma'lumotlarni yuklaydi:
  - **NASA DONKI (Space Weather):** Jonli so'rov (`https://api.nasa.gov/DONKI/FLR`) + `donki_archive.json` zaxira arxivi (quyosh chaqnashlari / radiatsiya bo'ronlari)
  - **NASA OSDR (Open Science Data Repository):** `osdr_findings.json` (kosmik botanika va biologik tadqiqotlar)
  - **Perseverance MEDA Telemetry:** `mars_meda.json` (Jezero krateri harorati, shamol, bosim, chang opalligi)
  - **Atamalar Lug'ati:** `glossary.json` (UZ/EN ilmiy izohlar)

### 4.2. Texnik Yechimlar va Optimizatsiyalar (Bajarilgan Muhandislik Ishlari)
1. **Protsedural Sahna Quruvchi (`Assets/Editor/MarsSceneBuilder.cs`):**
   - Butun 3D Jezero Krateri relyefi (`MarsTerrainBuilder.cs` + `MarsPbrTextures.cs`), 8 ta o'zaro bog'langan gumbaz podlari, koridorlar, raketa maydoni, quyosh fermasi, muz qudug'i, meteorit krateri, kristall qoyalar va UI Canvas avtomatik generatsiya qilinadi.
2. **2x Supersampled HUD & Tiniq UI (`MarsSceneBuilder.cs` & `MarsUIAssets.cs`):**
   - `CanvasScaler` `ScaleWithScreenSize` (`1920x1080`), `canvas.pixelPerfect = false`.
   - Barcha `UnityEngine.UI.Text` elementlari (`InputField` dan tashqari) markaz atrofida **2x kattalashtirilgan `fontSize * 2.90f` va `localScale = 0.5x`** bilan supersampling qilingan (`resizeTextForBestFit = false`, `lineSpacing = 1.20f`, zich tugmalarda `PlusJakartaSans-SemiBold.ttf`).
   - `MarsUIAssets.cs` yumaloq tugma va kartochka sprajtlari (`UI_RoundedCard.png` `512x256`, `UI_RoundedPill.png` `512x128`) va barcha HUD ikonalari (`512x512`) **`FilterMode.Bilinear`** bilan tishsiz (anti-aliased) yaratiladi.
3. **Video Modul va Atmosferik Kamera:**
   - `Packages/manifest.json` da `com.unity.modules.video: 1.0.0` yoqilgan.
   - `HybridCameraController.cs`: kirishda Mars atmosferasi balandligidan (`+26m`, `88m` masofa) sekin bazaga tushadi; o'yinda 3-shaxs orbita, `[Tab]` Xarita ko'rinishi, 1-shaxs ichki ko'z rejimi va Kino Override rejimlarini boshqaradi.
4. **Fizika va To'qnashuv Himoyasi:**
   - Baza ichidagi stol, kompyuter, kreslo, kristall, reaktor kabi 3D obyektlarga avtomatik `BoxCollider` (`SpawnKit` auto-collider), medik NPCga `CapsuleCollider`, o'yinchi va ekipaj orasiga esa siljituvchi separation fizikasi qo'shilgan — personajlar devorlardan yoki bir-biridan o'tib ketmaydi.

---

## 5. Fayl Tuzilmasi (Kodlar Xaritasi)

- **`Assets/Editor/`**
  - `MarsSceneBuilder.cs` — To'liq 3D sahna, bino ichki interyeri, ekipaj va HUD builder (`Ctrl+R` / Menu: *Mars Outpost*)
  - `MarsUIAssets.cs` — `512x256` / `512x128` / `512x512` `Bilinear` UI sprajt va ikona generatori
  - `AstronautRigSetup.cs` — Inson FBX animatsiya kontrollerlarini yig'uvchi
  - `MarsPbrTextures.cs` — Mars relyefi PBR normal va detail teksturalari
- **`Assets/Scripts/Core/`** — `MarsGameManager.cs`, `OutpostEnums.cs`
- **`Assets/Scripts/Data/`** — `NasaDataClient.cs`, `NasaDataModels.cs`, `LocalizationMgr.cs`
- **`Assets/Scripts/Gameplay/`** — `OutpostResourceSystem.cs`, `MarsDilemmaEngine.cs`, `FieldMissionSystem.cs`
- **`Assets/Scripts/UI/`** — `HudController.cs`, `TitleAndDebriefUI.cs`, `DilemmaModalUI.cs`, `ModuleInspectorUI.cs`, `DataGlossaryModalUI.cs`, `MarsAmbienceAudio.cs`, `SfxPlayer.cs`
- **`Assets/Scripts/World3D/`** — `AstronautController.cs`, `CrewAstronautAI.cs`, `HybridCameraController.cs`, `MissionCinemaDirector.cs`, `BaseNightAndVfxController.cs`, `WalkablePodInterior.cs`, `InteriorWorkstation.cs`, `AirlockDoorInteractable.cs`, `HeroShowcaseStage.cs`, `MarsRoverController.cs`, `MarsTerrainBuilder.cs`, `MarsAtmosphere.cs`, `MarsPalette.cs`, `CrispCameraPostFX.cs`, `FieldLandmarkInteractable.cs`, `ModuleInteractable.cs`, `OutpostModuleVisual.cs`, `SurfaceExplorationInteractables.cs`
- **`Assets/StreamingAssets/MarsEntryVideo.mp4`** — Haqiqiy NASA/JPL Mars kirish videosi
- **`Assets/Resources/JezeroRealPhoto.jpg`** — Haqiqiy `1920x1080` NASA Curiosity/Jezero surati
- **`Packages/manifest.json` & `ProjectSettings/`** — Unity `2022.3.62f3` paket va loyiha sozlamalari

---

## 6. Loyihani 0 dan Ishga Tushirish Yo'riqnomasi

1. ZIP arxivni istalgan papkaga chiqaring (`Extract All...`).
2. **Unity Hub** ni oching -> **Open** (`Add project from disk`) -> chiqarilgan papkani tanlang (**Unity `2022.3.62f3`** bilan oching).
3. Unity `Library/` ni avtomatik yaratib, `MarsSceneBuilder` orqali `Assets/Scenes/MainScene.unity` sahnasini quradi (agar kerak bo'lsa `Ctrl + R` yoki yuqori menyudan **`Mars Outpost -> Rebuild MainScene`** bosing).
4. **`Play`** tugmasini bosing (`Game` oynasi `Scale = 1.0x`, `16:9 Aspect` tavsiya etiladi).
