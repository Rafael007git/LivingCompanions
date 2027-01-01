Bring your companions to life with roleplay commands, dynamic emotions, skin blush, overhead text replies and soft-body gravity/contact physics. They also walk around your castle and use furniture!

# Living Companions (BepInEx)

**Living Companions** is an all-in-one immersion, roleplay, and somatic simulation mod for *She Will Punish Them* (merging and expanding the systems of *Brest Physics* and *Companion Roleplay* with animation support from *Furniture Animations*). 

It brings your companions to life with autonomous castle routines, direct roleplay commands, dynamic emotional states, physiological skin reactions, and responsive soft-body physics.

---

## ✨ Key Features

### 1. Castle Life & Direct Roleplay Commands (`Command Key` / `R`)
* **Context Command Menu in Castle:** Press your in-game **Command** hotkey (`R` by default) while in the castle to access roleplay commands:
  * **Call Companion:** Summon a specific companion to your location in the castle (with arrival curtsy animation).
  * **Follow Me / Stop Follow:** Order a nearby companion to follow you around the castle (with automatic unstuck recovery).
  * **Carry / Put Down:** Pick up a companion over your shoulder and carry her around the castle. Automatically adjusts player movement to a realistic walking pace.
* **Contextual Floating Dialogue:** Immersive, lore-friendly floating text above the player and companions during orders, following, calling, and carrying.
* **Autonomous Castle AI:** Companions wander between rooms, sit or perform on furniture (including the custom furniture with support from Furnitue Animations mod). This feature was present before but was broken in one of the latest updates of the game. Now we fixed it.

### 2. Dynamic Emotional & Modesty System
* **Context-Aware Clothing Detection:** Scans equipped armor, bras, panties, and full-body outfits (`hidePanties` support) to determine upper and lower body exposure, with customizable outfit filter lists in the config.
* **Observer & Camera Sensors:** Embarrassment dynamically scales when a character is unclothed, looked at closely, or facing the camera.
* **Procedural Covering Poses (`enf_cover-*`):** When embarrassment crosses the threshold (`55+`), characters smoothly blend into modesty-covering poses—dynamically transitioning between full-body poses while standing and upper-body arm-covering while walking.
* **Multi-Factor Emotional State:** Simultaneously tracks **Embarrassment**, **Arousal**, and **Pain/Stimulation**, driving layered facial expressions, eye closure, and jaw movement.

### 3. Physiological, Surface & VFX Reactions
* **Dynamic Blush & Body Erythema:** Smoothly blends skin-tone-adapted cheek blush (`face_blush.png`) and localized upper/lower body redness (`body_blush_top.png`, `body_blush_bottom.png`, `body_blush_both.png`) after physical impacts and slaps.
* **Skin Sheen & Arousal VFX:** Dynamically increases skin smoothness (`_SmoothnessDeviate`) under emotional stress and spawns floating heart particles above characters as arousal builds or peaks.
* **Procedural Breathing & Nipple Arousal:** Real-time chest and abdomen breathing cycles that accelerate with arousal and stress, paired with gradual nipple morph responses and clothing clipping protection (`NippleGuard`).
* **Contextual Audio:** Velocity-scaled slap SFX (`skinslap-01..05.ogg`) and optional arousal breathing/moan audio synced with jaw animation.

### 4. Soft-Body Gravity & Kinematic Contact Physics
* **Breast Physics & World-Space Gravity:** Integrates customizable breast jiggle sliders into the character customization menu alongside world-space downward gravity sag, standing-pose compensation, spring inertia, and upward lift morphs (`Morph74`).
* **Kinematic Caress & Impact Coupling:** Connects with *Furniture Animations*' kinematic tracker so hand caresses and slaps during interactions transfer physical impulses to breast and buttock soft-body systems.
* **Built-in Buttock Slap Jiggle:** Includes autonomous procedural glute jiggle physics on impact when no external buttock physics API is active.

---

## 📋 Requirements

* **BepInEx 5.x** (x64) for *She Will Punish Them*
* **Furniture Animations** (**Latest Version Required**) — Essential for autonomous furniture animations, 3D audio synchronization, standalone JSON pose playback, and kinematic proximity/impact tracking.

---

## 📦 Installation

1. Install **BepInEx 5.x** and the latest version of **Furniture Animations**.
2. Extract the archive directly into your `She Will Punish Them\BepInEx\plugins\` folder (or install via Vortex / Mod Organizer 2):
   ```text
   BepInEx/
   └── plugins/
       └── LivingCompanions/
           ├── LivingCompanions.dll
           ├── Dialogue/
           │   └── barks_en.json
           ├── poses/
           │   └── ...
           ├── sfx/
           │   └── ...
           ├── textures/
           │   └── ...
           └── vfx/
               └── ...
   ```
3. Launch the game once to generate the configuration file at `BepInEx\config\com.lorifel007.livingcompanions.cfg`.

---

## ⚙️ Configuration (`com.lorifel007.livingcompanions.cfg`)

All settings can be edited in the `.cfg` file or tweaked in real time via **BepInEx Configuration Manager**:
* **Controls & Carry Offsets:** Adjust `GrabDistance` and fine-tune `LocalPositionOffset` / `LocalRotationOffset` for carried companions.
* **General & Castle AI:** Toggle player character inclusion (`Include Player Character`), autonomous NavMesh castle wandering, and routine intervals (`60s` – `180s`).
* **Visual & Audio Settings:** Customize blush/erythema tint and fade durations, skin sweat gloss, floating heart VFX thresholds, and optional arousal breathing audio.
* **Breast Physics & Gravity Addon:** Enable/disable custom breast physics, adjust gravity sag, inertia, stiffness, damping, caress/impact coupling, and `Morph74` lift sensitivity.
* **Clothing Filters:** Define comma-separated outfit keywords (`Open Chest Outfits`, `Buttocks Covering Outfits`) for custom mod outfits.
* **Debug Overlay:** Press **`F8`** (configurable) to toggle the floating diagnostic HUD showing live Embarrassment, Arousal, Pain, clothing state, and Castle AI status.

---

## 🤝 Compatibility & Notes

* **Safe to install on existing saves.**
* **Mods to Remove (Superseded / Merged):**
  * **Companion Roleplay:** Its features are fully merged into *Living Companions*. Remove their old `.dll` file and folders from `BepInEx\plugins\` before installing to prevent duplicate scripts.
  * **Breast Physics (by Bugerry):** Its jiggle slider logic is already built into *Living Companions* and extended with world-space gravity and kinematic contact physics. Remove the standalone *Breast Physics* `.dll` to avoid duplicate UI sliders and conflicting bone updates.
* **Curvaceous (Optional):** *Living Companions* automatically detects `Curvaceous` and delegates buttock slap impulses to its API when available. If you use both together, set `Enabled = false` under `[Breast Physics]` in `BepInEx\config\com.lorifel007.livingcompanions.cfg` to avoid conflicting breast bone movement (buttock slaps will continue working normally).
* **Tattoos Mod:** Soft-compatible; existing face and torso tattoos are preserved and restored once blush/erythema fades.

---

## 🙏 Credits & Acknowledgments

* **Bugerry** — For the original *Breast Physics* mod logic that inspired the soft-body breast physics integration.
* **Curvaceous** — For sharing buttock jiggle concepts and cross-mod slap API integration.
* **Aedenthorn** — For *Pose Animations*, *Tattoos*, and foundational BepInEx modding patterns for *She Will Punish Them*.
