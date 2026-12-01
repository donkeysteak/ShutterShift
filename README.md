# Shutter Shift

A ghost-photography horror game made for **GitHub Game Off 2026** (theme: *shift*).

You're a photographer with a worn camera in a dark shrine forest. Raising the camera to your eye freezes the spirit walking toward you, but only while you keep her in the viewfinder. Shift the focus and lens into place and take the shot before she breaks free.

**Play it on itch.io:** _link coming soon_

## Controls

| Action | Keyboard | Mouse |
| --- | --- | --- |
| Raise the camera | Ctrl | Right click |
| Focus knob (left) | A / D | Drag or scroll the knob |
| Lens knob (right) | ← / → | Drag or scroll the knob |
| Take photo (camera up) | Shift | Left click |
| Restart | R | — |

The knobs only turn while the camera is up.

**Touch (phones and tablets):** tap to raise the camera, swipe the FOCUS and LENS sliders, and press SNAP to shoot.

## Built with

- Unity 6 (6000.6.2f1), 2D URP, Input System
- WebGL build (1280×720)

To open the project, clone the repo and open the folder in Unity Hub with Unity 6000.6.2f1. The main scene is `Assets/_Project/Scenes/Game.unity`.

## Credits

Game design, programming and art by **Ore**.

### Sound effects and music

The game uses third-party sounds. They are **not included in this repo**. To build the project yourself, download each one, rename it to the file name shown, and put it in the folder listed. The `.meta` files are already in the repo, so Unity reconnects them automatically.

**`Assets/_Project/Audio/SFX/`**

| File | Where to find it |
| --- | --- |
| `kodama_appear.wav` | Freesound: search **"horror kids 02"** by klankbeeld (sound #150017). Horror kids sound by klankbeeld: http://www.freesound.org/people/klankbeeld/ |
| `kodama_hit.wav` | OpenGameArt: search **"Scary High-pitched Ghost"** by Fupi (CC0) |
| `crit_hit.wav` | Freesound: search **"critical hit"** |
| `kids_laugh.wav` | Freesound: search **"Scary laughing sound effect 2"** by reasanka (sound #347912) |
| `lady_scream.wav` | Freesound: search **"Ghost Manifestation 1 Scream from the Tomb"** by OGsoundFX (sound #423008) |
| `lady_laugh.wav` | Search **"Creepy girl thank you laugh"** by alesiadavina (#555970) |
| `shutter.wav`, `failed.wav`, `ghost_hit.mp3` | Search for sounds by **dragon-studio**: camera shutter, failed, ghost hit |
| `camera_knockdown.mp3`, `grudge_hit.wav`, `grudge_miss.wav`, `grudge_croak.mp3` | Search for sounds by **freesound_community**: camera drop, grudge / croak sounds |
| `heartbeat.wav` | Search for **"heartbeat"** by soundreality |

**`Assets/_Project/Audio/Music/`**

| File | Where to find it |
| --- | --- |
| `exorcised_screen.mp3` | Search for music by **neo_panda** |
| `sub_clair-suspense-628719.mp3` | Search **"suspense"** by sub_clair (#628719) |

Thanks to all of these creators for sharing their work.

## License

- **Code** (`Assets/_Project/Scripts`, `Assets/_Project/Editor`, `Assets/_Project/Shaders`): MIT.
- **Original art, story and the Shutter Shift name:** © 2026 Ore. All rights reserved.
- **Third-party sounds** are not included in this repo and belong to their authors (see Credits).
