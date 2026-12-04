# Perimeter — release checklist

## Done in code

- Mobile touch HUD (joystick, look area, action cluster, weapon slots, pause).
- Safe-area layout for HUD, touch controls and the Architect tablet.
- 0.8 minimum canvas scale on narrow phones so the 1180 px tablet fits.
- Mobile input for movement, look, jump, sprint, swim, ladders, interaction,
  weapons, fishing, meals, log dropping and pause.
- Architect Mode on touch: one-finger pan, pinch zoom, two-finger rotate,
  screen-centre preview and a **ПОСТАВИТЬ** button.
- Main-menu save slots: preview, load and delete slots 0–3.
- Save v5: runtime-placed structures and their HP/state survive reload.
- Sleep cannot skip a night raid; SOS cannot soft-lock the story.
- Cyrillic-capable Noto Sans bundle, main-menu layout fixes and in-game credits.
- Procedural taiga ambience with a working Music volume slider.
- Chapter cards hide the mobile quest tracker while visible.
- Android + Web platform configuration menu
  (**Perimeter/Setup/Apply Android and Web Settings**).
- 24/24 editor verification tests pass.

## Before the first Android release

- [ ] Run a full device playtest on a low/mid-range phone (thermals, FPS, memory).
- [ ] Create an Android keystore and enable release signing.
- [ ] Verify touch feel on a real device (look sensitivity, button reach, notch).
- [ ] Play through all five chapters on device with autosave/load.
- [ ] Check APK/AAB size and texture compression settings.
- [ ] Prepare store listing, icon, screenshots, age rating and privacy policy.
- [ ] Decide about ads/IAP: the current `MonetizationManager` is a mock.
- [ ] Add RU/EN localization if the store requires English.
- [ ] Add analytics/crash reporting if desired.
- [ ] Final balance pass for food, resources, raid difficulty and XP curve.

## WebGL (secondary target)

- [ ] Rebuild when a release candidate is ready (no build was made in this pass).
- [ ] Serve `.br` files with `Content-Encoding: br` or rely on the enabled
      decompression fallback.
- [ ] Test mouse and keyboard on desktop WebGL; touch controls appear only on
      touch devices.

## Editor preview

Use **Perimeter/UI/Toggle Mobile Controls Preview** and re-enter Play Mode to
see the touch HUD in the editor. The setting is stored in `PlayerPrefs` and does
not affect builds unless enabled there.
