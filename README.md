# Mars Outpost: Sol-7 (Unity 2022.3 LTS → WebGL)

An interactive 3D Mars survival & engineering trade-off game built for students **ages 7–12** (and families/classrooms/judges) using **Unity 2022.3.62f3** and **Kenney Space Kit (CC0)** 3D assets.

## Quick Start
1. Open the project in **Unity 2022.3.62f3**.
2. Wait for Unity to compile scripts — `Assets/Scenes/MainScene.unity` builds automatically *(or click **Mars Outpost → Build Complete 3D Mars Scene** in the top menu)*.
3. Press **Play**!

## Controls (Kid-Friendly Hybrid)
- **Walk / Explore:** `WASD` or `Arrow Keys`, `Space` for **0.38g Mars low-gravity jump**.
- **Click-to-Move / Inspect:** Click Mars ground to walk there, or click any 3D module (`Habitat`, `Greenhouse`, `Solar Field`, `Shield Tower`, `Science & Comms Lab`) to walk up and manage it.
- **Inspect nearby module:** Press `E`.
- **Camera:** `Tab` toggles **3rd-Person Astronaut Follow** vs **Base Overview**; `Right-Click Drag` rotates; `Scroll` zooms.

## Real NASA Open Data Integration
- **NASA DONKI (`api.nasa.gov/DONKI/FLR`):** Live solar flare fetch with transparent fallback to curated archived events (`Assets/Resources/Data/donki_archive.json`). Never fakes archived data as live.
- **NASA OSDR (`osdr_findings.json`):** `OSD-120` (hydroponic crop stress), `OSD-436` (radiation & water/regolith walls), `OSD-253` (crew health).
- **Mars Perseverance MEDA (`mars_meda.json`):** Jezero Crater Sol (`24h 39m`), temperatures (`-85°C .. -15°C`), dust storms, and `~12 min` one-way light-speed radio delay.
- **3D Art Attribution:** `Assets/Models/SpaceKit/` — Kenney Space Kit (`CC0 1.0`).
