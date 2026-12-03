# TEXNIK TOPSHIRIQ (TZ) — "MARS OUTPOST: SOL-7"
**Loyiha:** NASA Mars Outpost Engineering Trade-Off Simulator (Unity 2022.3 LTS → WebGL)  
**Maqsadli auditoriya:** 7–12 yoshli o'quvchilar (+ ota-onalar, o'qituvchilar va hakamlar)  
**Platforma:** Unity **2022.3.62f3** → **WebGL** (brauzerda yuklab olishsiz o'ynash) + Windows Desktop  

---

## 1. Loyiha Maqsadi va G'oyasi
7–12 yoshli bolalar oddiy faktlar o'rniga **haqiqiy 3D Mars bazasini boshqarish** orqali NASA muhandislari har kuni hal qiladigan **murosa (trade-off)** qarorlarini o'z ko'zi bilan ko'radi:
- **Tekin tanlov yo'q:** Quvvatni tejash ertangi kislorod va oziq-ovqatni kamaytiradi; radiatsiya qalqonini ko'tarish kechasi batareyani yeydi.
- **Vaqt o'tishi bilan kuchayuvchi oqibat (Compounding Cost):** Bugun gidroponik issiqxonani o'chirsangiz, 3D o'simliklar ko'z o'ngingizda **sarg'ayib so'ladi** va ertaga `O₂` tiklanishi **50% ga tushadi**.
- **Haqiqiy NASA ma'lumotlari:** NASA **DONKI** (quyosh chaqnashlari), **OSDR** (`OSD-120`, `OSD-436`, `OSD-253`), va **Mars 2020 Perseverance MEDA** (Jezero krateri ob-havosi, 24s 39d Sol, ~12 daqiqa radio kechikishi).

---

## 2. O'yinda Nima Qilinadi? (Boshqaruv va 3D Virtual Dunyo)
- **Gibrid Boshqaruv (Bolalar uchun eng qiziq + hakamlar uchun tezkor):**
  1. **Virtual Astronavt (`WASD` / `Strelkalar` + `Space` 0.38g Mars sakrashi):** O'yinchi Mars bazasi va Jezero krateri bo'ylab yuradi, modulga yaqinlashib **`E`** bosadi.
  2. **Sichqoncha (Click-to-Move / Click-to-Inspect):** Istalgan joyni yoki 3D binoni bossangiz, astronavt o'sha yerga yurib boradi va boshqaruv oynasi ochiladi.
  3. **`[Tab]` Baza Xaritasi:** Yagona tugma bilan 3-shaxs ko'rinishidan yuqori orbital ko'rinishga o'tib, butun bazani nazorat qilish mumkin.
- **Hamkor 3D Mars Rover:**
  - O'yinchi har bir Sol da Roverga 1 ta asosiy vazifa beradi: *Quyosh panellarini changdan tozalash* / *Kraterdan suv-muz qazish* / *Himoya uchun regolit tuprog'i tashish*.
- **Faqat 3 ta Asosiy Resurs Bar + 1 Ilmiy Maqsad:**
  - ⚡ **Quvvat (`Power 0–100%`)**
  - 🫧 **Hayot ta'minoti (`Life Support 0–100%`: O₂ + suv/oziq)**
  - 🛡️ **Radiatsiya Qalqoni (`Shielding 0–100%`)**
  - 🔬 **Ilmiy Maqsad (`Science 0–100%`)** — **7 Sol** davomida tirik qolib ilmiy missiyani bajarish!

---

## 3. 3D Modellar va Vizual Muhit
- **3D Modellar:** `Assets/Models/SpaceKit/` — **Kenney Space Kit** (CC0 Public Domain `.fbx` modellar: Astronavtlar, Rover, Shaffof Issiqxona gumbazi, Habitat angari, Koridorlar, Antenna, Generator, Raketa, Kraterlar va Mars qoyalari).
- **3D Atmosfera & VFX:**
  - Jezero kraterining relyefli Mars yer yuzasi (`MarsTerrainBuilder`)
  - Sol kun/tun quyosh harakati va procedural Mars osmoni (`MarsAtmosphere`)
  - Chang bo'roni tumani va zarrachalari, Quyosh chaqnashi zarralari, Energiya qalqoni gumbazi, Regolit devor bloklari.

---

## 4. Unity 2022.3 da Ishga Tushirish
1. Unity **2022.3.62f3** da loyihani oching.
2. Yuqori menyudan: **`Mars Outpost → Build Complete 3D Mars Scene`** (agar `MainScene.unity` hali yaratilmagan bo'lsa, avtomatik yig'iladi).
3. **Play** tugmasini bosing (`Assets/Scenes/MainScene.unity`)!
4. WebGL build: **File → Build Settings → WebGL → Build**.
