# Low tier cost ledger (read and counted, not profiled)

Branch `demo/a1-low-cost`, cut from `release/paid-demo` at 08219985. Nothing here was run in Unity. Every number is marked:
**counted** (read from a file in the repo), **measured** (read from the build-eighteen Low perf report of an automated 8-minute
match on the 8 GB test laptop: 1920x1080 window, render scale 0.75 = 1,166,400 pixels, 22 fighters, vsync 60), or **estimated**
(my arithmetic; the console factor is a guess: its CPU cores are taken as 4 to 5 times slower than the test laptop's, its GPU
about 2 times slower).

## 1. What Low asks for (counted)

| Setting | Low (`CriticalMass_URP_Low.asset`, quality levels 0 and 1) | Note |
|---|---|---|
| Renderer | Forward, no renderer features (`m_RendererFeatures: []`), intermediate texture Auto | Outlines are a second pass in CMToon (`SRPDefaultUnlit`), not a feature |
| Render scale | 0.75 in the asset; FrameGovernor overwrites it at run time from the pixel budget (2.1 M) and the dynamic scale (floor per level) | `FrameGovernor.cs` ApplyPixels |
| MSAA, HDR | off, off | |
| Depth / opaque texture | off, off | No shader on Low may need them |
| Shadows | main light shadows unsupported, distance 0; fighters use blob shadows (`QualityTable.For`, Low row) | Scenery shadow proxies were still built, now fixed (below) |
| Additional lights | per pixel, 2 per object, no shadows | Only one light exists in the game (the sun, `GameBootstrap.cs:104`): costs nothing |
| Post-processing | none (`WorldLookBudgets.Low.Post = false`; WorldPost turns camera post and its volume off) | |
| Volume updates | were every frame for every camera; now on request (commit below) | |
| Lens flares | were supported, none exist; now off on Low (commit below) | |
| SRP Batcher | on; dynamic batching off; GPU Resident Drawer off | |
| Skinning | `gpuSkinning: 1`, `meshDeformation: 2` (GPU, batched, needs compute) | See cost 5 |
| Fighters | everyone but your own at LOD1 (1,500 triangles), your own LOD0 (at most 4,500); outline hull on LOD1 too; poses beyond 12 u every third frame | `QualityTable.cs:83` |
| Scenery | no outline pass, no shadow casting, no extra clutter, plain rock | `RenderTier.Policy`, `QualityTable.ExtraClutter` |
| Particles | ambient: embers 24 at braziers, one draw; no motes, no leaves | `WorldLookBudgets.Low` |

## 2. The top fifteen costs at Low, ranked for the console

The console's risk is the main thread, not the GPU: on the test laptop a normal Low frame spends about 5.5 ms of real work on the
main thread (measured), which is about 22 to 28 ms on the console's cores (estimated) against a 33.3 ms frame at 30 fps.

| # | Cost | Where | Size | Sure? |
|---|---|---|---|---|
| 1 | UI canvas rebuild and re-batch | `PostLateUpdate.PlayerUpdateCanvases`; 45 canvases made in code; the Depth HUD canvas (`Hud/Mechanics/DepthHud.cs:318`) carries the fighters' name tags, which move every frame (`DepthHud.cs:123`, `:951` to `:966`), next to its prompt, event bar and coin pieces, so the whole canvas re-batches each frame | 1.46 ms a normal frame, 1.85 ms in spikes (measured) = about 6 ms on the console (estimated) | total measured; which canvas, estimated |
| 2 | Render submission on the main thread (culling, render graph, draw setup) | `PostLateUpdate.FinishFrameRendering` | 1.25 ms normal, 1.80 ms spikes (measured) = about 5 ms (estimated) | measured; console factor estimated |
| 3 | LateUpdate scripts as a whole | 168 Update/LateUpdate methods in Runtime; ActorViews, the name-tag HUDs and about 100 small ones | 1.76 ms normal, 2.21 ms spikes (measured) | measured |
| 4 | Fighter and Kaiju views: pose, LOD, props, faces | `View/ActorViews.cs:253` (Sync), `View/Anim/ActorAnimator.cs`, `View/Anim/KaijuAnimator.cs` | 0.65 ms normal, 0.72 ms spikes with 22 fighters (measured) = about 4 ms with 32 on the console (estimated); about 4 KB a frame attributed to it (measured, approximate: heap-block deltas) | measured |
| 5 | Skinning | `meshDeformation: 2` needs compute shaders. Under the console's older graphics API fallback (feature level 10) there are none, so skinning would fall back to the CPU | 6 visible skinned bodies at p50, 11 at p95 with 22 fighters (measured); 32 bodies at the hill, 31 x 1,500 + 4,500 triangles (counted) | which path runs: only the console shows |
| 6 | GPU pixels: lit toon pass plus outline pass per fighter, ground, water, fog haze, cloud floor | all CMToon meshes draw twice (lit + hull) | 7.2 ms p50, 10.8 ms p95 (measured) = about 14 to 22 ms at 1600x900 on the console (estimated), inside the 28 ms GPU budget | medium |
| 7 | Set-pass calls (shader or material state changes) | 342 materials loaded in the match (measured); scenery combined per chunk and material | 55 p50, 68 p95 with 22 fighters (measured); 32 fighters and the grown Kaiju at the hill may pass the 100 budget (estimated) | medium |
| 8 | Draw calls | as above | 161 p50, 187 p95 (measured); about 230 to 280 with 32 on screen (estimated: each on-screen fighter is about 4 draws: body, hull, weapon, weapon hull); budget 600 | medium |
| 9 | Garbage collection pauses | managed allocations, mostly in LateUpdate (3.5 KB a frame, measured, approximate) | 26 collections in 8 minutes, worst 7.7 ms (measured); on the console perhaps 15 to 30 ms, one dropped frame each (estimated) | collections measured |
| 10 | Update scripts | `Update.ScriptRunBehaviourUpdate` | 0.68 ms normal (measured) | measured |
| 11 | Render targets alive during the match that belong to the end screen and highlights | Result Figure 1930x2096 RGBA8 15.4 MB, Result Figure Shadows 3072x1024 R32F 12 MB, Moment Capture 1920x1080 7.9 MB, four highlight stills 640x360 (measured) | about 39 MB of GPU memory | measured |
| 12 | Mesh memory | 2,101 meshes, 152.7 MB (measured); 283 of 340 imported models have Read/Write on (counted), which keeps a CPU copy; disabled scenery shadow proxies (largest 4.1, 3.4, 2.4 MB, measured) | 150 MB, of which 12 to 20 MB were the proxies (estimated) | measured; proxies now not built |
| 13 | Volume blending every frame for every rendering camera on Low, read by nothing | URP, `m_VolumeFrameworkUpdateMode: 0` | about 0.05 to 0.1 ms a camera on the laptop, 0.2 to 0.4 ms on the console (estimated) | low; measure |
| 14 | Texture memory | 171 textures, 95.6 MB (measured); fighter hero textures 2048x2048 BC7, 5.3 MB each, for a body 40 to 80 pixels tall at the gameplay camera (measured + estimated) | 95 MB; mip maps are on (429 of 501 textures, counted), so bandwidth is fine and only memory is spent | measured |
| 15 | Simulation | `Sim` slot | 0.11 ms a frame (measured) = about 0.5 ms (estimated) | not a worry |

Also counted and found cheap or already handled: fog of war uploads its texture on its own clock, not every frame
(`View/Fog/FogOfWar.cs:114`); all HUD text goes through `HudText.Set` / `NumberCache`, which skip unchanged text; every
`Shader.PropertyToID` is a static field; only 2 files use LINQ; textures are compressed and none is Read/Write; audio music is
compressed in memory or streamed, effects are small.

## 3. Savings made (nobody sees them), one commit each

1. **Low tier: volumes update on request. (commit e1e6d785).** `CriticalMass_URP_Low.asset` `m_VolumeFrameworkUpdateMode` 0 to 1 (ViaScripting),
   and the same line in `Editor/ProjectSetup.cs` so a re-run of the setup keeps it. Nobody sees it: Low renders no
   post-processing and no script reads the volume stack; each camera keeps one snapshot. Medium and High keep every frame.
2. **Low tier: lens flare support off. (commit 5241a047).** `m_SupportDataDrivenLensFlare` and `m_SupportScreenSpaceLensFlare` 1 to 0 on Low,
   also in `ProjectSetup.cs`. The game has no lens flare; Low has no post-processing. Tiny saving (URP's per-frame checks).
3. **Scenery shadow proxies only where scenery casts. (commit 2ea18d48).** `View/Dressing/WorldView.cs` BuildGroupsSteps skips collecting and
   building the "Shadow NNN" meshes when `RenderTier.Policy(q).sceneryShadows` is false (Low and Medium), and `NeedsRebuild`
   also rebuilds when that policy changes. Before, they were built and switched off (`ch.Shadow.enabled = shadowsOn`), so they
   drew nothing. Saves their mesh memory and one loading step per casting piece and per chunk. High is unchanged.
4. **Health bars: one place write a bar a frame, none when it is already there (commit 4aee4bee).**
   `Hud/Player/HealthBars.cs` works out each bar's final place first (centre, then the crowd separation) and writes it once
   through `HealthBars.MoveTo`, which skips the write when the bar is exactly there; before, every shown bar was written twice
   a frame in the demo and crowd paths and once on walls. **Estimated saving:** 21 to 31 fewer RectTransform writes a frame at
   16 v 16, plus the skipped ones; about 0.01 to 0.03 ms a frame on the test laptop, 0.05 to 0.1 ms on a weak PC. Basis: it sits
   inside the measured Hud slot (0.19 ms a normal frame, cost 3) and a RectTransform write with its change notice is taken as
   0.3 to 1 microsecond (estimated). **Why nobody can see it:** every bar ends each frame on exactly the same float place as
   before (the compare is exact, not approximate), and the value the old second write read back is the same value passed on
   now. A write that is left out is one that would have put the same number back. **How to measure on the older Air:** a
   Balanced match at Low with the perf report on (the build-eighteen "shown" run, 22 fighters), read
   `frame_recorder.slots_ms.Hud[0]` in perf.json before and after, and the Player.log line `[CM.HudMoves] health bars: moved
   N, left as they were M` printed when the match ends. Drop the commit if the Hud slot is not at least 0.01 ms lower over two
   runs each.
5. **Minimap marks: anchors and place written only when they changed (commit 25c509e6).** `Hud/GameHud.cs` PlaceOnMap goes
   through `GameHud.PlaceAt`, which writes a mark's anchors only when they differ (after the first frame they never do) and its
   place only when it moved; before, every mark (the hill, the two bases, the egg or Kaiju, you, every fighter dot) had three
   writes a frame. **Estimated saving:** about 70 fewer writes a frame with 32 fighters; about 0.02 to 0.05 ms a frame on the
   test laptop, 0.1 to 0.2 ms on a weak PC. Basis: inside the measured Hud slot (0.19 ms), the same write cost as above. When
   nothing on the map moves (fighters standing still), the map canvas also skips its re-batch; in a busy match some dot moves
   almost every frame, so count on the write saving only. **Why nobody can see it:** each mark ends the frame with exactly the
   same anchors and place as the three writes gave it, compared exactly. Nothing else reads the skipped writes.
   **How to measure on the older Air:** the same run; read `slots_ms.Hud[0]` and the line `[CM.HudMoves] map: placed N, left
   as they were M` at the match end (M should be more than half of N plus M; the two counts together are the writes made
   before). Drop if the Hud slot is not lower over two runs each. Both 4 and 5 show in the same slot: measure them one at a time
   (drop the other commit for the run) to tell them apart.

Bigger canvas savings exist in files kept for the integrator (Depth HUD, Mechanics HUD): see the first row of the table below.

## 4. For the integrator: changes that would show, not made

| Change | Saving (estimated) | What the owner would notice |
|---|---|---|
| Name tags in their own nested canvas. Today the tags are children of `_space` in the one "Depth HUD Canvas" (`Hud/Mechanics/DepthHud.cs:318`, tags made at about line 449 with `InteractUi.Centred(_space, ...)`) beside the objective line, the power panel and the prompts, and they move every frame (LateUpdate about line 951, then `ReprojectTags` about line 123 writes them a second time), so the whole canvas re-batches every frame. Proposal: before the tag loop make one stretch-anchored `RectTransform` "Tag Layer" under `_space` (anchorMin 0, anchorMax 1, offsets 0, not Place-style, so HudSafeSpace leaves it alone) with `AddComponent<Canvas>()` (no raycaster, overrideSorting false, as `GameHud.NestedCanvas`), and make the tags, bubbles and pops under it; in `ReprojectTags` and LateUpdate write `anchoredPosition` only when it changed. `HudZones.OverPanel(rt, _canvas)` still takes the root canvas | the largest single piece of cost 1 that can be split: perhaps 0.2 to 0.5 ms a frame on a weak PC (estimated from the 1.46 ms canvas total) | nothing expected: a nested canvas draws in the same place in the hierarchy; check tag order over panels once. Same pattern in `MechanicsHud.cs` (stun mark about line 650, chevrons about line 761 share "Mechanics HUD Canvas" with the kit panel) |
| End-screen render targets (Result Figure, Result Figure Shadows) created when the results open and released after | about 27 MB GPU memory during the match | nothing, if the first results frame does not hitch; end-screen lane |
| Low quality level `globalTextureMipmapLimit: 1` (half-size textures, as Very Low has) | about 40 to 50 MB texture memory | softer textures on close-ups (character screen, result figure); the gameplay camera already reads small mips |
| Read/Write off on imported models the runtime never reads | part of cost 12 | nothing, but WorldView reads kit meshes to combine them: needs a list of which are read, checked in Unity |
| Far fighters posed every fourth frame instead of third on Low (`QualityTable.cs:85`, last argument 3 to 4) | part of cost 4 | choppier far fighters |
| Outline hull off for far LOD1 fighters on Low | about 30 draws and 45,000 triangles at the hill | far fighters lose their ink line; the table says teams then stop reading. Not advised |

## 5. Measure first on the console (development build, vsync off, Low, 1600x900)

| What | Scene moment | Alarming |
|---|---|---|
| Main-thread ms and its split (PlayerUpdateCanvases, FinishFrameRendering, LateUpdate, ActorViews slot) | 16 v 16 at the hill with the grown Kaiju in view | main thread over 28 ms |
| Whether skinning runs on the GPU | same | any CPU skinning marker over 2 ms |
| GPU ms | the hill, and the hatch moment | over 25 ms |
| Set-pass and draw calls | the hill with 32 on screen | set-pass over 100, draws over 600 |
| Worst GC pause and collections a minute | a whole match | any pause over 10 ms |

Before and after for the three savings: the `UpdateVolumeFramework` marker per camera (expect it near zero on Low after),
mesh memory and the loading-screen build time of the world on Low (expect the "Shadow" meshes gone from the memory list).
