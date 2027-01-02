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

4. **Name tags, stun chip and damage chevrons on canvases of their own, written only on change, behind `-tagLayer` (OFF;
   branch demo/a1-tags-canvas).** Off, DepthHud, MechanicsHud and LowViewTags build and write exactly as the release does:
   no extra canvas is made, and every old write runs every frame. Before, the 20 name tags shared the depth HUD canvas with
   its panels and were written twice a frame (DepthHud TickTags, then the late pass), and the stun chip and the chevrons
   were written every frame on the mechanics HUD canvas, so those two canvases built their batches again every frame even
   in a still second (the belief). On, the tags sit on a nested canvas that fills the same space and stands where they
   stood, each place, turn, scale and alpha is written only when it changed (exact compare), and the panel test tries its
   places on an empty probe. Same picture: same order among the panels (the nested canvas keeps its place in the
   hierarchy; sorting, camera, scale and pixel snapping inherited), same scale at 1280x720, 1920x1080 and TV SIZE (the root
   canvas's scale factor), no masks above the tags, no raycaster needed (nothing here takes clicks).
   **The one measurement that decides it:** the SAME build, older laptop, release player, Low, two runs back to back:
   `-autoplay -autoplaySpeed 1 -quality Low -canvasCount -canvasStillAt 75` and the same line with `-tagLayer` added.
   Each `[CM.Canvas]` line names its mode. Read the ten STILL lines: off, "depth" and "mechanics" should show about one
   changed frame per frame; on, "depth" and "depth tags" near 0. Then the perf report's PlayerUpdateCanvases p50 over the
   match (and Canvas.BuildBatch where the player records it), and the NameTags slot. **Keep it off (and take it out) if
   PlayerUpdateCanvases p50 falls by less than 0.15 ms, or if the still "depth" count does not fall below half its frame
   count.** If it wins, `TagLayer.Default` becomes true.

## 4. For the integrator: changes that would show, not made

| Change | Saving (estimated) | What the owner would notice |
|---|---|---|
| Name tags in their own nested canvas | see item 4 of section 3 (made on its branch, merged only on the measured number) | nothing |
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
