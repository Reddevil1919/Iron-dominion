# Sprint 7.4A · Vehicle workshop

Scope is pre-production. Compare the [eight Abrams candidates](28-ABRAMS-REVIEW.md) before selecting any external model. The review variant uses only the project's original tank. It does not ship in the game.

## Reproduce from the repository root

Use Linux, Bash, Blender 4.3.2 with its Python and bundled glTF exporter, and [Godot 4.6.3 .NET with SDK 10.0.404](../08-SETUP.md). Set GODOT_BIN to the editor executable. No third-party add-on, Blender server, subscription or account is needed for the original fixture.

```bash
scripts/review-vehicle.sh --headless
# With a desktop or virtual display
scripts/review-vehicle.sh --render
```

Each run prints its own temporary directory. Open tank.blend for source inspection or studio/project.godot for import inspection. Only the GLB and review script are staged in the Godot project to prevent automatic import of the source blend and duplicate OBJ meshes. Copy any review evidence needed before deleting the temporary directory. Never commit the binaries.

The optional --desert-review branch runs after the usual [OBJ and atlas generation](25-ASSET-PRODUCTION-PIPELINE.md). It adds a sand finish, blue recognition marks, articulated weapon hierarchy, segmented tread shoes, side screens and rear basket rails. Static shoes test the silhouette. Gameplay still uses animated track belts. The GLB has material factors only. Its separate parts facilitate inspection and are too numerous to instance directly in a match. Batch rigid parts by pivot and material for an eventual runtime asset.

The test checks material names, dimensions, muzzle position, pivot parenting and a combined turret and gun deflection. It renders front and rear at 5.3 m vertical orthographic span, then tactical at 32 m, 1280 × 720, Compatibility, 4× MSAA. The studio uses a neutral ground plane and fixed sun. Use the [match harness](26-VISUAL-TRANSFORMATION.md) for real battlefield comparisons after an integration decision.

## Incoming models

First clear the license and provenance. Keep files outside the project. To inventory a trusted, self-contained GLB with embedded textures, run the following in a disposable workspace.

```bash
blender -b -t 2 --factory-startup --disable-autoexec --python-exit-code 1 \
  -P scripts/vehicle-review/inventory.py -- /path/to/approved.glb
```

Read the VEHICLE_INVENTORY JSON line. It counts imported mesh instances including repeats, base triangles, missing UV layers, material names, image dimensions, animations and SHA-256. External URI dependencies are rejected. This measures source content only. Check final draw calls and LOD separately. Normalize the rig to the existing mount conventions before staging a reviewed candidate in the studio.

## Tooling decision

Blender is present in the cloud image. The stock Godot 4.7.2 editor lacks C# support. The pinned .NET editor and SDK were installed in temporary storage using the repository checksums. Xvfb and Mesa llvmpipe enabled software captures. Repeat setup on a fresh machine.

No Blender connector was listed in the plugin directory. Blender MCP would require an additional live bridge and an interactive Blender process. The Python API and Godot CLI already support the batch operations here. No MCP server or third-party asset add-on was installed. BlenderKit, Fab and other catalogs still require individual rights checks. No paid service or AI reconstruction is used.

Repository skills live under `.agents/skills/`. Use asset-license-validation before acquisition, military-vehicle-modeling and pbr-material-authoring during creation, blender-asset-pipeline and godot-asset-integration for handoff, then visual-quality-review for inspection. These are local workflow instructions, discoverable by compatible agents when loading this checkout.

## Inspection record

Two exports of the review GLB matched byte for byte on this machine. The nine OBJ meshes and three SVGs also matched their default generation with the review switch off. Blender reimport and Godot each reported 323 mesh instances, 20,344 triangles and eight materials. Godot measured 3.684 × 2.949 × 6.358 m including the gun and aerial. The two preview belt meshes lack UV layers. There are no embedded textures or clips. The inventory check rejected a synthetic external image dependency.

The first sun setting clipped the turret roof. Lower direct illumination, neutral ground and a shorter shadow range restored visible separation.

* Front three-quarter view shows the separate track shoes and gun deflection. The wheels remain dark and flat.
* Rear view separates the basket rails, engine grille and hatch rims. The back plate still lacks weathering and maintenance details.
* At 32 m the blue roof strip and cannon remain legible. The side bars and fasteners lose definition. Prioritize silhouette and surface contrast for the next comparison.

This is an import and staging fixture. It does not demonstrate final art quality, movement, hardware frame rate or G1 acceptance.
