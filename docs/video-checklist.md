# Video checklist (2026-12-11, updated after Task 9)

Built from the rubric mapping in the design doc (`IronLiturgy-notes/design/2026-11-13-proving-ground-design.md`). The
course's own assignment text isn't in the repo or the notes, so check this against it. The plan says 3 to 5 minutes,
captured in the headset over Link.

## Intro: what to say (about 30–40 s, over the cold, dark cockpit)

Pick three or four of these; you don't need all of them. Taken from the design docs.

- **What it is.** *Iron Liturgy: Proving Ground*. You're a pilot being certified on a heavy, cramped walking mech that pilots call the "Tin Coffin". You power it up by hand, walk the test course and fire on the range.
- **The goal.** Make you feel like you're *inside* heavy powered armour: the weight, the servo noise, a machine that answers a little slowly.
- **Why VR.** Every control is something real you grab, flip or push: a key, guarded switches, breakers, a gear lever and two sticks. A flat screen can't give you "my hand is on the throttle of a four-metre machine."
- **Why seated.** You never leave the seat, and the cockpit frame around you is what keeps a big machine's movement comfortable in VR.
- **The look.** Analog and grimy rather than sleek sci-fi: worn steel, brass, messy wiring, amber CRTs, warning lamps. The mood is gothic and industrial, with *Warhammer 40k* as a mood reference only; every model and name is original.
- **The name.** Starting the mech is a ritual: key, battery, APU, each drive, the leg locks, in order, by hand. Do it out of order and it coughs or refuses. That's the "liturgy".
- **Inspirations.** The cramped mechanical feel of *VOTOMS*, the cockpit coming online in *Titanfall 2*, hand-driven cockpits in *Engines of Destruction*, separate legs and torso from *MechWarrior*, and *Steel Battalion*'s control layout.
- **Platform.** PC VR, built in Unity 6 with OpenXR and the XR Interaction Toolkit, and played on a Quest 3 over Link.

Lines to drop in later, at the moment they happen:
- At the first walk: "The legs and torso are separate. The stick twists the torso, so you can face a target and keep walking past it."
- At aiming: "The stick does the big swings, and your head does the final lock-on."
- At the settings screen: "Comfort is a setting: smooth or snap twist, the vignette, sway, and the ride jolt."

## Rubric items: show each one on camera

| # | Rubric item | What to show | Say |
|---|---|---|---|
| 1 | Two locomotion options | Waived by Prof. King (2026-11-16). Show it anyway, briefly: gear lever and move stick walking, then the torso twist. | "Locomotion was waived; the mech drives on a gear lever and stick." |
| 2 | Two interaction methods | **Grab:** the throttle, a lever, the purge chain, the key. **Poke:** a toggle switch, a push button, the settings screen. | Name both methods as you use them. |
| 3 | Grabbables with physics | Take an ammo box out of the rack and drop it; pull the key and drop it on the floor (it stays in the cabin). | |
| 4 | Other Rigidbody physics | Fire the cannon: spent casings fly. Kick an empty ammo box out. Hit range targets. | |
| 5 | Placement (sockets) | Seat an ammo box in a rack slot; put the key back in its lock and turn it. | |
| 6 | Creativity / character | The five-step cold start, the purge chain, the gothic CRT housings, the valve station, the armoured shutters. | |
| 7 | Settings menu, 2+ options | Bring the settings screen down and change TWIST (SMOOTH to SNAP 30) and VIGNETTE (OFF to LOW). Show VOLUME too. | "Settings save between sessions." |
| 8 | Audio + haptics | Let the start-up play out loud: relay, APU whine, starter grind, a deliberate cough, both drives catching. Fire the cannon. | Haptics don't show on video: say so as a switch clicks under your finger. |
| 9 | Comfort / vignette | VIGNETTE on while walking; SNAP twist; mention the SWAY, SHAKE and RIDE JOLT settings. | |
| 10 | Seated / standing | Seated play; RECENTER SEAT, and the auto reseat when you close the menu. Every control within reach. | |
| 11 | 90 fps / draw calls / LOD | **Measure first:** frame time and draw calls in the headset. Put the numbers on screen or say them. | |
| 12 | Baked lighting | **Check first** that the proving ground's lighting is baked. The cockpit uses baked masks for its wear and grime. | |

## Suggested order (about 4 minutes)

1. **0:00–0:40.** Title, then sitting in the cold, dark cockpit. The intro talking points above.
2. **0:20–1:30.** The cold start: BATT (dome and DC VOLTS come up), key, APU to START (the volts climb to 26), one deliberate early IDLE (the cough), both drives (GEN OFF lights amber), GEN L and R ON (the lights go out, 28 V), APU to OFF, the leg locks. The sound carries this part. Optional beat: pull the FAN breaker and push it back in. Covers 2, 6 and 8.
3. **1:20–1:50.** Settings: TWIST, VIGNETTE, VOLUME, RECENTER SEAT. Covers 7, 9 and 10.
4. **1:50–2:30.** Walk out: gear lever, stick, a twist with the vignette on. Covers 1 and 9.
5. **2:30–3:20.** The range: MASTER ARM, aim, fire, casings, targets falling, dry fire, reload a box from the rack. Covers 3, 4 and 5.
6. **3:20–3:40.** The purge chain when it's hot; the steam.
7. **3:40–4:10.** Making-of: the cockpit modelled in Blender through Blender MCP with AI assistance, plus the systems map. Include the performance numbers. Covers 11 and 12.
8. **4:10–4:20.** Outro.

## Avoid on camera until Phase 2 lands

- The gyro, HYD controls, the CAUTION legends (except BUS LOW) and the CRT text. They're built but don't do anything yet, and the CRT screens are dark.
- Working since Tasks 8 and 9 (fine to show): the breakers (FAN, HUD, CAB LT, SHTR, ARM, FEED), GEN L/R, DC VOLTS, GEN OFF, BATT DISCH, BUS LOW, the APU going off, the flicker with the generators skipped.
- The wiper and roof hatch are modelled but don't move yet (Phase 3).

## Before recording

- [ ] Measure frame time and draw calls in the headset.
- [ ] Confirm the proving ground's lighting is baked.
- [ ] Set VOLUME so the start-up is clear over your voice.
- [ ] Practise the cold start once, so the cough lands when you mean it to.
