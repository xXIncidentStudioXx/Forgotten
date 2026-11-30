# Old Combat (retired 2026-11-10)

> "ok i think for now im going to do away with the ready combat system for now but id like to keep what we have to referance for
> other things so put it all in a folder Called Old Combat for now"

This folder sits next to `Assets`, so Unity does not compile anything in it. It's a snapshot of the ready combat system as it was
on 2026-11-10, kept for reference.

## What's here
- `Scripts/Player/Combat.cs` - the whole fighting system: ready stance on R, blows picked by the walking keys (seven directions,
  stab, rising, push), heavies, three-blow combos, held directional blocks, ripostes, guard breaks, bouncing off walls/guards,
  weapon hit-box sweeps (`SweepWeapon`), the weapon stat table (blade, axe, knife, shovel, spears, bone club).
- `Scripts/Creatures/DarkPlayer.cs` - the Dark Player sparring foe (AI, formations, side steps, crouching, topples).
- `Scripts/Creatures/TrainingDummy.cs`, `Scripts/Player/HitBoxView.cs` - the dummies and the F3 hit-box view.
- Full copies, as they were, of the files the system reached into. The combat parts in them:
  - `PlayerModel.cs` - `WeaponHitBox` / `GuardTouches` (~line 212-260), `BlowBody` (~4175), `BlowPaths` (~4458), `BlockKeys` (~4474),
    `WeaponPose` facade for the Dark Player (~4536), `HeavyBody`, `BounceKey`, `ChainEase`, `ArmedCombatPose` (~4577-4700),
    `CombatPose`, the ready / at-ease blade stances, the sword lag and walking guards in `HoldPose`.
  - `PlayerController.cs` - `ReadySpeedFactor`, the side step (`SideStepTime`, `SideStepCooldown`, ~line 60 and ~930).
  - `BlockInteractor.cs` - the `Combat.OwnsLeft` / `OwnsRight` hand-offs, Dark Player and dummy spawns.
  - `Inventory.cs` - creative entries for the Dark Player and dummies.
  - `Beast.cs`, `Rat.cs` - bites/paws asking `Combat.ParryWith`; the spider's leg guard (`GuardTouches`, `GuardBreak`, `GuardHeld`).
  - `Bodies.cs`, `Stakes.cs` - Dark Players pushed and staked.
  - `UI/GameKeys.cs` - `Action.Ready` (R). The R key is still used in the game for half-way blocks, so it stays.
- `Combat Preview/` - the Combat preview page (stances, swings, blocks, play mode) with its block GIFs. Open `index.html` in a browser
  (it loads three.js from a CDN). The live copy is the "Combat" artifact.

## Design notes
The project's notes stay in the Forgotten project: `claude/combat.md` (the full history), `claude/combat-removals.md`,
`claude/heavy-breaks-guard.md`, `claude/training-dummies.md`, `claude/tools-and-weapons.md`, `claude/old-combat.md`.

## What the game does now
- `Combat.cs` in Assets is a small stand-in: same public names, always at rest (never ready, never swinging or guarding, never takes
  the mouse, nothing is parried). It still plays the hurt thump and holds the shared helpers (HurtFlash, BoxHit, ClashSound, HurtSound).
- Left click on a rat or an animal strikes it with whatever you hold (BlockInteractor): tools as before, and the Rusted Blade and a
  Large Bone hit for 2, a sharpened stick 1.5.
- The Dark Player is gone (its file in Assets is empty - safe to delete in Unity), and the dummies and Dark Player are off the creative pages.
- The combat poses are still in `PlayerModel.cs` but never play. They can be cut out later.

## Bringing it back
Copy `Scripts/Player/Combat.cs` and `Scripts/Creatures/DarkPlayer.cs` back over the stand-ins, and restore the few edits listed in
`claude/old-combat.md` (Bodies, HitBoxView, Stakes, BlockInteractor, Inventory).
