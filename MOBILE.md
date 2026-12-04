# Mobile controls (Android / touch WebGL)

The runtime HUD is built automatically on Android and on touch-capable WebGL.
Desktop builds use keyboard/mouse only; mobile builds use touch only. The two
schemes do not fall back to each other.

## Touch layout

- **Left stick** — movement.
- **Right drag area** — look around.
- **УДАР** — attack / use the active tool (hold for fishing and bows).
- **ДЕЙСТВ.** — interact (E), including ladders and workstations.
- **ПРЫГ** — jump / climb exit.
- **БЕГ** — hold to sprint.
- **ПРИЦЕЛ** — hold to aim the rifle.
- **ПЕРЕЗ.** — reload the crossbow.
- **ЕДА** — quick meal at the outpost.
- **БРЁВ.** — drop a carried log.
- **1–5** — weapon slots.
- **II** — pause.
- **ПЛАНШЕТ** — open Architect Mode.

## Architect Mode

- One finger drag pans the camera.
- Two-finger pinch zooms.
- Two-finger horizontal drag rotates the view.
- The blueprint preview follows the screen centre.
- **ПОСТАВИТЬ** places the selected blueprint.
- Q/E rotation buttons and the blueprint strip remain available.
- **ЗАКРЫТЬ** returns to first-person view.

## Safe area and scaling

The touch HUD and the HUD panels use `Screen.safeArea`. On narrow screens the
canvas scale factor is allowed to go down to 0.8 so the 1180 px architect
tablet still fits.

## Editor preview

Use **Perimeter/UI/Toggle Mobile Controls Preview** and re-enter Play Mode to
see the touch HUD in the editor. The flag is stored in `PlayerPrefs`, so it does
not affect builds unless explicitly enabled there.

## Platform settings

Run **Perimeter/Setup/Apply Android and Web Settings** in Unity to apply:

- Android package `com.perimeter.warden`, ARM64, IL2CPP, min SDK 25, landscape.
- OpenGL ES 3 graphics API for Android.
- Brotli compression and decompression fallback for WebGL.

No build is started by that menu item.
