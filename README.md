# IronLiturgy

## Control kit

One worn-gunmetal part for every type of cockpit control, modelled in Blender. Each part works with
your hands in VR the way the cockpit's own controls do. Every part is shown on its own stand, then
put to use on three example panels.

**To open it:** open `Assets/_Project/Scenes/ControlKit_Showcase.unity` and press Play with the
headset on over Quest Link.

- Teleport between the floor spots and snap turn with the sticks.
- The **DEMO** switch on the look panel starts and stops demo mode. In demo mode, every part works
  through its states on its own loop. Touch a part and the demo lets go of it at once. About 2 s
  after your hand leaves, the demo eases the part back from wherever you left it.
- The **WEAR** and **GRIME** sliders on the same panel set how chipped and how dirty the whole kit
  looks.

The GIFs below show demo mode running.

### The parts

| Part | What your hand does |
|---|---|
| ![K1 toggle](docs/media/control-kit/toggle.gif) | **K1 toggle.** Flick the bat with a fingertip. It gives under the finger, then snaps over with a click. |
| ![K2 three-position toggle](docs/media/control-kit/toggle-3.gif) | **K2 three-position toggle.** Same flick, with a centre stop: one position per flick. |
| ![K3 guarded toggle](docs/media/control-kit/guarded.gif) | **K3 guarded toggle.** Flick the cover up, then the switch under it. The switch can't be touched while the cover is shut, and shutting the cover turns the switch off. |
| ![K4 push button](docs/media/control-kit/button.gif) | **K4 push button.** Press with a fingertip. It clicks once at the bottom of its travel and lights while held. |
| ![K4 latching button with K11 lamp](docs/media/control-kit/button-latch.gif) | **K4 latching button, K11 lamp.** Press once for on, again for off; its lamp shows the state. |
| ![K5 stepped rotary](docs/media/control-kit/rotary.gif) | **K5 stepped rotary.** Grab and twist through 30° detents. Let go between two detents and it settles on the nearer one. |
| ![K6 spring rotary](docs/media/control-kit/rotary-spring.gif) | **K6 spring rotary.** OFF, ON, START. Let go at START and it springs back to ON. |
| ![K7 key](docs/media/control-kit/key.gif) | **K7 key.** Seat the key, then a quarter turn takes it to ON. It only comes out at OFF, with a straight pull. A dropped key goes back to its keyhole after 2 s. |
| ![K8 gated lever](docs/media/control-kit/lever.gif) | **K8 gated lever.** Lift the lever to clear the gate between CUTOFF and IDLE, then push it forward. |
| ![K9 T-handle](docs/media/control-kit/t-handle.gif) | **K9 T-handle.** Pull it out. Let go past 80% of its travel and it latches out. Push it back in to unlatch it. |
| ![K10 chain pull](docs/media/control-kit/chain.gif) | **K10 chain pull.** A swinging chain: knock it with a hand, or grab the handle and pull. |
| ![K12 gauge](docs/media/control-kit/gauge.gif) | **K12 needle gauge.** The needle springs to its reading and settles in about half a second. |
| ![K13 caution panel](docs/media/control-kit/caution.gif) | **K13 caution panel.** A 4 × 2 grid of lit tiles. Each tile is off, on, dim or blinking. |
| ![Settings screen](docs/media/control-kit/swing-screen.gif) | **Settings screen.** Grab either handle and put the screen where you want it: it stays there and keeps clear of the sticks and your knees. Press a row key, then the up or down key, to change that setting. It's saved at once. Bring it back near the wall and let go: it goes home and shows its standby page. |

### The panels

**Overhead strip.** A guarded battery master, two-position and three-position toggles, a dimmer
rotary, press-to-test and master-caution buttons, the caution panel, and the chain pull hanging
beside it.

![Overhead strip](docs/media/control-kit/panel-overhead.gif)

**Start-up panel.** The key, the spring rotary, two starter buttons, two gated levers and three
gauges.

![Start-up panel](docs/media/control-kit/panel-start-up.gif)

**Settings face.** A display plate with five bezel buttons down each side.

![Settings face](docs/media/control-kit/panel-settings.gif)
