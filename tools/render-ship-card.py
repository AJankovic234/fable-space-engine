"""After npm run build (or the check 'Fable und Tests'):
blender --background artifacts/werft/eisvogel.blend --python tools/render-ship-card.py -- <ship|alle>
        [--ansicht karte|verfolger|beide] [--bilder <folder>] [--save-scene] [--vorschau]

Ships are the catalogue art names, wraith or kepler-bomber (with both mounted torpedoes).
'alle' selects every one of them, no name selects eisvogel. Renders a card from the hull mesh the game draws,
including its vertex normals. The camera direction and the positions of the lights come from the
opened scene; their strength, the surround and the exposure are set below (YARD_LIGHT). Large
hulls are scaled by their span into that light rig.

--ansicht    karte (default) renders the card into public/assets/ships, verfolger renders the
             angle of the game's chase camera into --bilder only, beide does both.
--bilder     copies <ship>.webp (the card as it was, kept once in artifacts/werft/vorher),
             <ship>-neu.webp and <ship>-verfolger.webp into the folder. With 'alle' and beide the
             three pictures become one panel <ship>-tafel.webp.
--save-scene replaces the scene's own model of each rendered hull by the game mesh and saves the
             .blend, so a later render from the scene cannot fall back to an outdated model.
--vorschau   renders into --bilder only; no project file changes. Excludes --save-scene.
"""
import colorsys
import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector

root = Path(__file__).resolve().parents[1]
cards = root / "public" / "assets" / "ships"
archive = root / "artifacts" / "werft" / "vorher"
SHIPS = ("kutter", "lastkahn", "sperber", "eisvogel", "sturmfalke", "sozialraupe", "khar-vulkath", "zhir-ikath", "mhor-ghalath", "skir-uzath", "nesh-arakath", "vrak-ghulath", "kepler-bomber", "wraith")
VIEWS = ("karte", "verfolger", "beide")
# The scene's AgX view transform washes out paint. Lit surfaces get this much extra saturation
# so the weathered hull colours read as they do in the game, without turning back into candy.
PAINT_SATURATION = 1.15
WIDTH, HEIGHT = 720, 400
# Surface classes of Materials.fs and the mesh layer that carries the vertex colours.
METAL, GLASS, RUBBER, CHITIN, PLASMA, TONE = 1, 2, 3, 4, 5, "tone"
XENO = ("khar", "zhir", "mhor", "skir", "nesh", "vrak")
# Emission per unit of glow in the mesh. The lights of the two alien fighters cover large areas
# and would bleach to white under AgX at the strength of the small lamps on the other hulls.
LAMP_GAIN, XENO_GAIN, PLASMA_GAIN = 4.0, 1.3, 1.25
# The light rig is set up for the 4.4 m starter hulls. Anything longer than LARGE_SPAN metres (the
# 25 m DAA hulls, the 9 m Khar-Vulkath) is shrunk so its span becomes LIGHT_SPAN, which puts every
# large hull alike into it. LIGHT_SPAN = 4.75 m equals the earlier fixed factor of 0.19 at 25 m.
LARGE_SPAN, LIGHT_SPAN = 8.0, 4.75
# Chase camera offsets of src/Engine/Rendering/Camera.fs in game coordinates (Y up, bow towards -Z). Like
# Camera.framePlayer, the two DAA classes and the two alien fighters have their own; every other
# hull uses standardChase.
STANDARD_CHASE = (0.0, 4.4, 14.0)
KHAR_CHASE = (0.0, 5.4, 18.0)
ZHIR_CHASE = (0.0, 4.0, 13.2)
MHOR_CHASE = (0.0, 11.0, 40.0)
SKIR_CHASE = (0.0, 4.9, 14.6)
NESH_CHASE = (0.0, 5.3, 16.8)
VRAK_CHASE = (0.0, 6.0, 17.4)
FRIGATE_CHASE = (0.0, 10.05, 35.5)
TRANSPORTER_CHASE = (0.0, 11.4, 42.5)

# The cards are lit like a dock at night, not like a showroom: a dark cold surround, one hard
# key, hardly any fill, a cool edge to cut the silhouette out of the panel and a sodium-vapour
# rim. All values are absolute, so re-running on a saved scene gives the same picture.
YARD_LIGHT = {
    "surround": ((0.20, 0.27, 0.36, 1.0), 0.10),
    "exposure": -0.55,
    "lights": {
        "Large warm key": (520.0, (1.0, 0.93, 0.84)),
        "Camera fill": (70.0, (0.73, 0.86, 1.0)),
        "Cool edge": (800.0, (0.62, 0.84, 1.0)),
        "Rim strip": (340.0, (1.0, 0.56, 0.22)),
    },
}


def fail(reason, remedy):
    sys.exit(f"render-ship-card: {reason}\nAusweg: {remedy}")


def options(args):
    """Read and check the command line before anything is written."""
    picked, view, images, save_scene, preview = [], "karte", None, False, False
    rest = iter(args)
    for arg in rest:
        if arg == "--save-scene":
            save_scene = True
        elif arg == "--vorschau":
            preview = True
        elif arg in ("--ansicht", "--bilder"):
            value = next(rest, None)
            if not value or value.startswith("--"):
                fail(f"{arg} braucht einen Wert.",
                     "--ansicht karte|verfolger|beide bzw. --bilder <Ordner> angeben.")
            if arg == "--ansicht":
                view = value
            else:
                images = Path(value).resolve()
        elif arg.startswith("--"):
            fail(f"Unbekannter Schalter {arg}.",
                 "Erlaubt sind --ansicht, --bilder, --save-scene und --vorschau.")
        else:
            picked.append(arg)

    unknown = [name for name in picked if name != "alle" and name not in SHIPS]
    if unknown:
        fail(f"Unbekanntes Schiff: {', '.join(unknown)}.",
             f"Erlaubte Namen: {', '.join(SHIPS)} oder alle.")
    if view not in VIEWS:
        fail(f"Unbekannte Ansicht {view}.", f"Erlaubt sind {', '.join(VIEWS)}.")
    if images is None and (preview or view != "karte"):
        fail("Verfolgeransicht und --vorschau brauchen einen Bilderordner.",
             "--bilder <Ordner> ergänzen.")
    if preview and save_scene:
        fail("--vorschau und --save-scene schließen sich aus.", "Einen der beiden Schalter weglassen.")
    if images is not None:
        if images.is_relative_to(root / "public") or images.is_relative_to(archive):
            fail("Der Bilderordner würde Werftkarten oder Vorher-Bilder überschreiben.",
                 "Einen Ordner außerhalb von public/ und artifacts/werft/vorher/ wählen.")
        if images.exists() and not images.is_dir():
            fail("--bilder zeigt auf eine Datei.", "Einen Ordner angeben.")

    names = list(SHIPS) if "alle" in picked else list(dict.fromkeys(picked)) or ["eisvogel"]
    panels = "alle" in picked and view == "beide"
    return names, view, images, save_scene, preview, panels


names, view, images, save_scene, preview, panels = options(
    sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

for module in ("Ships/Models/PlayerMeshes.js", "Ships/ShipCatalog.js", "Engine/Rendering/ProceduralMeshes.js", "Ships/Models/StealthWingMeshes.js", "Ships/Models/ZhirMesh.js", "Ships/Models/MhorMesh.js", "Ships/Models/SkirMesh.js", "Ships/Models/NeshMesh.js", "Ships/Models/VrakMesh.js"):
    if not (root / "build" / module).is_file():
        fail(f"build/{module} fehlt, der Spielcode ist noch nicht übersetzt.",
             "Zuerst den Prüfbefehl 'Fable und Tests' (npm test) laufen lassen.")

# Transfer the same triangles, colours and emissions that WebGL draws.
extract = """
import { PlayerMeshes_models as models, PlayerMeshes_seriesBare as seriesBare, PlayerMeshes_bomber as bomber, PlayerMeshes_torpedo as torpedo } from './build/Ships/Models/PlayerMeshes.js';
import { StealthWingMeshes_wraith as wraith } from './build/Ships/Models/StealthWingMeshes.js';
import { blade, bladeRest, bladeSlots } from './build/Ships/Models/ZhirMesh.js';
import { eye, eyeSlots } from './build/Ships/Models/MhorMesh.js';
import { barb, barbRest } from './build/Ships/Models/SkirMesh.js';
import { thorn, thornRest, net, netRest } from './build/Ships/Models/NeshMesh.js';
import { rostrum } from './build/Ships/Models/VrakMesh.js';
import { ShipCatalog_hulls as hulls, ShipCatalog_turretMounts as turretMounts } from './build/Ships/ShipCatalog.js';
import { ShipHardpoints_skirSting as sting, ShipHardpoints_neshThorns as thornSlots, ShipHardpoints_neshSilk as silk, ShipHardpoints_vrakJaw as jaw, ShipHardpoints_vrakDroop as droop, ShipHardpoints_vrakBeak as beak, ShipHardpoints_bomberRails as rails, ShipHardpoints_daaTurrets as mounts, ShipHardpoints_raupeTurrets as roof,
         ProceduralMeshes_autoTurret as turret, ProceduralMeshes_autoTurretBase as base } from './build/Engine/Rendering/ProceduralMeshes.js';
const pick = JSON.parse(process.argv[1]);
// The four series ships come without their baked light: Blender casts these shadows itself.
const byName = new Map(hulls.map((hull, i) => [hull.Art, seriesBare[i] ?? models[i]]));
byName.set('wraith', wraith);
const extract = mesh => [Array.from(mesh.Vertices), Array.from(mesh.Indices)];
function attach([vertices, indices], part, socket, yaw = 0, size = 1) {
    const start = vertices.length / 10;
    const mounted = part.Vertices.slice();
    const [sx, sy, sz] = typeof size === 'number' ? [size, size, size] : size;
    const c = Math.cos(yaw), s = Math.sin(yaw);
    for (let i = 0; i < mounted.length; i += 10) {
        for (const k of [i, i + 3]) {
            const x = mounted[k], z = mounted[k + 2];
            mounted[k] = c*x + s*z;
            mounted[k + 2] = -s*x + c*z;
        }
        mounted[i] = mounted[i] * sx + socket.X;
        mounted[i + 1] = mounted[i + 1] * sy + socket.Y;
        mounted[i + 2] = mounted[i + 2] * sz + socket.Z;
    }
    for (const value of mounted) vertices.push(value);
    for (const index of part.Indices) indices.push(start + index);
}
function card(name) {
    const hull = name === 'kepler-bomber' ? bomber : byName.get(name);
    if (!hull) throw new Error('Unknown ship card: ' + name);
    const result = extract(hull());
    if (name === 'kepler-bomber') {
        const payload = torpedo();
        for (const rail of rails) attach(result, payload, rail);
    } else if (name === 'sturmfalke' || name === 'sozialraupe') {
        const foot = base(), head = turret();
        const transport = name === 'sozialraupe';
        for (const mount of transport ? roof : mounts) {
            attach(result, foot, mount);
            const yaw = transport ? (mount.Z > 8 ? 2.91 : -0.21) : -Math.sign(mount.X) * (mount.Z < 0 ? 0.15 : 0.55);
            attach(result, head, mount, yaw);
        }
    }
    if (name === 'zhir-ikath') {
        // The game draws the six blades between the jaws as an own model.
        const sickle = blade();
        for (const slot of bladeSlots) attach(result, sickle, slot, 0, bladeRest);
    }
    if (name === 'mhor-ghalath') {
        // The four eye turrets are a model of their own because they turn.
        const ball = eye();
        for (const slot of eyeSlots) attach(result, ball, slot);
    }
    // The stinger leaves the tail, so it is a model of its own.
    if (name === 'skir-uzath') attach(result, barb(), sting, 0, barbRest);
    if (name === 'nesh-arakath') {
        // Thorns and nets leave the ship as well. At rest the net hangs between the front legs.
        const spine = thorn();
        for (const slot of thornSlots) attach(result, spine, { X: slot.X, Y: slot.Y, Z: slot.Z + 0.30 }, 0, thornRest);
        attach(result, net(), silk, 0, [netRest, netRest * 0.62, netRest]);
    }
    if (name === 'vrak-ghulath') {
        // The rostrum folds down from the head. The husks on the back only come with prey.
        // Stretch it along its own axis first (WeaponVisuals.sucker), then tilt it to rest.
        const beakMesh = rostrum(), tilted = beakMesh.Vertices.slice();
        const c = Math.cos(droop), s = Math.sin(droop), thick = 1.62;
        for (let i = 0; i < tilted.length; i += 10) {
            tilted[i] *= thick;
            for (const [k, sy, sz] of [[i, thick, beak], [i + 3, 1, 1]]) {
                const y = tilted[k + 1] * sy, z = tilted[k + 2] * sz;
                tilted[k + 1] = c*y - s*z;
                tilted[k + 2] = s*y + c*z;
            }
        }
        attach(result, { Vertices: tilted, Indices: beakMesh.Indices }, jaw);
    }
    return result;
}
function shipClass(name) {
    // Like Camera.framePlayer, go by catalogue index: only the two DAA classes have own mounts.
    if (name === 'khar-vulkath') return 'khar';
    if (name === 'zhir-ikath') return 'zhir';
    if (name === 'mhor-ghalath') return 'mhor';
    if (name === 'skir-uzath') return 'skir';
    if (name === 'nesh-arakath') return 'nesh';
    if (name === 'vrak-ghulath') return 'vrak';
    const own = turretMounts(hulls.findIndex(hull => hull.Art === name));
    return own === roof ? 'transporter' : own === mounts ? 'frigate' : 'standard';
}
console.log(JSON.stringify(pick.map(name => [...card(name), shipClass(name)])));
"""
try:
    meshes = json.loads(subprocess.check_output(
        ["node", "--input-type=module", "-e", extract, json.dumps(names)], cwd=root))
except (OSError, subprocess.CalledProcessError) as error:
    fail(f"Die Schiffsmodelle ließen sich nicht aus build/ lesen ({error}).",
         "Node installieren bzw. den Prüfbefehl 'Fable und Tests' erneut laufen lassen.")

scene = bpy.context.scene
scene.render.resolution_x = WIDTH
scene.render.resolution_y = HEIGHT
scene.render.resolution_percentage = 100
scene.render.film_transparent = True
scene.render.image_settings.file_format = "WEBP"
scene.render.image_settings.color_mode = "RGBA"
scene.render.image_settings.quality = 90
for item in scene.objects:
    if item.type == "MESH":
        item.hide_render = True
    elif item.type == "LIGHT" and item.name in YARD_LIGHT["lights"]:
        item.data.energy, item.data.color = YARD_LIGHT["lights"][item.name]
scene.view_settings.exposure = YARD_LIGHT["exposure"]
if scene.world and scene.world.use_nodes:
    for node in scene.world.node_tree.nodes:
        if node.type == "BACKGROUND":
            node.inputs[0].default_value, node.inputs[1].default_value = YARD_LIGHT["surround"]


def grown(surface):
    """Surfaces of the alien hulls, after the chitin and plasma branches in WebGLRenderer.fs.

    XenoLight bakes occlusion and the light of the veins into the vertices, so every corner has
    its own colour. All classes read it from the mesh instead of one material per colour; the
    alpha of the layer is the glow.
    """
    mat = bpy.data.materials.new(f"card-xeno-{surface}")
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    tone = nodes.new("ShaderNodeVertexColor")
    tone.layer_name = TONE

    def plug(socket, value):
        if isinstance(value, bpy.types.NodeSocket):
            links.new(value, socket)
        else:
            socket.default_value = value

    def mix(mode, factor, a, b):
        node = nodes.new("ShaderNodeMix")
        node.data_type, node.blend_type, node.clamp_result = "RGBA", mode, False
        for socket, value in ((node.inputs[0], factor), (node.inputs[6], a), (node.inputs[7], b)):
            plug(socket, value)
        return node.outputs[2]

    def madd(value, factor, offset):
        node = nodes.new("ShaderNodeMath")
        node.operation = "MULTIPLY_ADD"
        for socket, part in zip(node.inputs, (value, factor, offset)):
            plug(socket, part)
        return node.outputs[0]

    def finish(shader):
        """Add the baked glow of the neighbouring veins to a lit surface."""
        glow = nodes.new("ShaderNodeEmission")
        links.new(tone.outputs["Color"], glow.inputs["Color"])
        links.new(madd(tone.outputs["Alpha"], XENO_GAIN, 0.0), glow.inputs["Strength"])
        both = nodes.new("ShaderNodeAddShader")
        links.new(shader, both.inputs[0])
        links.new(glow.outputs[0], both.inputs[1])
        links.new(both.outputs[0], out.inputs["Surface"])
        return mat

    if surface == PLASMA:
        glow = nodes.new("ShaderNodeEmission")
        glow.inputs["Strength"].default_value = PLASMA_GAIN
        vivid = nodes.new("ShaderNodeHueSaturation")
        vivid.inputs["Saturation"].default_value = 1.45
        links.new(tone.outputs["Color"], vivid.inputs["Color"])
        links.new(vivid.outputs[0], glow.inputs["Color"])
        links.new(glow.outputs[0], out.inputs["Surface"])
        return mat

    if surface != CHITIN:
        body = nodes.new("ShaderNodeBsdfPrincipled")
        links.new(tone.outputs["Color"], body.inputs["Base Color"])
        body.inputs["Metallic"].default_value = {METAL: 0.90, GLASS: 0.15, RUBBER: 0.0}[surface]
        body.inputs["Roughness"].default_value = {METAL: 0.42, GLASS: 0.16, RUBBER: 0.83}[surface]
        return finish(body.outputs[0])

    # Growth clouds darken the base tone and thicken the film that turns the sheen.
    where = nodes.new("ShaderNodeTexCoord")
    cloud = nodes.new("ShaderNodeTexNoise")
    cloud.inputs["Scale"].default_value = 1.6
    cloud.inputs["Detail"].default_value = 3.0
    links.new(where.outputs["Object"], cloud.inputs["Vector"])
    shade = madd(cloud.outputs[0], 0.90, 0.40)
    grey = nodes.new("ShaderNodeCombineColor")
    for socket in grey.inputs[:3]:
        links.new(shade, socket)
    skin = mix("MULTIPLY", 1.0, tone.outputs["Color"], grey.outputs[0])
    # Growth lamellae run across the hull. They carry the relief, as in the game.
    lamella = nodes.new("ShaderNodeTexWave")
    lamella.wave_type, lamella.bands_direction, lamella.wave_profile = "BANDS", "Y", "SAW"
    lamella.inputs["Scale"].default_value = 3.4
    lamella.inputs["Distortion"].default_value = 5.0
    lamella.inputs["Detail Scale"].default_value = 0.4
    links.new(where.outputs["Object"], lamella.inputs["Vector"])
    relief = nodes.new("ShaderNodeBump")
    relief.inputs["Strength"].default_value = 0.16
    relief.inputs["Distance"].default_value = 0.02
    links.new(lamella.outputs["Fac"], relief.inputs["Height"])
    facing = nodes.new("ShaderNodeLayerWeight")
    facing.inputs["Blend"].default_value = 0.5
    # turnHue(): the film turns the hue by 1.9 * facing + 1.5 * cloud - 1.05 radians.
    lacquer = nodes.new("ShaderNodeHueSaturation")
    lacquer.inputs["Saturation"].default_value = 1.2
    turn = madd(facing.outputs["Facing"], -1.9 / 6.2832, madd(cloud.outputs[0], -1.5 / 6.2832, 0.5 + 1.05 / 6.2832))
    links.new(turn, lacquer.inputs["Hue"])
    links.new(tone.outputs["Color"], lacquer.inputs["Color"])
    body = nodes.new("ShaderNodeBsdfDiffuse")
    links.new(skin, body.inputs["Color"])
    links.new(relief.outputs[0], body.inputs["Normal"])
    gloss = nodes.new("ShaderNodeBsdfAnisotropic")
    gloss.inputs["Roughness"].default_value = 0.38
    links.new(lacquer.outputs[0], gloss.inputs["Color"])
    links.new(relief.outputs[0], gloss.inputs["Normal"])
    both = nodes.new("ShaderNodeAddShader")
    links.new(body.outputs[0], both.inputs[0])
    links.new(gloss.outputs[0], both.inputs[1])
    # The wet coat: a thin sharp reflection on the smooth skin.
    coat = nodes.new("ShaderNodeBsdfAnisotropic")
    coat.inputs["Roughness"].default_value = 0.12
    fresnel = nodes.new("ShaderNodeFresnel")
    fresnel.inputs["IOR"].default_value = 1.45
    wet = nodes.new("ShaderNodeMixShader")
    links.new(fresnel.outputs[0], wet.inputs[0])
    links.new(both.outputs[0], wet.inputs[1])
    links.new(coat.outputs[0], wet.inputs[2])
    return finish(wet.outputs[0])


def material(key, gain):
    if len(key) == 1:
        return grown(key[0])
    r, g, b, channel = key
    # PlayerMeshes packs metal, opaque canopy glass and rubber into the negative
    # part of the emissive channel (Materials.fs). Its fraction is still light.
    surface = int(-channel) if channel < 0 else 0
    glow = -channel - surface if channel < 0 else channel
    if surface == 0 and glow == 0:
        hue, saturation, value = colorsys.rgb_to_hsv(r, g, b)
        r, g, b = colorsys.hsv_to_rgb(hue, min(1.0, saturation * PAINT_SATURATION), value)
    mat = bpy.data.materials.new("card")
    mat.use_nodes = True
    shader = mat.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (r, g, b, 1.0)
    shader.inputs["Metallic"].default_value = (0.12, 0.90, 0.15, 0.0)[surface]
    shader.inputs["Roughness"].default_value = (0.54, 0.42, 0.16, 0.83)[surface]
    if surface == 2:
        shader.inputs["Coat Weight"].default_value = 0.50
    shader.inputs["Emission Color"].default_value = (r, g, b, 1.0)
    shader.inputs["Emission Strength"].default_value = glow * gain
    return mat


def blender_axes(x, y, z):
    """Game Y is up and the bow points to -Z."""
    return (x, -z, y)


def frame_hull(camera, points):
    """Fit the model silhouette with the same margin on every landscape card."""
    bpy.context.view_layer.update()
    view = camera.matrix_world.inverted()
    projected = [view @ Vector(p) for p in points]
    left, right = min(p.x for p in projected), max(p.x for p in projected)
    bottom, top = min(p.y for p in projected), max(p.y for p in projected)
    centre = Vector(((left + right) / 2, (bottom + top) / 2, 0))
    camera.location += camera.matrix_world.to_quaternion() @ centre
    aspect = scene.render.resolution_x / scene.render.resolution_y
    camera.data.ortho_scale = max(right - left, (top - bottom) * aspect) / 0.89


def render(camera_matrix, points, filepath):
    scene.camera.matrix_world = camera_matrix
    frame_hull(scene.camera, points)
    scene.render.filepath = filepath
    bpy.ops.render.render(write_still=True)


def chase_camera(ship_class):
    """The yard camera moved behind and above the ship, at the chase angle of the game."""
    chase = {"frigate": FRIGATE_CHASE, "transporter": TRANSPORTER_CHASE,
             "khar": KHAR_CHASE, "zhir": ZHIR_CHASE, "mhor": MHOR_CHASE, "skir": SKIR_CHASE, "nesh": NESH_CHASE,
             "vrak": VRAK_CHASE}.get(ship_class, STANDARD_CHASE)
    offset = Vector(blender_axes(*chase))
    location = offset.normalized() * yard_camera.translation.length
    return Matrix.LocRotScale(location, (-location).to_track_quat("-Z", "Y"), None)


def compose(sources, target):
    """Put the pictures side by side; a missing one leaves its place empty."""
    cells = []
    for source in sources:
        cell = np.zeros((HEIGHT, WIDTH, 4), dtype=np.float32)
        if source.exists():
            image = bpy.data.images.load(str(source))
            if tuple(image.size) != (WIDTH, HEIGHT):
                image.scale(WIDTH, HEIGHT)
            image.pixels.foreach_get(cell.ravel())
            bpy.data.images.remove(image)
        cells.append(cell)
    panel = bpy.data.images.new("panel", WIDTH * len(cells), HEIGHT, alpha=True)
    panel.pixels.foreach_set(np.concatenate(cells, axis=1).ravel())
    panel.filepath_raw = str(target)
    panel.file_format = "WEBP"
    panel.save()
    bpy.data.images.remove(panel)


def shoot(name, ship_class, points, folder):
    """Render the requested views of one hull and collect its pictures in folder."""
    card = cards / (name + ".webp")
    if view != "verfolger":
        before = card
        if folder:
            stored = archive / (name + ".webp")
            if not preview and not stored.exists() and card.exists():
                archive.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(card, stored)
            before = stored if stored.exists() else card
            if before.exists():
                shutil.copyfile(before, folder / (name + ".webp"))
        if preview:
            render(yard_camera, points, str(folder / (name + "-neu.webp")))
        else:
            render(yard_camera, points, bpy.path.relpath(str(card)))
            if folder:
                shutil.copyfile(card, folder / (name + "-neu.webp"))
    if view != "karte":
        # A saved scene must keep the card camera, or the next run would start from behind.
        kept, scale = scene.camera.matrix_world.copy(), scene.camera.data.ortho_scale
        render(chase_camera(ship_class), points, str(folder / (name + "-verfolger.webp")))
        scene.camera.matrix_world, scene.camera.data.ortho_scale = kept, scale


yard_camera = scene.camera.matrix_world.copy()
if images:
    images.mkdir(parents=True, exist_ok=True)
for name, (vertices, indices, ship_class) in zip(names, meshes):
    # Vertex layout: position, normal, colour, emissive.
    points = [blender_axes(*vertices[i:i + 3]) for i in range(0, len(vertices), 10)]
    normals = [blender_axes(*vertices[i + 3:i + 6]) for i in range(0, len(vertices), 10)]
    faces = [tuple(indices[i:i + 3]) for i in range(0, len(indices), 3)]
    data = bpy.data.meshes.new(name + "-card")
    data.from_pydata(points, [], faces)
    slots = {}
    for polygon in data.polygons:
        at = polygon.vertices[0] * 10
        channel = vertices[at + 9]
        key = ((min(int(-channel), PLASMA),) if channel <= -METAL and ship_class in XENO
               else tuple(round(value, 3) for value in vertices[at + 6:at + 10]))
        if key not in slots:
            slots[key] = len(slots)
            data.materials.append(material(key, XENO_GAIN if ship_class in XENO else LAMP_GAIN))
        polygon.material_index = slots[key]
    # Shade exactly like the game: its own vertex normals, flat or smooth as the mesh says.
    data.polygons.foreach_set("use_smooth", [True] * len(data.polygons))
    data.normals_split_custom_set([normals[loop.vertex_index] for loop in data.loops])
    if any(len(key) == 1 for key in slots):
        tones = data.color_attributes.new(TONE, "FLOAT_COLOR", "POINT")
        tones.data.foreach_set("color", [value for i in range(0, len(vertices), 10)
                                         for value in (*vertices[i + 6:i + 9], max(0.0, -vertices[i + 9]) % 1.0)])
    model = bpy.data.objects.new(name + "-card", data)
    scene.collection.objects.link(model)
    span = max(max(axis) - min(axis) for axis in zip(*points))
    if span > LARGE_SPAN:
        model.scale = (LIGHT_SPAN / span,) * 3
    bpy.context.view_layer.update()
    placed = [model.matrix_world @ Vector(p) for p in points]
    if panels:
        with tempfile.TemporaryDirectory(dir=images) as scratch:
            shoot(name, ship_class, placed, Path(scratch))
            compose([Path(scratch) / (name + suffix + ".webp") for suffix in ("", "-neu", "-verfolger")],
                    images / (name + "-tafel.webp"))
    else:
        shoot(name, ship_class, placed, images)
    model.hide_render = True

if save_scene:
    for name in names:
        old = bpy.data.objects.get(name)
        if old is not None:
            bpy.data.objects.remove(old, do_unlink=True)
        model = bpy.data.objects[name + "-card"]
        model.name = model.data.name = name
        model.hide_render = False
    # The .blend is public: never keep a path into the picture folder in it.
    scene.render.filepath = bpy.path.relpath(str(cards / (names[-1] + ".webp")))
    bpy.context.preferences.filepaths.save_version = 0  # no .blend1 backup next to the repo file
    bpy.ops.wm.save_mainfile()
