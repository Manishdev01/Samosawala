# Samosawala: 60-Second Chaos Slice (Unity 3D prototype)

A first-person street-food stall prototype focused on core mechanics, physics and game feel.
Everything is built from primitives, procedural textures and procedural sounds, so there are no art or audio files.

## How to open

1. Open the project in **Unity 6** (Built-in render pipeline; URP also works for the scene geometry).
2. In the menu bar: **Samosawala > Build Prototype Scene**.
   This generates the textures, materials and `Assets/Samosawala/Scenes/Samosawala.unity`, and adds the scene to Build Settings.
   Run it again after pulling changes so the scene picks up new props and lighting.
3. Press **Play** and click once to open the stall.

No extra packages are needed. The NavMesh is baked at runtime with Unity's built-in `NavMeshBuilder`, and input works with the new Input System, the legacy Input Manager, or both.
The builder switches the project to **Linear** colour space and sets 4x MSAA and soft shadows.

## Controls

| Input | Action |
|---|---|
| WASD / Shift / Space | Move / run / jump |
| Mouse | Look |
| LMB or E | Grab the item under the crosshair, or place the held item |
| Hold RMB, release | Charge and throw the held item |
| Scroll | Move the held item nearer or further |
| R | Restart |
| Esc | Free the mouse |

## How to play

1. Drop raw samosas from the tray into the kadhai.
2. They turn golden after 6 s. For the next 2.5 s they glow: that's the **PERFECT** window. Pull them out then for +Rs 5 each.
   After 13 s they burn (Chaos, plus black smoke).
3. Put golden samosas on the serving thali (green rim). Each customer shows an **order bubble** with how many samosas they want (1–3).
4. Finishing orders back to back builds a **combo** (x1.5, x2 ... up to x3 cash). Any Chaos breaks it.
5. Finish an order while the customer is still patient for a **quick-service tip**.
6. **VIPs** (gold turban and sash) pay double but are less patient.
7. A samosa that touches the floor is **dirty**: customers refuse it. Toss dirty or burnt samosas into the green **kachra dabba** (bin) to lower Chaos.
8. With 20 s left, **RUSH HOUR** starts: the full queue of 4, faster arrivals, more VIPs.
9. The round ends after 60 s, or early if Chaos hits 100. The results screen gives 1–3 stars, your score and your best score (saved).

| Event | Effect |
|---|---|
| Golden samosa served | +Rs 15 x combo (x2 for a VIP) |
| Served in the perfect window | +Rs 5 bonus |
| Order finished quickly | +Rs 10 tip, combo +1 |
| Burnt samosa | +6 Chaos |
| Raw, burnt or dirty samosa served | +10 Chaos, customer storms off |
| Customer runs out of patience | +12 Chaos |
| Hitting a customer with a thrown item | +15 Chaos |
| Plates, bottles, stools or samosas hitting the floor | +3 to +6 Chaos |
| Dirty or burnt samosa binned | −4 Chaos |

## Mechanics (mapped to the brief)

**1. Grab & throw physics** (`PhysicsGrabber`, `Grabbable`)
- Samosas, plates, bottles and stools can be picked up, placed, thrown or knocked over.
- Held items stay *dynamic* rigidbodies driven toward a hold point by velocity, so they still collide with the world.
- Throws are charged (hold RMB) and inherit the player's velocity.

**2. Fryer timer** (`Fryer`, `Samosa`)
- Raw → Golden (6 s, with a 2.5 s perfect window) → Burnt (13 s). The colour blends continuously.
- The HUD bar marks the perfect window in gold and flashes **PULL NOW!**
- Oil bubbles, steam, gas flames, a sizzle loop and the glow light all scale with how many samosas are frying.

**3. NPC queue & chaos trigger** (`CustomerQueue`, `CustomerNPC`)
- Up to 4 customers walk up with a `NavMeshAgent` and wait in line. The line moves forward as customers leave.
- Orders get bigger, patience gets shorter and customers arrive faster as the round goes on.
- Customers have random outfits, swinging arms and legs, and a face that frowns as patience drops. They put their hands on their hips when impatient, hop when served, and run off with their hands up when angry.
- They switch to **Angry / Flee** on timeout, when hit by a thrown object, or when served a raw, burnt or dirty samosa.

**4. Mini counter** (`GameManager`, `ServeZone`, `Dustbin`)
- Cash, combo, tips, VIP pay, Chaos, rush hour, stars and best score (PlayerPrefs).

## Graphics
- Golden-hour lighting: low warm sun, procedural sky, warm fog, a realtime reflection probe.
- A hanging bulb (shadowed) over the work area, fairy lights along the awning, sodium street lamps.
- Procedural textures with generated normal maps: wood grain, plaster, paving, asphalt, striped awning, fried crust, and building facades with lit windows.
- A puffy, crimped samosa mesh. Golden samosas steam, perfect ones glow, burnt ones smoke.
- Street dressing: shop shutters and boards, overhead wires, bunting, crates of potatoes and onions, a gas cylinder, a menu board, a jar shelf, plants and a bench.
- Particles for oil splashes, impact dust, crumbs, coin sparkles and smoke.
- HUD with rounded panels, order bubbles, patience bars, combo and rush-hour banners, a red flash on Chaos, and a results screen with stars.

## Code layout

```
Assets/Samosawala/
  Scripts/Core         GameManager, GameInput (input wrapper), Sfx, CameraShake, PhysicsCompat
  Scripts/Player       FirstPersonController, PhysicsGrabber
  Scripts/Interaction  Grabbable, ImpactChaos, Floor, Dustbin
  Scripts/Food         Samosa, Fryer, SamosaSpawner, ServeZone
  Scripts/NPC          CustomerQueue, CustomerNPC, RuntimeNavMesh, NavStatic
  Scripts/Visuals      ProcTex (procedural textures), Fx (particles)
  Scripts/UI           HUD (IMGUI)
  Editor               SamosawalaSceneBuilder (one-click scene generation)
```
