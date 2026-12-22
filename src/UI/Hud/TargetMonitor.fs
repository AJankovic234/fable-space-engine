/// Taktischer Zielmonitor. Ein zweiter Blick auf dasselbe GPU-Modell wie im Gefecht.
[<RequireQualifiedAccess>]
module SpaceEngine.TargetMonitor

open Browser.Types
open Fable.Core
open SpaceEngine

type Bounds = { Center: Vec3; Half: Vec3 }

/// Einmal beim Laden messen. Auch asymmetrische Rümpfe bleiben beim Rollen im Bild.
let bounds (mesh: MeshData) =
    let data = mesh.Vertices
    let extent axis =
        let mutable lo, hi = infinity, -infinity
        let mutable i = axis
        while i < data.length do
            let n = float data.[i]
            lo <- min lo n
            hi <- max hi n
            i <- i + Layout.VertexFloats
        struct ((lo + hi) * 0.5, (hi - lo) * 0.5)
    let struct (x, dx) = extent 0
    let struct (y, dy) = extent 1
    let struct (z, dz) = extent 2
    { Center = Vec3(x,y,z); Half = Vec3(dx,dy,dz) }

let private vertex = """#version 300 es
layout(location=0) in vec3 position;
layout(location=1) in vec3 normal;
layout(location=2) in vec4 color;
uniform vec4 rotation;
uniform vec3 center, scale;
out vec3 n;
out vec4 paint;
vec3 rotate(vec3 v) {
    return v + 2.0 * cross(rotation.xyz, cross(rotation.xyz,v) + rotation.w*v);
}
void main() {
    gl_Position = vec4(rotate(position - center)*scale, 1.0);
    n = rotate(normal);
    paint = color;
}"""

let private fragment = """#version 300 es
precision highp float;
in vec3 n;
in vec4 paint;
uniform float damage;
out vec4 fragColor;
void main() {
    vec3 normal = normalize(n);
    float light = max(0.0, dot(normal, vec3(-0.43,0.72,0.54)));
    float edge = pow(1.0 - abs(normal.z), 2.0);
    vec3 tint = mix(vec3(0.35,0.83,1.0), vec3(1.0,0.38,0.15), damage);
    vec3 surface = sqrt(max(paint.rgb,vec3(0.0))) * (0.65 + light);
    vec3 scan = tint * (0.12 + light*0.42 + edge*0.46);
    fragColor = vec4(surface + scan + paint.rgb*max(0.0,paint.a), 1.0);
}"""

type Monitor =
    { Program: WebGLProgram
      Rotation: WebGLUniformLocation
      Center: WebGLUniformLocation
      Scale: WebGLUniformLocation
      Damage: WebGLUniformLocation
      Models: Bounds[] }

let create (renderer: Renderer) models =
    let gl = renderer.Gl
    let program = Renderer.linkProgram gl vertex fragment
    let uniform name = gl.getUniformLocation (program, name)
    { Program = program; Rotation = uniform "rotation"; Center = uniform "center"
      Scale = uniform "scale"; Damage = uniform "damage"; Models = models }

// Blick von schräg oben aus dem Bezugssystem der Wraith. Die Maus kann die
// Außenkamera frei drehen, ohne dabei den Zielmonitor ebenfalls zu drehen.
let private tilt = Quat.fromAxisAngle Vec3.unitX 0.72
let orientation pilot target = tilt * (Quat.conjugate pilot * target)

let fit (half: Vec3) rotation width height =
    let r, u, f = Quat.right rotation, Quat.up rotation, Quat.forward rotation
    let span x y z = abs x * half.X + abs y * half.Y + abs z * half.Z
    let scale = 0.91 * min (width / span r.X u.X f.X) (height / span r.Y u.Y f.Y)
    Vec3(scale / width, scale / height, -0.98 / Vec3.length half)

let private drawModel (renderer: Renderer) (monitor: Monitor) (batch: InstanceBatch) kind
                      (view: HudLayout.Rect) width height (rotation: Quat) damage =
    let gl = renderer.Gl
    let sx, sy = float renderer.Width / width, float renderer.Height / height
    let x,y = floor (view.X*sx), floor ((height-view.Y-view.H)*sy)
    let w,h = ceil (view.W*sx), ceil (view.H*sy)
    let model = monitor.Models.[kind]
    let c = model.Center
    let k = fit model.Half rotation view.W view.H
    // Nach dem Postprocessing nur das Instrument löschen. Die ViewProj-Matrix
    // und Instanzdaten der Welt bleiben für die Kontaktmarker unangetastet.
    gl.enable gl.SCISSOR_TEST
    gl.scissor (x,y,w,h)
    gl.viewport (x,y,w,h)
    gl.disable gl.BLEND
    gl.depthMask true
    renderer.BlendState <- 0
    gl.clearColor (0.018,0.075,0.11,1.0)
    gl.clear (gl.COLOR_BUFFER_BIT + gl.DEPTH_BUFFER_BIT)
    gl.useProgram monitor.Program
    gl.uniform4f (monitor.Rotation,rotation.X,rotation.Y,rotation.Z,rotation.W)
    gl.uniform3f (monitor.Center,c.X,c.Y,c.Z)
    gl.uniform3f (monitor.Scale,k.X,k.Y,k.Z)
    gl.uniform1f (monitor.Damage,damage)
    gl.bindVertexArray batch.Vao
    gl.drawElements (gl.TRIANGLES,float batch.Mesh.IndexCount,gl.UNSIGNED_SHORT,0.0)
    gl.bindVertexArray (unbox null)
    gl.useProgram renderer.Program
    gl.disable gl.SCISSOR_TEST
    gl.viewport (0.0,0.0,float renderer.Width,float renderer.Height)
    renderer.DrawCalls <- renderer.DrawCalls + 1

let bearing pilot offset =
    let d = Quat.rotateVec3 (Quat.conjugate pilot) offset
    if abs d.Y > max (abs d.X) (abs d.Z) then (if d.Y > 0.0 then "OBEN" else "UNTEN")
    elif abs d.X > abs d.Z then (if d.X > 0.0 then "RECHTS" else "LINKS")
    elif d.Z > 0.0 then "HECK"
    else "VORN"

let aspect rotation offset =
    let facing = Vec3.dot (Quat.forward rotation) (Vec3.normalize offset)
    if facing < -0.6 then "BUG" elif facing > 0.6 then "HECK" else "QUER"

let draw (ctx: CanvasRenderingContext2D) renderer monitor batch kind width height (box: HudLayout.Rect)
         pilot target offset integrity hit (objective: string) (attacker: string) =
    let x,y = box.X+12.0,box.Y
    let view = HudLayout.rect x (y+49.0) (box.W-22.0) 105.0
    let right = view.X+view.W
    let damage = max hit (max 0.0 (1.0 - integrity*1.6))
    drawModel renderer monitor batch kind view width height (orientation pilot target) damage
    let fill color = ctx.fillStyle <- U3.Case1 color
    ctx.save ()
    ctx.clearRect (view.X,view.Y,view.W,view.H)
    fill "rgba(98,198,225,0.09)"
    for i in 1 .. 7 do ctx.fillRect (x + float i * view.W / 8.0,view.Y,1.0,view.H)
    for i in 1 .. 3 do ctx.fillRect (x,view.Y + float i * view.H / 4.0,view.W,1.0)
    fill "#5593a6"
    for sx in [1.0; -1.0] do
        for sy in [1.0; -1.0] do
            let px = if sx > 0.0 then x else right
            let py = if sy > 0.0 then view.Y else view.Y+view.H
            ctx.fillRect (px,py,8.0*sx,sy)
            ctx.fillRect (px,py,sx,8.0*sy)
    ctx.textBaseline <- "middle"
    ctx.font <- "600 12px ui-monospace, Consolas, monospace"
    ctx.textAlign <- "left"
    fill "#98cddb"
    ctx.fillText (aspect target offset,x+6.0,view.Y+12.0)
    fill "#cedfea"
    ctx.fillText ("HÜLLE " + string (int (round (100.0*integrity))) + "%",x,y+168.0)
    ctx.textAlign <- "right"
    fill (if objective = "WRAITH" then "#ff9277" else "#c1d9e3")
    ctx.fillText ("ZIEL  " + objective,right,y+168.0,110.0)
    fill "#273846"
    ctx.fillRect (x,y+178.0,view.W,4.0)
    fill (if integrity > 0.35 then "#71d4e5" else "#ff895f")
    ctx.fillRect (x,y+178.0,view.W*integrity,4.0)
    ctx.textAlign <- "left"
    fill (if attacker = "" then "#839aa6" else "#ffbc82")
    ctx.fillText ("[B] ANGREIFER",x,y+199.0)
    ctx.textAlign <- "right"
    ctx.fillText ((if attacker = "" then "—" else attacker),right,y+199.0,98.0)
    ctx.restore ()
