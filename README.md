# Mars Outpost: Sol-7 (ISRU)

> **NASA Space Apps Challenge 2026 — Global / International Nominee Project**  
> *Ushbu loyiha **NASA Space Apps Challenge 2026** xalqaro bosqichiga yo'llanma olgan.*

**Mars Outpost: Sol-7 (ISRU)** is an interactive **Unity 3D + WebGL** educational survival game built for young explorers (**ages 7–15**, classrooms, and families) using **Unity 2022.3 LTS** and **Kenney Space Kit (CC0)** assets.

---

## About the Game | O'yin haqida

Players step into the role of a Mars outpost commander at **Jezero Crater (`18.38°N, 77.58°E`)** and must survive **7 Martian days (Sols)** where **no choice is free**:

- **Real Engineering Trade-offs:** Balance **Power**, **Life Support (O2 & Water)**, **Radiation Shielding**, **Science**, **Sabatier Rocket Fuel**, and **Crew Morale**. Saving power today can cost oxygen or crop health tomorrow.
- **Living Mars Environment (`0.38g`):** Jump in **38% Earth gravity**, brave **`-80°C` Martian nights** with base heaters, defend against **solar flares (`CME`)** with **Regolith walls & Emergency Bunker**, and clean dust storms off solar arrays.
- **8-Dome Base + Hybrid Camera:** Walk inside pressurized domes in automatic **1st-person view**, manage **12 real-world workstations** (Hydroponic Greenhouse, Sabatier Fuel Reactor, Bio-Scan, SuperCam Laser, Trash-to-Gas, Command Hologram), fly the **Ingenuity Drone**, or drive the **Perseverance Rover**.
- **WebGL & Mobile Ready:** Optimized for smooth **browser playback** (no downloads or accounts required) with automatic **touch joystick** support and instant **English / Uzbek (`EN / UZ`)** language switching.

**O'zbekcha qisqacha:** O'yin **7–15 yoshli o'quvchilarga** quruq nazariya o'rniga **Marsda tirik qolish va muhandislik muvozanatini** amalda o'rgatadi. Bola haqiqiy **NASA DONKI, OSDR va Perseverance MEDA** ma'lumotlari asosida **7 Sol (kun)** davomida elektr energiyasi, kislorod/suv, radiatsiya qalqoni va **Sabatier raketa yoqilg'isini** boshqaradi hamda yakunda **Junior Mars Commander** hisobotini oladi.

---

## Real NASA Open Data Integration

- **NASA DONKI (`api.nasa.gov/DONKI/FLR`):** Fetches live solar flare events with transparent fallback to curated archived flares (`Assets/Resources/Data/donki_archive.json`) — clearly labeled `LIVE` vs `ARCHIVE`.
- **NASA OSDR (`osdr_findings.json`):** Integrates `OSD-120` (Veggie hydroponic stress), `OSD-436` (radiation & water/regolith shielding), and `OSD-253` (crew health in reduced gravity).
- **Perseverance MEDA (`mars_meda.json`):** Real Jezero Crater temperatures (`-85°C` to `-15°C`), pressure (`710–740 Pa`), `24h 39m` Sol duration, and `~12 min` one-way light-speed radio delay visualized on the **Deep Space Orbital Radar (`[G]`)**.
- **3D Art Attribution:** `Assets/Models/SpaceKit/` — Kenney Space Kit (`CC0 1.0`).

---

## Controls & Modes

- **Move / Jump:** `WASD` or Arrow Keys + `Space` (`0.38g` Mars jump), click-to-move on ground/buildings, or **Virtual Touch Joystick** on mobile browsers.
- **Interact:** `E` (or tap the on-screen prompt) to enter airlocks, operate lab stations, scan crystals, or manage base modules.
- **Cameras & Systems:** `Tab` (Follow / Base Map), `R` (Drive Perseverance Rover), `V` (Ingenuity Drone Cam), `G` (Deep Space Orbital Radar), `B` (Outpost Build Mode), `F9` (Finish / Rocket Launch when fuel hits 100%).

---

## Quick Start (Unity 2022.3 LTS)

1. Open the repository folder in **Unity 2022.3.62f3**.
2. Open `Assets/Scenes/MainScene.unity` and press **Play**.
3. For browser deployment (e.g. **Playgama / WebGL**), run **`Tools → Apply Web Release Settings`** (`Assets/Editor/WebOptimizer.cs`) before building.
