# Iron Liturgy: Proving Ground

A seated VR game about piloting a heavy, cramped walking mech. You're a pilot being certified on a
four-metre machine the crews call the "Tin Coffin": start it up by hand, walk it round the test
course, and fire on the range.

[![The cockpit in the demo video](docs/media/cockpit/hud.jpg)](docs/media/iron-liturgy-demo.mp4)

**[Watch the demo video (11:46)](docs/media/iron-liturgy-demo.mp4)**

## The cockpit

| | |
|---|---|
| ![The whole cockpit from behind the seat](docs/media/cockpit/overview.jpg) | ![Starting the leg drives](docs/media/cockpit/start-up.jpg) |
| The whole cab from behind the seat: sticks, gear lever, start-up console, dash, and the valve station on the left wall. | The start-up console: the APU and each leg drive are started by hand. |
| ![Walking the range](docs/media/cockpit/hud.jpg) | ![Lining up a shot](docs/media/cockpit/aiming.jpg) |
| On the range, with the amber HUD and the cannon arm outside the window. | Lining up a shot. The stick does the big swings and your head does the final lock-on. |
| ![The settings screen](docs/media/cockpit/settings.jpg) | ![The overhead panels under the red dome light](docs/media/cockpit/overhead.jpg) |
| The settings screen drops from the ceiling. | The overhead panels and the purge chain under the red dome light. |

## What's in it

- **A cold start you do by hand.** Key, battery, APU, each leg drive, the generators, then the leg
  locks. Do it out of order and the mech coughs or refuses. That's the liturgy.
- **Live electrics.** Sixteen breakers, generator and battery volts, caution lamps, and lights that
  flicker if you leave the generators off.
- **Walking.** A gear lever and a move stick. The torso twists apart from the legs, so you can face a
  target and keep walking past it. The legs step with inverse kinematics, and you can dash.
- **The cannon.** Load a chain-fed ammo box by hand, fire, then dump the empty box out of the side.
  Spent casings and boxes stay on the ground.
- **Comfort settings.** Drive scheme, smooth or snap twist, aim mode and lock-on size, inverted
  pitch, cockpit sway and shake, ride jolt, volume, and seat recentering. The seat also recenters on
  its own when you close the menu or put the headset on.
- **Sound and haptics.** Start-up whines and coughs, the cabin fan, switch clicks, and footsteps you
  feel in the controllers.

Every model is original and modelled in Blender. The mood is gothic and industrial: worn steel,
brass, messy wiring and amber CRTs. It draws on *VOTOMS*, *Titanfall 2*, *Engines of Destruction*,
*MechWarrior* and *Steel Battalion*.

## Running it

- Unity 6000.3.24f1 (6.3 LTS), URP, OpenXR and the XR Interaction Toolkit 3.5.
- PC VR. Built and tested on a Quest 3 over Quest Link.
- Open `Assets/_Project/Scenes/ProvingGround.unity` and press Play with the headset on.

## Control kit

Every cockpit control (toggles, guarded switches, rotaries, the key, gated levers, pulls, gauges)
was first built and tested on its own in a showcase scene. See [docs/control-kit.md](docs/control-kit.md).
