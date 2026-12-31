# Zapnapper: rules for this project

iPhone endless runner, Unity 6000.3, portrait, 60 FPS on Metal (iOS 17 and later). A thief sprints away with a stolen, crackling bolt of lightning. Read `HANDOFF.md` (if present) for background and build steps.

## Gameplay stays as it is
- Preserve existing gameplay mechanics. Do not change `Game/Assets/Rules`, `Resources/Settings.txt`, movement, input, collisions or the game loop for a visual change. Touch them only where needed to attach an effect.
- The rules are plain C# with no Unity, so a server can replay a run. After any change the rules tests must still pass with cross-check code `b73731fa2b360032` (rules version 5).
- Visual systems only read the rules. Keep them decoupled: react to `StepEvents`, or live in their own modular child component.
- Curves, shakes and effects move only what is drawn, never what the rules use.

## Rendering
- Unity URP with HDR on, ACES tonemapping and Bloom. Settings live in `Game/Assets/Rendering` and the scene; `Runner/Set up storm look` rebuilds them.
- Colour space is Linear.
- All custom shaders must be URP and iOS Metal compatible, and support both the SRP Batcher (one `UnityPerMaterial` block, the same in every pass) and GPU Instancing.
- Anything drawn in the world must use `Bend()` from `Storm.hlsl`, so that everything curves together.
- Real-time shadows reach about 30 m. The bolt's light casts none.

## Effects
- New effects and particles must use object pooling or pre-warmed emitters. Never call `Instantiate()` or `Destroy()` during a run.
- No memory allocation per frame.
- No rapid full-screen flashes. Flicker stays small and near the bolt, and is calmer with Reduced motion.

## Art
- Realistic, moody storm: wet surfaces, dark fog, high contrast, bright electric light. Hazards must stay readable at top speed and differ in shape and brightness, not only colour.
- The thief and cloud are sculpted by `Art/make_models.py`; run it, then `Art/check_models.py`, after changing them. Never edit the `.bytes` files.
- Everything is original. Ask the owner before adding anything paid, downloaded or a plugin.

## Checking
- `Tests/check-screens.ps1` builds for the PC, plays set moments in seven screen shapes and saves pictures in `Tests/build/screens`.
- Windows Smart App Control may block unsigned files on the development PC. Never work around it; use the GitHub workflows instead.
- Publish only with `publish.ps1`. Never push `main` or a working branch directly. `-Branch name` publishes a working branch.
