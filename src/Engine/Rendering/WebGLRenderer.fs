namespace SpaceEngine

// =====================================================================================
//  WebGLRenderer.fs  -  nativer WebGL2-Renderer ohne externe 3D-Bibliothek
//
//  Pipeline in einem Satz: ALLES wird instanziert gezeichnet. Ein InstanceBatch
//  verbindet ein Mesh mit einem Instanz-Buffer (Modellmatrix + Farbe pro Instanz)
//  und kostet genau einen Draw-Call - egal ob 1 Spielerschiff oder 2000 Partikel.
//
//  Vertex-Layout (pro Vertex, 10 Floats):  location 0 = Position, 1 = Normale,
//                                           location 2 = vec4 (RGB, Emissive 0..1;
//                                           negativ = Oberflaechenklasse, siehe Materials)
//  Instanz-Layout (pro Instanz, 20 Floats): location 3..6 = mat4 Modellmatrix,
//                                           location 7 = vec4 (RGB, Emissive 0..1)
//
//  Endfarbe = Vertexfarbe * Instanzfarbe; Emissive = Maximum beider Werte. So kann
//  ein Mesh eigene Farbzonen tragen (Cockpit, Triebwerksgluehen) und trotzdem pro
//  Instanz eingefaerbt werden.
//
//  Beleuchtung: physikalisch basiert (GGX, Smith, Schlick) mit Sonne, Himmelslicht
//  des Sektors (SkyLight) und bis zu 32 Point Lights, von denen Lights pro Frame die
//  wichtigsten waehlt (LightSelection). Emissive = 1 schaltet die Beleuchtung fuer
//  die Instanz ab (Laser, Sterne, Partikel).
//
//  Der Frame-Pfad (beginFrame / InstanceBatch.push* / draw) allokiert nichts:
//  alle Puffer und Uniform-Arrays werden beim Setup angelegt.
// =====================================================================================

open Fable.Core
open Browser.Types
open Browser.Dom

// -------------------------------------------------------------------------------------
//  WebGL2-Bindings. Fable.Browser.WebGL (1.3.0) deckt nur WebGL1 ab; die WebGL2-
//  Erweiterungen, die die Engine braucht (VAOs, Instancing), werden hier ergaenzt.
// -------------------------------------------------------------------------------------

/// Opaques Handle eines Vertex Array Objects.
type WebGLVertexArrayObject =
    interface
    end

type WebGL2RenderingContext =
    inherit WebGLRenderingContext
    abstract createVertexArray: unit -> WebGLVertexArrayObject
    abstract bindVertexArray: vertexArray: WebGLVertexArrayObject -> unit
    abstract deleteVertexArray: vertexArray: WebGLVertexArrayObject -> unit
    abstract vertexAttribDivisor: index: float * divisor: float -> unit
    abstract drawArraysInstanced: mode: float * first: float * count: float * instanceCount: float -> unit

    abstract drawElementsInstanced:
        mode: float * count: float * ``type``: float * offset: float * instanceCount: float -> unit

    /// WebGL2-Ueberladung von bufferSubData: laedt nur `length` Elemente ab `srcOffset`
    /// hoch, ohne dass dafuer eine subarray()-View allokiert werden muss.
    [<Emit("$0.bufferSubData($1, $2, $3, $4, $5)")>]
    abstract bufferSubDataRange:
        target: float * dstByteOffset: float * srcData: JS.Float32Array * srcOffset: float * length: float -> unit

    [<Emit("$0.texImage2D($0.TEXTURE_2D, 0, $0.RGBA, $1, $2, 0, $0.RGBA, $0.UNSIGNED_BYTE, null)")>]
    abstract allocRgbaTexture: width: int * height: int -> unit

    [<Emit("$0.texImage2D($0.TEXTURE_2D, 0, $0.RGBA16F, $1, $2, 0, $0.RGBA, $0.HALF_FLOAT, null)")>]
    abstract allocHalfFloatTexture: width: int * height: int -> unit

    [<Emit("$0.renderbufferStorage($0.RENDERBUFFER, $0.DEPTH_COMPONENT24, $1, $2)")>]
    abstract allocDepth24: width: int * height: int -> unit

    [<Emit("$0.renderbufferStorageMultisample($0.RENDERBUFFER, $1, $2 ? $0.RGBA16F : $0.RGBA8, $3, $4)")>]
    abstract allocMsaaColor: samples: int * hdr: bool * width: int * height: int -> unit

    [<Emit("$0.renderbufferStorageMultisample($0.RENDERBUFFER, $1, $0.DEPTH_COMPONENT24, $2, $3)")>]
    abstract allocMsaaDepth: samples: int * width: int * height: int -> unit

    [<Emit("$0.getParameter($0.MAX_SAMPLES)")>]
    abstract maxSamples: unit -> int

    /// Tiefentextur mit Hardware-Vergleich (sampler2DShadow) und linearem Filter (PCF).
    [<Emit("($0.texImage2D($0.TEXTURE_2D, 0, $0.DEPTH_COMPONENT24, $1, $1, 0, $0.DEPTH_COMPONENT, $0.UNSIGNED_INT, null), $0.texParameteri($0.TEXTURE_2D, $0.TEXTURE_COMPARE_MODE, $0.COMPARE_REF_TO_TEXTURE), $0.texParameteri($0.TEXTURE_2D, $0.TEXTURE_COMPARE_FUNC, $0.LEQUAL))")>]
    abstract allocShadowTexture: size: int -> unit

    /// Framebuffer ohne Farbanhang (nur Tiefe).
    [<Emit("($0.drawBuffers([$0.NONE]), $0.readBuffer($0.NONE))")>]
    abstract depthOnlyTarget: unit -> unit

    [<Emit("($0.enable($0.POLYGON_OFFSET_FILL), $0.polygonOffset($1, $2))")>]
    abstract enableDepthBias: factor: float * units: float -> unit

    [<Emit("$0.disable($0.POLYGON_OFFSET_FILL)")>]
    abstract disableDepthBias: unit -> unit

    /// Loest das Multisample-Ziel `source` in das einfach abgetastete Ziel `target` auf.
    [<Emit("($0.bindFramebuffer($0.READ_FRAMEBUFFER, $1), $0.bindFramebuffer($0.DRAW_FRAMEBUFFER, $2), $0.blitFramebuffer(0, 0, $3, $4, 0, 0, $3, $4, $0.COLOR_BUFFER_BIT, $0.NEAREST))")>]
    abstract resolveColor: source: WebGLFramebuffer * target: WebGLFramebuffer * width: int * height: int -> unit

// -------------------------------------------------------------------------------------
//  Datentypen
// -------------------------------------------------------------------------------------

/// Feste Groessen der Vertex- und Instanzformate.
module Layout =
    /// Floats pro Vertex: Position (3) + Normale (3) + Farbe/Emissive (4).
    [<Literal>]
    let VertexFloats = 10

    /// Offset der Farbe innerhalb eines Vertex.
    [<Literal>]
    let VertexColorOffset = 6

    /// Floats pro Instanz: Modellmatrix (16) + Farbe/Emissive (4).
    [<Literal>]
    let InstanceFloats = 20

    /// Offset der Farbe innerhalb einer Instanz.
    [<Literal>]
    let InstanceColorOffset = 16

    /// Obergrenze der gleichzeitig aktiven Point Lights (muss zum Shader passen).
    /// Wie viele davon ein Frame nutzt, bestimmt Lights.setBudget.
    [<Literal>]
    let MaxPointLights = 32

    /// Anzahl der Bloom-Eingänge des Composite-Shaders.
    [<Literal>]
    let MaxBloomLevels = 3

    /// Halbe Kantenlaenge des beschatteten Wuerfels um den Spieler im freien Flug (Meter).
    /// Nahe grosser Bauwerke waehlt der Aufrufer einen groesseren Wert.
    [<Literal>]
    let ShadowRadius = 80.0

    /// Halbe Tiefe der Schattenkarte entlang der Sonnenrichtung (Meter).
    [<Literal>]
    let ShadowDepth = 300.0

    /// Textureinheit der Schattenkarte; 0..3 gehoeren dem Post-Processing.
    [<Literal>]
    let ShadowUnit = 4

/// Geometrie auf der CPU-Seite: verschachtelte Vertices [px py pz nx ny nz r g b e]
/// und 16-Bit-Indizes (max. 65 536 Vertices pro Mesh - reicht fuer Low-Poly).
type MeshData =
    { Vertices: JS.Float32Array
      Indices: JS.Uint16Array }

/// Geometrie auf der GPU.
type Mesh =
    { VertexBuffer: WebGLBuffer
      IndexBuffer: WebGLBuffer
      IndexCount: int }

/// Wie ein Batch mit dem Framebuffer verrechnet wird.
type BlendMode =
    /// Deckend, schreibt in den Tiefenpuffer.
    | Opaque
    /// Additiv (Leuchten: Laser, Partikel, Sterne), schreibt nicht in den Tiefenpuffer.
    | Additive
    /// Halbtransparent (vorbereitet fuer Schildblasen, Trails, Hologramme), schreibt nicht in den Tiefenpuffer.
    | Alpha

/// Ein Mesh plus Instanz-Buffer = ein Draw-Call.
/// Pro Frame: clear -> push* -> Renderer.draw.
type InstanceBatch =
    { Mesh: Mesh
      Vao: WebGLVertexArrayObject
      InstanceBuffer: WebGLBuffer
      /// CPU-Spiegel des Instanz-Buffers (Capacity * Layout.InstanceFloats).
      Data: JS.Float32Array
      Capacity: int
      Blend: BlendMode
      /// Anzahl der in diesem Frame geschriebenen Instanzen.
      mutable Count: int
      /// true, sobald sich Instanzdaten geaendert haben. Statische Batches (Sterne)
      /// werden so nur ein einziges Mal zur GPU hochgeladen.
      mutable NeedsUpload: bool
      /// true = Positionen sind relativ zur Kamera (Himmel): der Batch wird ohne
      /// Kamera-Translation gezeichnet und wirkt dadurch unendlich weit entfernt.
      mutable CameraRelative: bool
      /// Glanzexponent (groesser = kleineres, schaerferes Glanzlicht); der Shader macht daraus die GGX-Rauheit.
      mutable Shininess: float
      /// Staerke des Glanzlichts (0 = matt).
      mutable Specular: float
      /// -(4 + Tafelmaß) = Tarnhaut der Geheimflotte (StealthSkin), -4 = Werftblech der Serienschiffe, -2.25 = altes Dockblech, -2 = Anlagenplatten, -1 = transparente Kuppel, 0 = Standard, 1 = Gestein, 2 = Eis, 3 = Meteoreisen, 4 = Hangarfels.
      mutable Material: float }

/// Lichtzustand der Szene; wird in beginFrame als Uniforms hochgeladen.
type Lights =
    { /// Normalisierte Richtung ZUR Sonne (Weltkoordinaten).
      SunDirection: JS.Float32Array
      SunColor: JS.Float32Array
      /// Flacher Sektorwert: Nebelfarbe und Grundpegel des Himmelslichts.
      Ambient: JS.Float32Array
      /// Himmelslicht als L1-Kugelflaechenfunktion (Irradianz in Shader-Einheiten):
      /// 4 x RGB = Konstante, dann die Anteile entlang x, y und z.
      SkySh: JS.Float32Array
      /// Pro Licht: xyz = Position, w = Reichweite. Die in beginFrame gewaehlten Lichter.
      PointPosRange: JS.Float32Array
      /// Pro Licht: rgb = Farbe * Intensitaet, w ungenutzt.
      PointColor: JS.Float32Array
      mutable PointCount: int
      /// Kandidaten dieses Frames (LightSelection.Capacity), gleiches Layout wie oben.
      CandidatePosRange: JS.Float32Array
      CandidateColor: JS.Float32Array
      mutable CandidateCount: int
      /// Hoechstzahl aktiver Lichter pro Frame (1 .. Layout.MaxPointLights).
      mutable Budget: int
      /// Scratch der Auswahl.
      Scores: float[]
      Order: int[] }

/// Offscreen-Renderziel (4x MSAA, aufgeloest in SceneTex) + dreistufige Bloom-Kette
/// (1/4, 1/8, 1/16 der Aufloesung, je ein Ping-Pong-Paar; keine Frame-Allokationen).
type PostProcess =
    { Vao: WebGLVertexArrayObject
      SceneFbo: WebGLFramebuffer
      SceneTex: WebGLTexture
      SceneDepth: WebGLRenderbuffer
      /// Multisample-Ziel, in das die Szene gezeichnet wird, solange Msaa = true.
      mutable MsaaFbo: WebGLFramebuffer
      mutable MsaaColor: WebGLRenderbuffer
      mutable MsaaDepth: WebGLRenderbuffer
      MsaaSamples: int
      mutable Msaa: bool
      mutable MsaaAllowed: bool
      mutable BloomLevels: int
      BlackTex: WebGLTexture
      mutable NeedsResize: bool
      BloomFboA: WebGLFramebuffer[]
      BloomTexA: WebGLTexture[]
      BloomFboB: WebGLFramebuffer[]
      BloomTexB: WebGLTexture[]
      BrightProg: WebGLProgram
      UBrightScene: WebGLUniformLocation
      UBrightHdr: WebGLUniformLocation
      BlurProg: WebGLProgram
      UBlurTex: WebGLUniformLocation
      UBlurDir: WebGLUniformLocation
      CompositeProg: WebGLProgram
      UCompScene: WebGLUniformLocation
      UCompBloom: WebGLUniformLocation[]
      UCompBoost: WebGLUniformLocation
      UCompHit: WebGLUniformLocation
      UCompWeapon: WebGLUniformLocation
      Weapon: JS.Float32Array
      UCompHdr: WebGLUniformLocation
      SupportsHdr: bool
      mutable Hdr: bool
      mutable BoostEffect: float
      mutable HitEffect: float
      BloomW: int[]
      BloomH: int[]
      mutable Ready: bool }

type Renderer =
    { Canvas: HTMLCanvasElement
      Gl: WebGL2RenderingContext
      Program: WebGLProgram
      UViewProj: WebGLUniformLocation
      UCameraPos: WebGLUniformLocation
      UVeil: WebGLUniformLocation
      mutable VeilDensity: float
      UHaze: WebGLUniformLocation
      /// Distanznebel: Beginn und volle Stärke in Metern (je Sektor, siehe Universe.haze).
      mutable HazeNear: float
      mutable HazeFar: float
      USunDir: WebGLUniformLocation
      USunColor: WebGLUniformLocation
      UAmbient: WebGLUniformLocation
      UPointCount: WebGLUniformLocation
      UPointPosRange: WebGLUniformLocation
      UPointColor: WebGLUniformLocation
      UShininess: WebGLUniformLocation
      USpecular: WebGLUniformLocation
      UMaterial: WebGLUniformLocation
      USweep: WebGLUniformLocation
      UTime: WebGLUniformLocation
      USkySh: WebGLUniformLocation
      UHdr: WebGLUniformLocation
      // --- Sonnenschatten: eine orthografische Tiefenkarte um den Spieler ---
      UShadowMatrix: WebGLUniformLocation
      UShadowStrength: WebGLUniformLocation
      UShadowOffset: WebGLUniformLocation
      ShadowProgram: WebGLProgram
      UShadowLight: WebGLUniformLocation
      ShadowFbo: WebGLFramebuffer
      ShadowTex: WebGLTexture
      /// Welt -> Clipraum der Sonne; dieselbe Matrix zeichnet und liest die Karte.
      ShadowMatrix: Mat4
      /// false, wenn die Tiefenkarte nicht angelegt werden konnte.
      mutable ShadowSupported: bool
      mutable ShadowSize: int
      mutable ShadowsOn: bool
      Lights: Lights
      /// Scratch: Projektion * View des aktuellen Frames (auch vom HUD nutzbar).
      ViewProj: Mat4
      /// Scratch: View-Matrix ohne Translation und die zugehoerige Projektion * View
      /// fuer kamerarelative Batches.
      SkyView: Mat4
      SkyViewProj: Mat4
      /// Scratch: Kameraposition als Uniform-Quelle.
      CameraPos: JS.Float32Array
      /// Hintergrundfarbe (RGB).
      ClearColor: JS.Float32Array
      /// Groesse des Drawing Buffers in physischen Pixeln.
      mutable Width: int
      mutable Height: int
      /// Verhaeltnis physische Pixel / CSS-Pixel des aktuellen Frames.
      mutable PixelRatio: float
      mutable RenderScale: float
      mutable DprLimit: float
      MaxTargetSize: float
      /// Aktiver Blend-Zustand: 0 = Opaque, 1 = Additive (vermeidet redundante GL-Calls).
      mutable BlendState: int
      /// Aktive uViewProj-Matrix: 0 = Welt, 1 = kamerarelativ.
      mutable ViewProjState: int
      /// Statistik des aktuellen Frames.
      mutable DrawCalls: int
      mutable InstancesDrawn: int
      Post: PostProcess }

// -------------------------------------------------------------------------------------
//  Shader (GLSL ES 3.00)
// -------------------------------------------------------------------------------------

module Shaders =

    // Shared by the final composite and the compatibility path which draws
    // directly in display space. HDR geometry and additive effects stay linear.
    let displayTransform = """
vec3 displayColor(vec3 radiance) {
    vec3 x = max(radiance, vec3(0.0));
    vec3 a = x * (x + 0.0245786) - 0.000090537;
    vec3 b = x * (0.983729 * x + 0.4329510) + 0.238081;
    return pow(clamp(a / b, 0.0, 1.0), vec3(1.0 / 2.2));
}
"""

    let vertex =
        """#version 300 es
precision highp float;

layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec4 aColor;   // rgb = Vertexfarbe, a = Emissive
layout(location = 3) in mat4 iModel;   // belegt location 3..6
layout(location = 7) in vec4 iColor;   // rgb = Instanzfarbe, a = Emissive

uniform mat4 uViewProj;

out vec3 vWorldPos;
out vec3 vNormal;
out vec4 vColor;
out vec3 vLocalPos;
flat out float vScale;
flat out float vSurface;   // Materials: 0 Lack, 1 Metall, 2 Glas, 3 Gummi, 4 Chitin, 5 Plasma

void main() {
    vec4 world = iModel * vec4(aPosition, 1.0);
    vWorldPos = world.xyz;
    vLocalPos = aPosition;

    // Normalenmatrix fuer M = R * S (auch nicht-uniforme Skalierung):
    // (M^-1)^T = R * S^-1 = M * S^-2. Die quadrierten Skalierungen sind die
    // quadrierten Spaltenlaengen von M - das spart ein inverse() pro Vertex.
    mat3 m = mat3(iModel);
    vec3 scaleSq = vec3(dot(m[0], m[0]), dot(m[1], m[1]), dot(m[2], m[2]));
    vNormal = m * (aNormal / scaleSq);
    vScale = sqrt(scaleSq.x);

    // Negativer Emissive-Kanal = -(Oberflaechenklasse + Eigenleuchten), siehe Materials.encode.
    float channel = aColor.a;
    vSurface = channel < 0.0 ? floor(-channel) : 0.0;
    float glow = channel < 0.0 ? -channel - vSurface : channel;
    vColor = vec4(aColor.rgb * iColor.rgb, max(glow, iColor.a));
    gl_Position = uViewProj * world;
}
"""

    let fragment =
        """#version 300 es
precision highp float;

#define MAX_POINT_LIGHTS 32
#define PI 3.14159265

in vec3 vWorldPos;
in vec3 vNormal;
in vec4 vColor;
in vec3 vLocalPos;
flat in float vScale;
flat in float vSurface;

uniform vec3 uCameraPos;
uniform float uVeil;
uniform vec2 uHaze;
uniform vec3 uSunDir;      // normalisiert, zeigt ZUR Sonne
uniform vec3 uSunColor;
uniform vec3 uAmbient;
uniform int uPointCount;
uniform vec4 uPointPosRange[MAX_POINT_LIGHTS]; // xyz = Position, w = Reichweite
uniform vec4 uPointColor[MAX_POINT_LIGHTS];    // rgb = Farbe * Intensitaet
uniform float uShininess;
uniform float uSpecular;
uniform float uMaterial;
uniform vec2 uSweep;       // lokale Z-Front, Saumbreite (0 = ausgeschaltet)
uniform float uTime;       // Sekunden, für fließendes Plasma und das Tarnfeld
uniform vec3 uSkySh[4];   // Himmelslicht (L1): Konstante, Anteile entlang x, y, z

uniform bool uHdr;
uniform mat4 uShadowMatrix;
uniform highp sampler2DShadow uShadowMap;
uniform float uShadowStrength;
uniform float uShadowOffset;   // Versatz entlang der Normale in Metern (waechst mit der Texelgroesse)

out vec4 outColor;

        """ + displayTransform + """
// Anteil des Sonnenlichts, der den Punkt erreicht (1 = frei, 0 = im Schatten).
// Vier Hardware-PCF-Abgriffe im gedrehten Raster ergeben eine weiche Kante. Zum
// Rand der Karte hin blendet der Schatten aus, damit keine Kante durchs Bild laeuft.
float sunVisibility(vec3 n) {
    if (uShadowStrength <= 0.0) return 1.0;
    vec3 s = (uShadowMatrix * vec4(vWorldPos + n * uShadowOffset, 1.0)).xyz * 0.5 + 0.5;
    vec2 border = min(s.xy, 1.0 - s.xy);
    float inside = smoothstep(0.0, 0.06, min(border.x, border.y)) * step(0.0, s.z) * step(s.z, 1.0);
    if (inside <= 0.0) return 1.0;
    float texel = 1.0 / 2048.0;
    float slope = max(dot(n, uSunDir), 0.0);
    // Bei Nahaufnahmen einer Person schrumpft der Tiefenabstand mit, sonst wirft kein Arm einen Schatten.
    float ref = s.z - mix(0.00075, 0.00022, slope) * min(1.0, uShadowOffset * 10.0);
    float lit = texture(uShadowMap, vec3(s.xy + texel * vec2(-0.75, -0.25), ref))
              + texture(uShadowMap, vec3(s.xy + texel * vec2( 0.25, -0.75), ref))
              + texture(uShadowMap, vec3(s.xy + texel * vec2( 0.75,  0.25), ref))
              + texture(uShadowMap, vec3(s.xy + texel * vec2(-0.25,  0.75), ref));
    return mix(1.0, lit * 0.25, inside * uShadowStrength);
}
float hash31(vec3 p) {
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}
float grain(vec3 p) {
    vec3 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash31(i), hash31(i + vec3(1,0,0)), f.x),
                   mix(hash31(i + vec3(0,1,0)), hash31(i + vec3(1,1,0)), f.x), f.y),
               mix(mix(hash31(i + vec3(0,0,1)), hash31(i + vec3(1,0,1)), f.x),
                   mix(hash31(i + vec3(0,1,1)), hash31(i + vec3(1,1,1)), f.x), f.y), f.z);
}
// Himmelslicht aus der L1-Naeherung des Sektorhimmels (SkyLight): diffuse Irradianz ...
vec3 skyIrradiance(vec3 n) {
    return max(uSkySh[0] + uSkySh[1] * n.x + uSkySh[2] * n.y + uSkySh[3] * n.z, uSkySh[0] * 0.2);
}
// ... und gespiegelte Strahldichte: Der Verlauf ist dort 1,5-mal staerker als in der
// Irradianz, raue Flaechen sehen nur den geglaetteten Verlauf.
vec3 skyRadiance(vec3 r, float rough) {
    vec3 grad = uSkySh[1] * r.x + uSkySh[2] * r.y + uSkySh[3] * r.z;
    return max(uSkySh[0] + grad * mix(1.5, 1.0, rough), uSkySh[0] * 0.15);
}
// Umgebungs-BRDF (Karis' analytische Naeherung des Split-Sum-Integrals): Faktor und Versatz fuer F0.
vec2 envBrdf(float rough, float NdotV) {
    const vec4 c0 = vec4(-1.0, -0.0275, -0.572, 0.022);
    const vec4 c1 = vec4(1.0, 0.0425, 1.04, -0.04);
    vec4 r = rough * c0 + c1;
    float a004 = min(r.x * r.x, exp2(-9.28 * NdotV)) * r.x + r.y;
    return vec2(-1.04, 1.04) * a004 + r.zw;
}
// Ein Licht: GGX-Verteilung, hoehenkorrelierter Smith-Term, Schlick-Fresnel. `irradiance`
// in Shader-Einheiten wie bisher (Lambert = Albedo * E * NdotL); was das Fresnel spiegelt,
// fehlt dem Diffusanteil.
void shade(vec3 L, vec3 irradiance, vec3 N, vec3 V, float NdotV, float a2, vec3 f0, inout vec3 diff, inout vec3 spec) {
    float NdotL = dot(N, L);
    if (NdotL <= 0.0) return;
    vec3 H = normalize(L + V);
    float NdotH = max(dot(N, H), 0.0);
    float d = NdotH * NdotH * (a2 - 1.0) + 1.0;
    float D = a2 / (PI * d * d);
    float gv = NdotL * sqrt(NdotV * NdotV * (1.0 - a2) + a2);
    float gl = NdotV * sqrt(NdotL * NdotL * (1.0 - a2) + a2);
    // Im Streiflicht waechst der Term stark an; ebene Facetten brennen sonst ganz aus.
    float vis = min(0.5 / max(gv + gl, 1e-5), 0.6);
    vec3 F = f0 + (1.0 - f0) * pow(1.0 - max(dot(V, H), 0.0), 5.0);
    vec3 E = irradiance * NdotL;
    diff += E * (1.0 - F);
    spec += E * F * (PI * D * vis);
}

// Zweifacher Herzschlag, der vom Kopf nach achtern durch den Leib läuft.
float heartbeat(float z) {
    float t = fract(uTime * 0.62 - z * 0.055);
    vec2 d = (vec2(t) - vec2(0.12, 0.30)) * vec2(15.0, 12.0);
    return exp(-d.x * d.x) + 0.6 * exp(-d.y * d.y);
}
// Dreht den Farbton um die Grauachse, von Kupfer über Purpur nach Blau und Grün.
vec3 turnHue(vec3 c, float angle) {
    float s = sin(angle), k = cos(angle);
    return max(c * k + vec3(c.y - c.z, c.z - c.x, c.x - c.y) * (s * 0.57735) + dot(c, vec3(0.33333)) * (1.0 - k), 0.0);
}

void main() {
    vec3 albedo = vColor.rgb;
    // Ein wandernder Schnitt durch die echte Oberfläche. Auch Leuchten und
    // Tiefenwerte bleiben hinter der Front vollständig ausgeblendet.
    vec3 seam = vec3(0.0);
    if (uSweep.y > 0.0) {
        float depth = (uSweep.x - vLocalPos.z) / uSweep.y - 0.32 * grain(vLocalPos * 2.4);
        if (depth < 0.0) discard;
        float core = 1.0 - smoothstep(0.04, 0.18, depth);
        float halo = 1.0 - smoothstep(0.0, 0.68, depth);
        seam = vec3(0.65, 2.4, 2.9) * core + vec3(0.02, 0.6, 1.1) * halo;
    }
    // Additive effects stay linear in brightness and avoid all surface work.
    if (vColor.a > 0.999) {
        vec3 emission = max(albedo, 0.0) * vColor.a + seam;
        outColor = vec4(uHdr ? emission : displayColor(emission), 1.0);
        return;
    }
    vec3 N = normalize(vNormal);
    vec3 faceN = N;
    vec3 V = normalize(uCameraPos - vWorldPos);
    // Plasmaadern: Der Strom läuft nach achtern, feine Entladungen zucken durch den Kanal.
    // Der Rand ist satt gefärbt, der zugewandte Kern fast weiß: So wirkt der Schlauch gefüllt.
    if (vSurface > 4.5 && uMaterial <= 0.5) {
        float near = 1.0 - smoothstep(0.03, 0.16, length(fwidth(vLocalPos)));
        float run = grain(vec3(vLocalPos.xy * 4.2, vLocalPos.z * 3.1 - uTime * 2.3));
        float bolt = 1.0 - abs(2.0 * grain(vec3(vLocalPos.xy * 7.5 + uTime * 0.6, vLocalPos.z * 6.0 - uTime * 3.7)) - 1.0);
        float arc = pow(bolt, 9.0) * near * vColor.a;
        float peak = max(max(albedo.r, albedo.g), max(albedo.b, 0.001));
        vec3 deep = pow(max(albedo, 0.0) / peak, vec3(1.75)) * peak;
        float face = max(dot(N, V), 0.0);
        float core = face * face * mix(1.0, smoothstep(0.30, 0.78, run), 0.75 * near);
        vec3 spark = mix(vec3(1.5, 0.62, 0.30), vec3(1.7, 1.25, 0.70), smoothstep(-0.2, 0.5, albedo.r - albedo.b));
        vec3 emission = deep * (0.42 + 0.38 * face) + (deep * 0.95 + 0.20 * peak * peak) * core;
        emission = emission * (0.86 + 0.34 * heartbeat(vLocalPos.z)) + spark * arc;
        outColor = vec4(uHdr ? emission : displayColor(emission), 1.0);
        return;
    }
    float specScale = 1.0;
    float plateVar = 0.5;   // Streuung der Rauheit je Platte (blankes Metall)
    bool ice = uMaterial > 1.5 && uMaterial < 2.5;
    // Oberflaechenklasse aus dem Vertex; Gestein und Eis haben eigene Zweige.
    float surface = uMaterial > 0.5 ? 0.0 : vSurface;
    bool metal = surface > 0.5 && surface < 1.5;
    bool glass = surface > 1.5 && surface < 2.5;
    bool rubber = surface > 2.5 && surface < 3.5;
    // Der Panzeranzug (0,1 .. 0,5) nutzt die vierte Klasse für Haut.
    bool suit = uMaterial > 0.1 && uMaterial <= 0.5;
    bool skin = suit && surface > 3.5;
    bool chitin = surface > 3.5 && !suit;
    bool visor = uMaterial < -1.2 && uMaterial > -1.5;   // gewölbtes Klarglas am Helm
    float film = 0.0;       // Dicke der schillernden Schicht (Chitin)
    float glowing = vColor.a;
    // Streulicht der Adern im Panzer und Gewebe schlägt mit dem Puls (XenoLight).
    if (rubber || chitin) glowing *= 0.80 + 0.45 * heartbeat(vLocalPos.z);

    if (uMaterial > 0.5) {
        // Das Mesh hat Radius 1, das Muster wuechse also mit dem Brocken mit. Grosse
        // Brocken erhalten deshalb zwei feinere Lagen: eine mittlere fuer die Ansicht
        // aus der Distanz und eine in fester Weltgroesse fuer den Vorbeiflug. Jede Lage
        // blendet aus, bevor sie kleiner als ein Pixel wird. Bis 6 m Radius ist
        // growth = 1 und das Ergebnis identisch zum einlagigen Muster.
        float growth = max(1.0, vScale / 6.0);
        float large = smoothstep(1.0, 3.0, growth);
        vec3 mid = vLocalPos * sqrt(growth);
        vec3 rock = vLocalPos * growth;
        float midFade = 1.0 - smoothstep(0.012, 0.06, length(fwidth(mid)));
        float fineFade = (1.0 - smoothstep(0.012, 0.06, length(fwidth(rock)))) * large;

        float strata = grain(vLocalPos * 7.0);
        strata = mix(strata, strata * 0.62 + grain(mid * 7.0 + 31.0) * 0.38, large);
        if (ice) {
            // Two sets of fractures run underneath the smooth exposed faces.
            vec2 planes = vec2(dot(vLocalPos, vec3(0.62, 1.0, -0.35)), dot(vLocalPos, vec3(-0.73, 0.26, 0.81)));
            planes += vec2(0.13, -0.19) + vec2(0.26, 0.19) * (strata - 0.5);
            vec2 seam = abs(planes);
            vec2 width = max(fwidth(planes), vec2(0.008));
            vec2 frost = 1.0 - smoothstep(vec2(0.008), vec2(0.017) + width, seam);
            float branch = 0.64 * frost.y * smoothstep(-0.01, 0.14, planes.x);
            float line = max(frost.x, branch) * midFade;
            albedo *= vec3(0.76, 1.03, 1.14) + 0.22 * strata;
            albedo = mix(albedo, vec3(0.52, 0.79, 0.85), line * 0.68);
            specScale = mix(1.2, 0.48, line);
        } else {
            bool iron = uMaterial > 2.5;
            albedo *= mix(0.70, 1.16, strata) * mix(1.0, 0.83 + grain(mid * 39.0) * 0.34, midFade);
            albedo *= mix(1.0, 0.88 + grain(rock * 39.0 + 11.0) * 0.24, fineFade);
            float exposed = smoothstep(0.53, 0.78, strata);
            albedo *= mix(vec3(1.0), iron ? vec3(1.21, 1.22, 1.25) : vec3(1.09, 0.96, 0.88), exposed);
            // The height gradient follows the rotating surface in world space.
            float height = grain(mid * (iron ? 5.0 : 12.0)) * vScale / sqrt(growth);
            if (uMaterial > 3.5) {
                // Hangar 04: schräg gebrochene Schichten mit schmalen Erzgängen.
                // Dieselben Volumenkoordinaten auf allen Facetten und im Stollen.
                vec3 p = vLocalPos * vScale;
                float ridge = grain(p*0.39 + 9.0);
                float chips = grain(p*1.63 + 13.0);
                float layer = dot(p,vec3(0.33,1.0,-0.13)) + 8.0*(strata-0.5)
                            + 1.9*(ridge-0.5) + 0.62*(chips-0.5);
                float beds = grain(vec3(layer*0.39,p.xz*0.066));
                float seamDist = min(abs(layer-17.5), abs(layer+24.0+3.8*strata));
                float width = clamp(fwidth(layer),0.05,1.6);
                float ore = (1.0-smoothstep(0.24,0.65+0.5*width,seamDist))*smoothstep(0.21,0.56,ridge);
                float oxide = 1.0-smoothstep(0.0,3.8,seamDist);
                float split = 1.0-smoothstep(0.0,0.028+0.035*width,abs(beds-0.29));
                float grainFade = 1.0-smoothstep(0.3,1.5,length(fwidth(p)));
                albedo *= mix(vec3(0.43,0.54,0.69),vec3(1.46,1.35,1.23),beds);
                albedo *= 1.0 + grainFade*((chips-0.5)*0.63 - 0.51*split);
                albedo = mix(albedo,vec3(0.34,0.135,0.044)*(0.6+ridge),oxide*0.75);
                albedo = mix(albedo,vec3(0.86,0.53,0.21)*(0.5+chips),ore*0.94);
                height += 4.3*beds + 2.4*ridge + 0.88*chips*grainFade + 0.58*ore;
            }
            vec3 dx = dFdx(vWorldPos), dy = dFdy(vWorldPos);
            vec3 tx = cross(dy, N), ty = cross(N, dx);
            float det = dot(dx, tx);
            vec3 slope = (tx * dFdx(height) + ty * dFdy(height)) * sign(det) / max(0.00001, abs(det));
            N = normalize(N - slope * (iron ? 0.035 : 0.069) * midFade);
            specScale = iron ? mix(0.6, 1.5, exposed) : mix(0.35, 1.25, exposed);
        }
    } else if (uMaterial < -4.5) {
        // Tarnhaut der Geheimflotte: matte Absorbertafeln mit Sägezahnstößen und hellerem
        // Dichtband, in der Nähe ein Wabengewebe. -(4 + Tafelmaß): Großschiffe tragen größere Tafeln.
        if (!glass) {
            float unit = -uMaterial - 4.0;
            vec3 p = vLocalPos / unit;
            vec3 lx = dFdx(p), ly = dFdy(p);
            float texel = length(abs(lx) + abs(ly));
            float close = 1.0 - smoothstep(0.003, 0.012, texel);
            float mid = 1.0 - smoothstep(0.030, 0.150, texel);
            float cloud = grain(p * vec3(1.1, 1.4, 0.7) + 5.0);
            float smudge = grain(p * vec3(5.0, 6.0, 2.2) + 17.0);
            if (metal || rubber) {
                float brushed = grain(vec3(p.xy * 70.0, p.z * 6.0));
                albedo *= mix(0.82, 1.14, cloud) * mix(1.0, 0.88 + 0.24 * brushed, close);
                plateVar = 0.35 + 0.45 * smudge;
                specScale = mix(1.0, 0.75 + 0.50 * smudge, mid);
            } else {
                vec3 axis = abs(cross(lx, ly));
                bool bow = axis.z > 1.6 * max(axis.x, axis.y);
                bool wall = !bow && axis.x > 1.3 * axis.y;
                vec3 along = bow ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 0.0, 1.0);
                vec3 across = bow || wall ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
                float side = dot(p, across), off = abs(side);
                // Stöße pfeilen mit dem Flügel nach achtern und laufen im Sägezahn.
                float saw = abs(fract(off / 0.26) - 0.5);
                float sweep = wall || bow ? 0.25 : 0.62;
                float lead = dot(p, along) - sweep * off;
                float pitch = 1.95;
                float row = floor(lead / pitch);
                float jagged = step(0.42, hash31(vec3(row, 2.0, 9.0)));
                float run = lead / pitch - row;
                float shift = (saw - 0.25) * 0.20 * jagged;
                float d0 = run * pitch + shift, d1 = (1.0 - run) * pitch - shift;
                // Längsstöße, je Reihe versetzt.
                float wide = mix(0.85, 1.75, hash31(vec3(row, 5.0, 1.0)));
                float col = off / wide + hash31(vec3(row, 7.0, 3.0));
                float lane = floor(col);
                float e0 = fract(col) * wide, e1 = wide - e0;
                float slant = mix(0.85, 0.66, jagged);
                float gapZ = min(abs(d0), abs(d1)) * slant, gapX = min(e0, e1);
                float gap = min(gapZ, gapX);
                float batch = hash31(vec3(row, lane, 11.7));
                float joint = (1.0 - smoothstep(0.0025, 0.0055 + texel * 0.8, gap)) * mid;
                float tape = (1.0 - smoothstep(0.034, 0.040 + texel, gap)) * (1.0 - joint) * mid;
                // Schrauben im Dichtband.
                vec2 pin = vec2(fract((gapZ < gapX ? off : lead) / 0.105) - 0.5, (gap - 0.020) / 0.105) * 0.105;
                float screw = (1.0 - smoothstep(0.0035, 0.0060 + texel * 0.5, length(pin))) * close;
                // Wabengewebe des Tarnfelds, 3 cm Teilung.
                vec2 h = vec2(lead, side) / 0.030;
                vec2 s = vec2(1.0, 1.7320508), ha = mod(h, s) - s * 0.5, hb = mod(h + s * 0.5, s) - s * 0.5;
                vec2 hex = dot(ha, ha) < dot(hb, hb) ? ha : hb;
                vec2 cellId = h - hex;
                hex = abs(hex);
                float wall6 = smoothstep(0.38, 0.47, max(hex.x, dot(hex, vec2(0.5, 0.8660254)))) * (1.0 - smoothstep(0.0015, 0.0065, texel));
                float tone = mix(0.86, 1.20, cloud) * mix(1.0, 0.74 + 0.52 * batch, mid) * (0.94 + 0.12 * smudge);
                albedo = albedo * tone * (1.0 - 0.80 * joint) * (1.0 - 0.30 * wall6 * (1.0 - tape));
                albedo += tape * (vec3(0.0120, 0.0140, 0.0175) + 0.45 * albedo) + screw * vec3(0.020, 0.022, 0.026);
                film = 0.55 * cloud + 0.25 * smudge + 0.20 * batch;
                specScale = mix(1.0, 0.45 + 1.05 * batch, mid) * mix(0.84, 1.10, smudge) * (1.0 - 0.7 * joint) * (1.0 - 0.35 * tape) * (1.0 - 0.18 * wall6);
                // Das Feld im Leerlauf: Alle paar Sekunden zieht ein schwacher Schimmer nach achtern.
                float phase = fract(uTime * 0.085 - lead * 0.020 + 0.06 * cloud);
                float ripple = exp(-pow((phase - 0.5) * 26.0, 2.0));
                float spark = step(0.72, hash31(vec3(floor(cellId * 2.0 + 0.5), 4.0)));
                seam += vec3(0.010, 0.125, 0.170) * ripple * (joint * 0.9 + wall6 * 0.30 + spark * 0.16 * (1.0 - smoothstep(0.004, 0.014, texel)));
                // Relief: Der Stoß fällt ein, Tafeln liegen minimal verkantet.
                vec2 toward = gapZ < gapX ? vec2(d0 < d1 ? 1.0 : -1.0, 0.0) : vec2(0.0, e0 < e1 ? 1.0 : -1.0);
                vec2 tilt = toward * (1.0 - smoothstep(0.002, 0.010 + texel, gap)) * 0.50 * mid;
                tilt += (vec2(batch, hash31(vec3(lane, row, 23.0))) - 0.5) * 0.045 * mid;
                vec3 incline = along * tilt.x + across * (tilt.y * (side < 0.0 ? -1.0 : 1.0));
                vec3 dx = dFdx(vWorldPos), dy = dFdy(vWorldPos);
                vec3 tx = cross(dy, N), ty = cross(N, dx);
                float det = dot(dx, tx);
                vec3 slope = (tx * dot(incline, lx) + ty * dot(incline, ly)) * vScale * unit * sign(det) / max(1e-9, abs(det));
                N = normalize(N - slope / max(1.0, length(slope) * 1.6));
            }
        }
    } else if (uMaterial < -3.5) {
        // Werftblech der vier Serienschiffe: Lack auf genieteten Tafeln unregelmäßiger Länge,
        // an den Stößen abgeplatzt, nach achtern verschliert. Metall ist nur gebürstet,
        // Gummi stumpf, Scheiben bleiben glatt. Jede Lage blendet aus, bevor sie flimmert.
        if (!glass) {
            vec3 lx = dFdx(vLocalPos), ly = dFdy(vLocalPos);
            float texel = length(abs(lx) + abs(ly));
            float close = 1.0 - smoothstep(0.004, 0.016, texel);
            float mid = 1.0 - smoothstep(0.014, 0.060, texel);
            float cloud = grain(vLocalPos * vec3(1.9, 2.3, 1.3) + 5.0);
            float smudge = grain(vLocalPos * vec3(7.0, 8.0, 3.2) + 17.0);
            float speck = grain(vLocalPos * 44.0);
            float brushed = grain(vec3(vLocalPos.xy * 70.0, vLocalPos.z * 6.0));
            if (metal || rubber) {
                albedo *= mix(0.80, 1.14, cloud) * mix(1.0, 0.86 + 0.28 * brushed, close);
                plateVar = 0.25 + 0.55 * smudge;
                specScale = mix(1.0, 0.72 + 0.60 * smudge, mid) * mix(1.0, 0.85 + 0.30 * brushed, close);
            } else {
                // Tafelebene: längs die Flugachse, quer die Achse, die in der Fläche liegt.
                vec3 axis = abs(cross(lx, ly));
                bool bow = axis.z > max(axis.x, axis.y);
                vec3 along = bow ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 0.0, 1.0);
                vec3 across = bow || axis.x > axis.y ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
                vec2 uv = vec2(dot(vLocalPos, along), abs(dot(vLocalPos, across)));
                // Reihen quer, darin Tafeln mit versetzten Stößen.
                float lane = floor(uv.y / 0.23 + 0.37);
                float shift = hash31(vec3(lane, 3.1, 7.7));
                float run = uv.x / mix(0.38, 0.62, hash31(vec3(lane, 9.4, 1.3))) + shift;
                float sheet = floor(run);
                float batch = hash31(vec3(lane, sheet, 11.7));
                float size = mix(0.38, 0.62, hash31(vec3(lane, 9.4, 1.3)));
                vec2 cell = vec2(fract(run) * size, fract(uv.y / 0.23 + 0.37) * 0.23);
                vec2 far = vec2(size, 0.23) - cell;
                vec2 edge = min(cell, far);
                float gap = min(edge.x, edge.y);
                float seam = (1.0 - smoothstep(0.0022, 0.0045 + texel * 0.8, gap)) * mid;
                float lip = (1.0 - smoothstep(0.004, 0.012 + texel, gap)) * (1.0 - seam) * close;
                // Nieten entlang der Stöße, alle 4,6 cm.
                vec2 pin = vec2(fract((edge.x < edge.y ? cell.y : cell.x) / 0.046) - 0.5, (gap - 0.014) / 0.046) * 0.046;
                float rivet = (1.0 - smoothstep(0.0032, 0.0052 + texel * 0.5, length(pin))) * close;
                // Abplatzer sitzen an Stößen und in Nestern; darunter Grundierung und blankes Blech.
                float nest = smoothstep(0.60, 0.82, grain(vLocalPos * vec3(5.5, 6.0, 4.0) + 41.0));
                float bite = 0.60 * grain(vLocalPos * 46.0 + 9.0) + 0.40 * grain(vLocalPos * 92.0);
                float rim = bite + (0.10 + 0.24 * nest) * exp(-gap * 60.0);
                float chip = smoothstep(0.73, 0.79, rim) * (1.0 - smoothstep(0.006, 0.024, texel));
                float bare = smoothstep(0.79, 0.86, rim) * close;
                // Von den Stößen der Flanken läuft Rost abwärts.
                bool wall = !bow && axis.x > axis.y;
                float drip = wall ? smoothstep(0.60, 0.78, grain(vec3(vLocalPos.z * 30.0, vLocalPos.y * 1.7, 3.0)))
                    * smoothstep(0.35, 0.75, cloud) * exp(-far.y * 9.0) * mid : 0.0;
                // Schmutzfahnen ziehen hinter jedem Stoß nach achtern.
                float flow = grain(vec3(vLocalPos.xy * 26.0, vLocalPos.z * 1.7));
                float trail = smoothstep(0.42, 0.86, flow) * exp(-cell.x * 4.2) * mid;
                float fade = mix(0.98, 1.26, cloud) * mix(1.0, 0.90 + 0.20 * batch, mid);
                vec3 paint = albedo * fade * (1.0 - 0.34 * trail) * (1.0 - 0.62 * seam) * (0.93 + 0.14 * smudge);
                float grey = dot(albedo, vec3(0.3333));
                // Ausgeblichene Stellen verlieren Farbe, satte bleiben.
                paint = mix(paint, vec3(grey) * 1.08, 0.16 * smoothstep(0.45, 0.85, cloud));
                paint = mix(paint, vec3(0.150, 0.062, 0.030), drip * 0.60);
                paint = mix(paint, vec3(0.115, 0.095, 0.080) + 0.25 * albedo, chip * 0.85);
                paint = mix(paint, vec3(0.20, 0.21, 0.22), bare * 0.65);
                paint += albedo * (0.30 * lip) + rivet * (0.05 + 0.25 * albedo);
                albedo = paint;
                specScale = mix(1.0, 0.62 + 0.78 * smudge, 0.85) * (1.0 - 0.55 * trail) * (1.0 - 0.6 * seam) * (1.0 - 0.4 * chip) + 0.15 * bare + 0.25 * lip;
                // Relief: Der Stoß fällt ein, Tafeln sind leicht verzogen, Nieten stehen auf.
                vec2 toward = edge.x < edge.y ? vec2(cell.x < far.x ? 1.0 : -1.0, 0.0) : vec2(0.0, cell.y < far.y ? 1.0 : -1.0);
                vec2 tilt = toward * (1.0 - smoothstep(0.002, 0.009 + texel, gap)) * 0.55 * mid;
                tilt += (vec2(batch, hash31(vec3(sheet, lane, 23.0))) - 0.5) * 0.030 * mid;
                tilt += vec2(grain(vLocalPos * 4.4 + 60.0), grain(vLocalPos * 4.4 + 80.0)) * 0.07 - 0.035;
                tilt -= pin / 0.005 * rivet * 0.35;
                float mirror = dot(vLocalPos, across) < 0.0 ? -1.0 : 1.0;
                vec3 incline = along * tilt.x + across * (tilt.y * mirror);
                vec3 dx = dFdx(vWorldPos), dy = dFdy(vWorldPos);
                vec3 tx = cross(dy, N), ty = cross(N, dx);
                float det = dot(dx, tx);
                vec3 slope = (tx * dot(incline, lx) + ty * dot(incline, ly)) * vScale * sign(det) / max(1e-9, abs(det));
                N = normalize(N - slope / max(1.0, length(slope) * 1.6));
            }
        }
    } else if (uMaterial < -2.5) {
        // Repräsentative AETHER-/hanseatische Architektur in Metern: ruhige
        // 12x6m-Platten mit dezenter Kantenfase und Werkstein-Variation;
        // Glas- und Wasserflächen bleiben komplett glatt und spiegeln frei.
        vec3 axis = abs(cross(dFdx(vLocalPos), dFdy(vLocalPos)));
        vec2 uv = axis.x > max(axis.y, axis.z) ? vLocalPos.zy :
                  (axis.z > axis.y ? vLocalPos.xy : vLocalPos.xz);
        float footprint = max(0.001, length(fwidth(uv)));
        vec2 sheet = (uv + vec2(1.73, 0.61)) / vec2(12.0, 6.0);
        vec2 cell = floor(sheet);
        vec2 edge = (0.5 - abs(fract(sheet) - 0.5)) * vec2(12.0, 6.0);
        float dist = min(edge.x, edge.y);
        float fade = 1.0 - smoothstep(0.9, 4.2, footprint);
        float fine = 1.0 - smoothstep(0.28, 1.4, footprint);
        float seam = (1.0 - smoothstep(0.025, 0.085 + footprint * 0.34, dist)) * fade;
        float lip = (1.0 - smoothstep(0.03, 0.095 + footprint * 0.22, abs(dist - 0.16))) * fine;
        float batch = hash31(vec3(cell, 29.3));
        float fineGrain = grain(vLocalPos * 0.42 + 3.1);
        float archMask = (1.0 - smoothstep(0.08, 0.45, vColor.a)) * (glass ? 0.0 : 1.0);
        float tone = mix(1.0, mix(0.95, 1.05, batch), fade) * mix(1.0, mix(0.97, 1.03, fineGrain), fine);
        tone *= 1.0 - 0.10 * seam + 0.07 * lip;
        albedo *= mix(1.0, tone, archMask);
        float hBevel = (lip * 0.45 - seam * 0.70) * archMask * fade;
        vec3 dx = dFdx(vWorldPos), dy = dFdy(vWorldPos);
        float dhdx = dFdx(hBevel), dhdy = dFdy(hBevel);
        vec3 tx = cross(dy, N), ty = cross(N, dx);
        float det = dot(dx, tx);
        if (abs(det) > 0.0001) {
            vec3 bevelSlope = (tx * dhdx + ty * dhdy) * sign(det) / abs(det);
            N = normalize(N - clamp(bevelSlope, vec3(-0.25), vec3(0.25)) * 0.08);
        }
        plateVar = mix(0.5, batch, fade * archMask);
        specScale = mix(1.0, clamp(1.16 + 0.28 * (batch - 0.5) * fade + 0.30 * lip - 0.26 * seam, 0.68, 1.65), archMask);
    } else if (uMaterial < -1.5) {
        // Hallen und Messgeräte sind in Metern modelliert. Die Platten folgen
        // ihrer Baugruppe auch beim Drehen, ohne Fugen auf einer ganzen Stirnseite.
        vec3 axis = abs(cross(dFdx(vLocalPos), dFdy(vLocalPos)));
        vec2 uv = axis.x > max(axis.y,axis.z) ? vLocalPos.zy :
                  (axis.z > axis.y ? vLocalPos.xy : vLocalPos.xz);
        float footprint = max(0.001, length(fwidth(uv)));
        bool dock = uMaterial < -2.125;
        vec2 pitch = dock ? vec2(3.9,2.4) : vec2(9.6,4.8);
        vec2 sheet = (uv+vec2(2.43,0.87))/pitch;
        if (dock) sheet.x += 0.5*mod(floor(sheet.y),2.0);
        vec2 cell = floor(sheet);
        vec2 edge = (0.5-abs(fract(sheet)-0.5))*pitch;
        float dist = min(edge.x,edge.y);
        float fade = 1.0-smoothstep(0.8,3.8,footprint);
        float fine = 1.0-smoothstep(0.25,1.3,footprint);
        float seam = (1.0-smoothstep(0.035,0.12+footprint*0.44,dist))*fade;
        float lip = (1.0-smoothstep(0.04,0.12+footprint*0.28,abs(dist-0.21)))*fine;
        float bolt = (1.0-smoothstep(0.09,0.15+footprint*0.4,length(edge-0.43)))*fine;
        float batch = hash31(vec3(cell,13.7));
        float age = grain(vLocalPos*0.061+7.0);
        float scuff = grain(vLocalPos*vec3(0.46,0.98,0.62));
        float wear = (1.0-smoothstep(0.25,0.64,scuff+0.12*age))*fine;
        float coated = 1.0-smoothstep(0.08,0.45,vColor.a);
        if (dock) {
            // Stöße und Nieten im Nahbereich. Der Lack platzt zuerst an den Kanten ab.
            float detail = 1.0-smoothstep(0.045,0.28,footprint);
            float flakes = grain(vLocalPos*9.7);
            float streak = grain(vLocalPos*vec3(4.2,0.34,4.6));
            float mottled = 0.41*flakes + 0.23*scuff + 0.36*streak;
            seam = (1.0-smoothstep(0.008,0.026+footprint*0.4,dist))*detail;
            lip = (1.0-smoothstep(0.01,0.05+footprint*0.38,abs(dist-0.085)))*detail;
            bolt = (1.0-smoothstep(0.036,0.07+footprint*0.34,length(edge-0.16)))*detail;
            wear = (1.0-smoothstep(0.14,0.30,mottled-0.21*exp(-dist*8.0)))*detail;
            coated *= (metal || rubber || glass) ? 0.0 : 1.0;
            float grime = smoothstep(0.52,0.84,streak*0.65+age*0.35)*fine;
            albedo *= mix(vec3(1.0), vec3(0.59,0.47,0.39), grime*coated);
            albedo = mix(albedo, vec3(0.115,0.091,0.065), wear*coated*0.68);
            albedo *= 1.0+coated*detail*(flakes-0.5)*0.32;
        }
        float tone = mix(0.60,1.12,age) * mix(1.0,0.80+0.36*batch,fade);
        tone *= 1.0-0.48*seam+0.20*lip-0.38*bolt-0.26*wear;
        albedo *= mix(1.0,tone,coated);
        albedo += coated*vec3(0.074,0.046,0.029)*wear;
        plateVar = mix(0.5,batch,fade);
        specScale = clamp(1.2+0.55*(batch-0.5)*fade+0.6*lip-0.65*seam-0.55*wear,0.38,2.0);
    } else if (suit) {
        // Getragener Panzeranzug: Blech ist fleckig, verbeult und zerkratzt, Stoff vom Tragen
        // ausgeblichen. Ein Mensch ist klein, die Muster messen Millimeter bis Handbreit.
        if (!skin && !glass) {
            float texel = length(fwidth(vLocalPos));
            float close = 1.0 - smoothstep(0.0010, 0.0045, texel);
            float mid = 1.0 - smoothstep(0.004, 0.016, texel);
            float cloud = grain(vLocalPos * 19.0 + 3.0);
            float smudge = grain(vLocalPos * 61.0 + 19.0);
            if (rubber) {
                float thread = sin((vLocalPos.x + vLocalPos.y) * 2100.0) * sin((vLocalPos.z - vLocalPos.y) * 2100.0);
                albedo *= mix(0.78, 1.26, cloud) * mix(1.0, 0.86 + 0.28 * smudge, mid)
                        * (1.0 + 0.20 * thread * (1.0 - smoothstep(0.0003, 0.0009, texel)));
            } else {
                // Kratzer in drei Richtungen, unterschiedlich dicht
                vec3 a = vec3(dot(vLocalPos, vec3(0.80, 0.60, 0.0)), dot(vLocalPos, vec3(-0.60, 0.80, 0.0)), vLocalPos.z);
                float cut = grain(vec3(a.x * 190.0, a.y * 13.0, a.z * 16.0));
                cut = max(cut, grain(vec3(a.x * 11.0 + 7.0, a.y * 170.0, a.z * 15.0)));
                cut = max(cut, grain(vec3(a.x * 15.0, a.y * 12.0 + 9.0, a.z * 180.0)) * 0.97);
                float scratch = smoothstep(0.86, 0.95, cut) * smoothstep(0.35, 0.70, grain(vLocalPos * 27.0 + 51.0)) * close;
                float rust = smoothstep(0.62, 0.92, grain(vLocalPos * vec3(47.0, 36.0, 47.0) + 77.0)) * mid;
                albedo *= mix(0.74, 1.22, cloud) * mix(1.0, 0.88 + 0.24 * smudge, mid);
                albedo = mix(albedo, albedo * vec3(1.22, 0.92, 0.68), 0.45 * rust);
                albedo += (metal ? 0.10 : 0.16) * scratch;
                plateVar = 0.20 + 0.60 * smudge;
                specScale = mix(0.62, 1.30, smudge) * (1.0 - 0.45 * rust) + 0.4 * scratch;
                vec3 dent = vec3(grain(vLocalPos * 33.0 + 5.0), grain(vLocalPos * 33.0 + 25.0), grain(vLocalPos * 33.0 + 45.0)) - 0.5;
                N = normalize(N + dent * (0.16 * mid));
            }
        }
    } else if (chitin) {
        // Gewachsener Panzer: Zuwachsstreifen quer, eingestochene Poren und feine Fasern
        // längs ergeben ein echtes Relief. Jede Lage blendet aus, bevor sie flimmert. Die
        // breiten Wülste tragen den großen Rumpf der Fregatte aus der Ferne.
        float texel = length(fwidth(vLocalPos));
        float fine = 1.0 - smoothstep(0.006, 0.030, texel);
        float broad = 1.0 - smoothstep(0.05, 0.22, texel);
        float cloud = grain(vLocalPos * vec3(1.3, 1.6, 0.9) + 4.0);
        float mottle = grain(vLocalPos * vec3(6.5, 7.5, 3.6) + 21.0);
        float fibre = grain(vLocalPos * vec3(34.0, 38.0, 5.0) + cloud * 6.0);
        float growth = vLocalPos.z + 0.42 * cloud + 0.07 * mottle - 0.17 * abs(vLocalPos.x);
        vec2 lamella = fract(growth * vec2(11.0, 0.95));
        // Jede Lamelle steigt sanft an und bricht zur nächsten steil ab.
        vec2 crest = lamella * (1.0 - smoothstep(vec2(0.84), vec2(1.0), lamella));
        float ring = crest.x, swell = crest.y;
        vec2 tilt = vec2(1.0) - smoothstep(vec2(0.80), vec2(0.88), lamella) * vec2(4.0, 3.6);
        vec3 pore = vLocalPos * 19.0, pit = floor(pore);
        vec3 well = fract(pore) - 0.34 - 0.32 * vec3(hash31(pit), hash31(pit + 17.0), hash31(pit + 41.0));
        float depth = length(well);
        float dent = (1.0 - smoothstep(0.08, 0.26, depth)) * smoothstep(0.50, 0.66, mottle);
        // Steigung im Schiffssystem. Sie wird je Pixel gerechnet und erst danach auf die
        // Fläche gelegt, Bildschirmableitungen des Musters gäben Treppen an den Kanten.
        float strength = smoothstep(0.25, 0.80, cloud);
        vec3 incline = vec3(-0.17 * sign(vLocalPos.x), 0.0, 1.0) * (0.105 * tilt.x * fine * strength + 0.060 * tilt.y * broad * strength);
        incline += well / max(depth, 0.02) * dent * smoothstep(0.02, 0.12, depth) * 0.55 * fine;
        vec3 dx = dFdx(vWorldPos), dy = dFdy(vWorldPos);
        vec3 tx = cross(dy, N), ty = cross(N, dx);
        float det = dot(dx, tx);
        vec3 slope = (tx * dot(incline, dFdx(vLocalPos)) + ty * dot(incline, dFdy(vLocalPos))) * vScale * sign(det) / max(1e-9, abs(det));
        N = normalize(N - slope / max(1.0, length(slope) * 1.3));
        film = 0.72 * cloud + 0.28 * mottle;
        albedo *= mix(0.58, 1.06, cloud) * mix(1.0, mix(1.0, 0.76 + 0.38 * ring, strength) * (1.0 - 0.50 * dent) * (0.84 + 0.30 * fibre), fine)
                * mix(1.0, 0.80 + 0.34 * swell, broad * strength);
        specScale = mix(1.0, 0.70 + 0.55 * ring - 0.45 * dent, fine) * mix(0.85, 1.12, mottle);
    } else if (uSpecular > 0.05 && !visor) {
        // Prozedurale Rumpfplatten (Haupt- & Mikro-Panellinien + Kantenabnutzung) fuer Schiffe, Turret und Stationen.
        float detailFade = 1.0 - smoothstep(0.015, 0.075, length(fwidth(vLocalPos)));
        vec3 pScaled = vLocalPos * 4.5;
        vec3 cell = floor(pScaled);
        vec3 fracP = abs(fract(pScaled) - 0.5);
        float edge = max(max(fracP.x, fracP.y), fracP.z);
        float seam = smoothstep(0.455, 0.495, edge) * detailFade;
        float edgeWear = smoothstep(0.41, 0.455, edge) * (1.0 - smoothstep(0.455, 0.485, edge)) * detailFade;

        vec3 pMicro = vLocalPos * 14.5;
        vec3 fracM = abs(fract(pMicro) - 0.5);
        float microEdge = max(max(fracM.x, fracM.y), fracM.z);
        float microSeam = smoothstep(0.465, 0.495, microEdge) * detailFade * 0.45;

        float panelTone = mix(0.92, 1.08, hash31(cell));
        plateVar = mix(0.5, hash31(cell + 13.0), detailFade);
        albedo *= mix(1.0, panelTone, 0.80 * detailFade);
        albedo *= 1.0 - seam * 0.24 - microSeam * 0.14;
        albedo += vec3(0.05, 0.07, 0.09) * edgeWear;
        specScale = mix(1.0, 0.88 + 0.28 * hash31(cell + 7.0), detailFade) * (1.0 - seam * 0.45) + edgeWear * 0.35;

        // Analytische Kantenfase entlang der naechsten Plattenfuge fuer realistische Glanzkanten im Streiflicht.
        vec3 sSign = sign(fract(pScaled) - 0.5);
        vec3 seamAxis = (fracP.x >= fracP.y && fracP.x >= fracP.z) ? vec3(sSign.x, 0.0, 0.0) :
                        (fracP.y >= fracP.z) ? vec3(0.0, sSign.y, 0.0) : vec3(0.0, 0.0, sSign.z);
        N = normalize(N + seamAxis * (edgeWear - seam * 0.65) * 0.16);
    }

    // Physikalisch basierte Parameter: Der Blinn-Phong-Exponent des Batches wird zur
    // GGX-Rauheit, Panellinien, Kantenabnutzung und Gestein (specScale) rauen auf oder
    // glaetten. uSpecular 0,5 entspricht dem Lack-F0 von 0,04.
    float rough = clamp(1.25 * sqrt(sqrt(2.0 / (uShininess + 2.0))) * inversesqrt(max(specScale, 0.25)), 0.08, 1.0);
    // Metalliclack: Flocken toenen den Glanz leicht in die Lackfarbe.
    vec3 specTint = (uMaterial <= 0.5) ? mix(vec3(1.0), albedo / max(max(albedo.r, albedo.g), max(albedo.b, 0.04)), 0.18) : vec3(1.0);
    vec3 f0 = vec3(0.08 * uSpecular) * specTint;
    float kd = 1.0;
    float coat = 0.0;       // nasser Klarlack über dem Chitin
    vec3 lacquer = vec3(1.0);   // Farbe, die der Käferschiller dem Glanz gibt
    if (metal) {
        // Blankes Metall: Die Farbe ist die Reflexionsfarbe, kein Diffusanteil.
        f0 = min(albedo * 1.1 + 0.04, vec3(0.92));
        kd = 0.0;
        // Gewalztes, nicht poliertes Metall mit Platten unterschiedlicher Abnutzung: Ein
        // gleichmaessiger Glanz waere auf grossen ebenen Facetten nur ganz weiss oder schwarz.
        rough = clamp(rough * mix(0.75, 1.35, plateVar), 0.3, 1.0);
    } else if (glass) {
        f0 = vec3(0.07);
        rough = 0.07;
        if (uMaterial < -3.5) {
            // Bedampfte Kanzel: Der Glaston färbt die Spiegelung, dahinter bleibt es dunkel.
            f0 = clamp(vColor.rgb * 1.5 + 0.04, 0.0, 0.7);
            if (uMaterial < -4.5) f0 = mix(vec3(0.050, 0.072, 0.125), f0 * 0.55, smoothstep(0.10, 0.75, max(dot(N, V), 0.0)));
            albedo *= 0.16;
        }
    } else if (skin) {
        f0 = vec3(0.028);
        rough = 0.52;
    } else if (suit && !rubber) {
        // Panzerlack mit Metallpigment: Ein Teil des Glanzes trägt die Farbe des Blechs.
        f0 = 0.03 + 0.85 * albedo;
        kd = 0.74;
        rough = clamp(rough * 0.88, 0.30, 1.0);
    } else if (rubber) {
        f0 = vec3(0.028);
        rough = max(rough, 0.8);
    } else if (chitin) {
        // Dünne Schichten wie beim Prachtkäfer: Der Glanz trägt den Grundton des Tiers und
        // wandert mit Blickwinkel und Schichtdicke durch den Farbkreis.
        vec3 pure = vColor.rgb / max(max(vColor.r, vColor.g), max(vColor.b, 0.01));
        pure = clamp(mix(vec3(dot(pure, vec3(0.33333))), pure, 1.20), 0.0, 1.0);
        float turn = 1.9 * (1.0 - max(dot(N, V), 0.0)) + 1.5 * film - 1.05;
        // Verdeckte Stellen (dunkler Grundton aus XenoLight) spiegeln kaum.
        float open = smoothstep(0.0, 0.055, max(vColor.r, max(vColor.g, vColor.b)));
        lacquer = turnHue(pure, turn);
        f0 = (lacquer * 0.155 + albedo * 0.42) * mix(0.15, 1.0, open);
        lacquer = mix(vec3(1.0), lacquer / max(max(lacquer.r, lacquer.g), max(lacquer.b, 0.01)), 0.62);
        specScale *= mix(0.35, 1.0, open);
        coat = open;
        kd = 0.84;
        rough = clamp(rough * 0.92, 0.26, 1.0);
    } else if (uMaterial < -4.5) {
        // Dünner Schichtglanz: petrol von vorn, violett im Streiflicht.
        float facing = max(dot(N, V), 0.0);
        vec3 sheen = mix(vec3(0.34, 0.24, 0.62), vec3(0.10, 0.42, 0.52), smoothstep(0.05, 0.62, facing + 0.30 * (film - 0.5)));
        f0 = mix(f0, sheen * 0.060, 0.80);
        rough = clamp(rough * 0.92, 0.30, 1.0);
    }
    float a = rough * rough;
    // Direkte Lichter nicht schaerfer als Rauheit 0,14 (Glas 0,2): Sonst flimmert der
    // Glanzpunkt auf Facetten oder trifft nur bei exakt passendem Winkel.
    float aDirect = max(rough, glass ? 0.2 : 0.14);
    aDirect *= aDirect;
    float NdotV = max(dot(N, V), 1e-3);

    vec3 diff = vec3(0.0);
    vec3 spec = vec3(0.0);
    float sunVis = dot(N, uSunDir) > -0.25 ? sunVisibility(faceN) : 0.0;
    shade(uSunDir, uSunColor * sunVis, N, V, NdotV, aDirect * aDirect, f0, diff, spec);

    // Point Lights mit weichem, endlichem Abfall
    for (int i = 0; i < MAX_POINT_LIGHTS; i++) {
        if (i >= uPointCount) break;
        vec3 toLight = uPointPosRange[i].xyz - vWorldPos;
        float range = uPointPosRange[i].w;
        float d2 = dot(toLight, toLight);
        if (d2 < range * range) {
            float dist = sqrt(d2);
            float falloff = 1.0 - dist / range;
            shade(toLight / max(dist, 1e-4), uPointColor[i].rgb * (falloff * falloff), N, V, NdotV, aDirect * aDirect, f0, diff, spec);
        }
    }

    // Himmelslicht: diffus aus der Irradianz, Glanz als Spiegelung des Himmelsverlaufs.
    // Die Hemisphaeren-Verdunkelung nach unten bleibt als grobe Umgebungsverdeckung.
    vec2 env = envBrdf(rough, NdotV);
    vec3 envF = f0 * env.x + env.y;
    float hemiAo = (uMaterial <= 0.5) ? mix(0.68, 1.0, N.y * 0.5 + 0.5) : mix(0.84, 1.06, N.y * 0.5 + 0.5);
    vec3 ambient = skyIrradiance(N) * hemiAo * (1.0 - envF);
    // Glas sieht zusaetzlich Sterne und Nebeldetail, die der glatte Verlauf nicht enthaelt.
    vec3 reflection = skyRadiance(reflect(-V, N), rough) * envF * (glass ? 1.8 : mix(hemiAo, 1.0, 0.5));
    if (glass && uMaterial < -3.5) {
        // Der glatte Sektorhimmel zeichnet Scheiben kaum. Ein heller Saum am Horizont über
        // dunklem Grund macht ihre Wölbung lesbar, die Sonne steht als matter Fleck darin.
        // Schräge Lichtbahnen wandern mit dem Blick und gliedern auch ebene Scheiben.
        vec3 seen = reflect(-V, N);
        float horizon = smoothstep(-0.30, 0.12, seen.y) * (1.0 - 0.78 * smoothstep(0.12, 0.80, seen.y));
        float slant = dot(vLocalPos, vec3(1.5, 2.3, 1.1)) + dot(seen, vec3(0.7, 0.4, 0.5));
        float sweep = smoothstep(0.42, 0.52, grain(vec3(slant * 3.4, 2.0, 5.0))) * 0.7 + 0.3 * smoothstep(0.50, 0.54, grain(vec3(slant * 9.0, 7.0, 1.0)));
        // Tarnglas bleibt ruhig: keine Lichtbahnen, nur der Horizontsaum.
        if (uMaterial < -4.5) { sweep = 0.34 * horizon; reflection *= vec3(0.46, 0.60, 0.68); }
        reflection *= (0.22 + 1.9 * horizon) * mix(0.38, 1.12, sweep);
        // Ebene Scheiben würden im Gegenlicht sonst ganz weiß.
        reflection = min(reflection, vec3(0.75));
        spec = min(spec, vec3(0.30));
        reflection += uSunColor * envF * (pow(max(dot(seen, uSunDir), 0.0), 28.0) * 0.16 * sunVis);
    }
    if (visor) {
        // Das Helmglas spiegelt, was rundum liegt: den Nebel, einen hellen Saum in Augenhöhe, an Backbord
        // den besonnten Rumpf der Martha mit seinen Fugen und die Sonne als harten Punkt.
        vec3 seen = reflect(-V, N);
        float level = exp(-pow((seen.y - 0.10) * 5.5, 2.0));
        float hull = smoothstep(0.12, -0.30, seen.x) * smoothstep(0.80, 0.52, abs(seen.y + 0.05));
        float joint = smoothstep(0.03, 0.07, abs(fract(atan(seen.z, -seen.x) * 2.6) - 0.5)) * smoothstep(0.03, 0.07, abs(fract(seen.y * 3.1) - 0.5));
        vec3 around = skyRadiance(seen, 0.1) * (0.9 + 1.7 * level) + vec3(0.78, 0.76, 0.72) * uSunColor * hull * (0.42 + 0.58 * joint);
        float facing = 1.0 - NdotV;
        reflection = around * (0.055 + 0.80 * facing * facing * facing * facing);
        float glint = max(dot(seen, uSunDir), 0.0);
        spec = uSunColor * sunVis * (2.6 * pow(glint, 1500.0) + 0.16 * pow(glint, 90.0)) + min(spec, vec3(0.35)) * 0.5;
    }
    vec3 base = albedo * kd * (diff + ambient);
    vec3 gloss = (spec + reflection) * clamp(specScale, 0.3, 1.0);
    if (coat > 0.0) {
        gloss *= lacquer;
        // Zweite, glatte Schicht: ein scharfer Sonnenpunkt und ein Hauch Himmel am Rand.
        vec3 sheer = normalize(mix(N, faceN, 0.55)), H = normalize(uSunDir + V);
        float NdotH = max(dot(sheer, H), 0.0), facing = max(dot(sheer, V), 0.0);
        float d = NdotH * NdotH * (0.0016 - 1.0) + 1.0;
        float fresnel = 0.045 + 0.955 * pow(1.0 - facing, 5.0);
        gloss += uSunColor * (sunVis * max(dot(sheer, uSunDir), 0.0) * min(0.045 * 0.25 * 0.0016 / (d * d), 2.2) * coat);
        gloss += skyRadiance(reflect(-V, sheer), 0.15) * (fresnel * 0.42 * coat);
    }

    // Cool reflected nebula light separates the unlit silhouettes from space, tinted gently by the sector ambient.
    float rim = pow(1.0 - NdotV, 3.0);
    vec3 rims = vec3(0.0);
    if (ice) rims += albedo * vec3(0.05, 0.14, 0.20) * (0.40 + 0.60 * rim);
    vec3 rimTint = mix(vec3(0.055, 0.15, 0.21), uAmbient * 0.80 + vec3(0.02, 0.04, 0.06), 0.45);
    rims += rimTint * rim * (uMaterial > 0.5 ? 0.22 : 0.40);
    // Sonnenseitiger Streiflicht-Saum fuer klare Silhouetten gegen den Weltraum.
    float sunRim = rim * smoothstep(-0.22, 0.72, dot(N, uSunDir)) * sunVis;
    rims += uSunColor * sunRim * (uMaterial > 0.5 ? 0.14 : 0.20);
    if (chitin) rims *= 0.45;
    if (chitin) rims += f0 * (rim * 0.55);

    // Emissive blendet von "beleuchtet" zu "selbstleuchtend" und pusht Leuchtteile leicht ueber 1.0 fuer sattere Highlights.
    // Glas spiegelt vor dem Kabinenlicht: Seine Spiegelung liegt ueber dem Leuchten.
    vec3 emissiveGlow = (chitin || rubber ? vColor.rgb : albedo) * (1.0 + glowing * 0.45);
    vec3 color = glass ? mix(base + rims, emissiveGlow, glowing) + gloss
                       : mix(base + gloss + rims, emissiveGlow, min(glowing, 1.0));

    // Kosmischer Distanznebel laesst weit entfernte Asteroiden und Stationen weich in die dunkle Sektorfarbe abtauchen.
    float camDist = length(uCameraPos - vWorldPos);
    float fogFactor = smoothstep(uHaze.x, uHaze.y, camDist);
    // Arbeitslichter und selbstleuchtende Fremdmaterialien bleiben auf Außenpeilung lesbar.
    color = mix(color, uAmbient * 0.14, fogFactor * mix(0.85, 0.32, vColor.a));
    color = mix(color, vec3(0.12,0.075,0.17), uVeil * smoothstep(80.0, 860.0, camDist) * 0.77);

    // Bei flachem Blickwinkel spiegelt die Kuppel stärker. In der Mitte bleiben die Beete sichtbar.
    float opacity = uMaterial < -0.5 && uMaterial > -1.5 ? 0.13 + 0.58 * rim + 0.21 * (1.0 - NdotV) : 1.0;
    if (visor) {
        // Glanz liegt voll auf dem Glas, nur die Tönung ist durchsichtig. Beim Atmen beschlägt es kurz über dem Mund.
        float breath = pow(0.5 + 0.5 * sin(uTime * 1.7), 3.0);
        vec3 mouthward = (vLocalPos - vec3(0.0, 0.078, -0.142)) / vec3(0.040, 0.021, 0.05);
        float mist = 0.11 * breath * exp(-dot(mouthward, mouthward)) * (0.75 + 0.5 * grain(vLocalPos * 190.0));
        float tintAmount = 0.045 + 0.34 * rim;
        opacity = clamp(tintAmount + mist + max(gloss.r, max(gloss.g, gloss.b)), 0.02, 0.97);
        color = (vec3(0.030, 0.058, 0.066) * tintAmount + vec3(0.62, 0.68, 0.70) * mist + gloss) / opacity;
    }
    color += seam;
    outColor = vec4(uHdr ? color : displayColor(color), opacity);
}
"""

    /// Tiefen-Pass der Schattenkarte: dieselben Attribute wie der Hauptshader.
    let shadowVertex =
        """#version 300 es
precision highp float;
layout(location = 0) in vec3 aPosition;
layout(location = 3) in mat4 iModel;
uniform mat4 uLight;
void main() {
    gl_Position = uLight * (iModel * vec4(aPosition, 1.0));
}
"""

    let shadowFragment =
        """#version 300 es
precision highp float;
void main() { }
"""

    let postVertex =
        """#version 300 es
precision highp float;
out vec2 vUv;
void main() {
    vec2 p = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2));
    vUv = p;
    gl_Position = vec4(p * 2.0 - 1.0, 0.0, 1.0);
}
"""

    let brightFragment =
        """#version 300 es
precision highp float;
in vec2 vUv;
uniform sampler2D uScene;
uniform bool uHdr;
out vec4 outColor;
vec3 highlight(vec3 c) {
    float peak = max(c.r, max(c.g, c.b));
    if (!uHdr) return c * smoothstep(0.64, 0.96, peak);
    // Threshold 1.0 in scene light, with a soft knee spanning 0.6 .. 1.4.
    float knee = clamp(peak - 0.6, 0.0, 0.8);
    return c * (max(peak - 1.0, knee * knee / 1.6) / max(peak, 0.0001));
}
void main() {
    // Four bilinear taps cover the source footprint of a quarter-size pixel.
    vec2 d = 1.0 / vec2(textureSize(uScene, 0));
    vec3 sum = highlight(texture(uScene, vUv - d).rgb)
             + highlight(texture(uScene, vUv + d).rgb)
             + highlight(texture(uScene, vUv + vec2(d.x, -d.y)).rgb)
             + highlight(texture(uScene, vUv + vec2(-d.x, d.y)).rgb);
    outColor = vec4(sum * 0.25, 1.0);
}
"""

    let blurFragment =
        """#version 300 es
precision highp float;
in vec2 vUv;
uniform sampler2D uTex;
uniform vec2 uDir;
out vec4 outColor;
void main() {
    vec3 sum = texture(uTex, vUv).rgb * 0.227027;
    sum += texture(uTex, vUv + uDir * 1.384615).rgb * 0.316216;
    sum += texture(uTex, vUv - uDir * 1.384615).rgb * 0.316216;
    sum += texture(uTex, vUv + uDir * 3.230769).rgb * 0.070270;
    sum += texture(uTex, vUv - uDir * 3.230769).rgb * 0.070270;
    outColor = vec4(sum, 1.0);
}
"""

    let compositeFragment =
        """#version 300 es
precision highp float;
in vec2 vUv;
uniform sampler2D uScene;
uniform sampler2D uBloom0;
uniform sampler2D uBloom1;
uniform sampler2D uBloom2;
uniform float uBoost;
uniform float uHitFlash;
// Zwei heiße Geschosskerne in Bildschirmkoordinaten, dann Farbe und Seite
// der Reflexion im Kanzelglas. Nullradius schaltet die Verzerrung aus.
uniform vec4 uWeapon[3];
uniform bool uHdr;
out vec4 outColor;
        """ + displayTransform + """
float edgeLuma(vec3 rgb) {
    return sqrt(max(0.0, dot(rgb, vec3(0.2126, 0.7152, 0.0722))));
}
// The scene texture is single-sampled. Soften diagonal stair steps during the
// existing composite pass, keeping isolated stars and straight panel seams crisp.
vec3 resolveEdge(vec3 center, vec2 uv) {
    float luma = edgeLuma(center);
    if (fwidth(luma) < max(0.028, 0.10*luma)) return center;
    vec2 px = 1.0 / vec2(textureSize(uScene, 0));
    float left  = edgeLuma(texture(uScene, uv - vec2(px.x, 0.0)).rgb);
    float right = edgeLuma(texture(uScene, uv + vec2(px.x, 0.0)).rgb);
    float down  = edgeLuma(texture(uScene, uv - vec2(0.0, px.y)).rgb);
    float up    = edgeLuma(texture(uScene, uv + vec2(0.0, px.y)).rgb);
    vec2 slope = vec2(right-left, up-down);
    float major = max(abs(slope.x), abs(slope.y));
    float minor = min(abs(slope.x), abs(slope.y));
    if (minor < max(0.035, 0.28*major)) return center;
    vec2 stepUV = slope * (0.48/major) * px;
    return 0.5 * (texture(uScene, uv-stepUV).rgb + texture(uScene, uv+stepUV).rgb);
}
vec2 shimmer(vec4 source) {
    if (source.z <= 0.0) return vec2(0.0);
    vec2 resolution = vec2(textureSize(uScene, 0));
    vec2 delta = (vUv-source.xy)*resolution/source.z;
    float d2 = dot(delta, delta);
    if (d2 >= 1.0) return vec2(0.0);
    float wave = sin(17.0*d2 - source.w + 2.2*sin(6.0*delta.y + source.w*0.47));
    return delta * (1.0-d2) * wave * min(6.0, source.z*0.14)/resolution;
}
void main() {
    vec2 centered = vUv - 0.5;
    float r2 = dot(centered, centered);
    float chroma = uBoost * 0.009 * r2;
    vec2 dir = centered * chroma;
    vec2 uv = vUv + shimmer(uWeapon[0]) + shimmer(uWeapon[1]);
    vec3 scene = resolveEdge(texture(uScene, uv).rgb, uv);
    if (chroma > 0.0002) {
        scene.r = texture(uScene, uv + dir).r;
        scene.b = texture(uScene, uv - dir).b;
    }
    // Enger Saum, mittlerer Hof und weiter Schein aus drei Aufloesungsstufen.
    vec3 bloom = texture(uBloom0, vUv).rgb * 0.46
               + texture(uBloom1, vUv).rgb * 0.34
               + texture(uBloom2, vUv).rgb * 0.30;
    vec3 combined = scene + bloom * ((uHdr ? 0.32 : 0.58) + uBoost * 0.16);
    if (uWeapon[2].w > 0.0) {
        float side = centered.x < 0.0 ? mod(uWeapon[2].w, 2.0) : step(2.0, uWeapon[2].w);
        float edge = smoothstep(0.21, 0.49, abs(centered.x));
        float band = abs(centered.y + 0.36 - 0.91*centered.x*centered.x);
        combined += uWeapon[2].rgb * side * edge * (0.07*exp(-band*9.0) + 0.065*exp(-band*95.0));
    }
    float vignette = 1.0 - (0.14 + uBoost * 0.30) * r2;
    combined *= vignette;
    float edgeMask = smoothstep(0.14, 0.48, r2);
    combined = mix(combined, combined + vec3(0.55, 0.06, 0.04), clamp(uHitFlash, 0.0, 1.0) * edgeMask * 0.65);
    vec3 display = uHdr ? displayColor(combined)
                        : combined / (1.0 + max(combined - 0.85, 0.0) * 0.45);
    // Dither von +-0.5 Ausgabestufen: bricht Farbbaender, bleibt aber unsichtbar.
    float dither = fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715))));
    outColor = vec4(clamp(display + (dither - 0.5) / 255.0, 0.0, 1.0), 1.0);
}
"""

// -------------------------------------------------------------------------------------
//  Lichter
// -------------------------------------------------------------------------------------

[<RequireQualifiedAccess>]
module Lights =
    /// Aktive Punktlichter pro Frame, solange niemand setBudget aufruft (Stufe "Hoch").
    [<Literal>]
    let DefaultBudget = 16

    let create () : Lights =
        let f32 (n: int) = JS.Constructors.Float32Array.Create n
        let sunDir = f32 3
        sunDir.[1] <- 1.0f
        let sunColor = f32 3
        sunColor.[0] <- 1.0f
        sunColor.[1] <- 1.0f
        sunColor.[2] <- 1.0f

        { SunDirection = sunDir
          SunColor = sunColor
          Ambient = f32 3
          SkySh = f32 12
          PointPosRange = f32 (Layout.MaxPointLights * 4)
          PointColor = f32 (Layout.MaxPointLights * 4)
          PointCount = 0
          CandidatePosRange = f32 (LightSelection.Capacity * LightSelection.Stride)
          CandidateColor = f32 (LightSelection.Capacity * LightSelection.Stride)
          CandidateCount = 0
          Budget = DefaultBudget
          Scores = Array.zeroCreate LightSelection.Capacity
          Order = Array.zeroCreate LightSelection.Capacity }

    /// Richtung ZUR Sonne (wird normalisiert) und ihre Farbe/Intensitaet.
    let setSun (l: Lights) (dx: float) (dy: float) (dz: float) (r: float) (g: float) (b: float) =
        let len = sqrt (dx * dx + dy * dy + dz * dz)
        let inv = if len > 1e-12 then 1.0 / len else 0.0
        l.SunDirection.[0] <- float32 (dx * inv)
        l.SunDirection.[1] <- float32 (dy * inv)
        l.SunDirection.[2] <- float32 (dz * inv)
        l.SunColor.[0] <- float32 r
        l.SunColor.[1] <- float32 g
        l.SunColor.[2] <- float32 b

    /// Himmelslicht als L1-Koeffizienten (12 Werte: Konstante, x, y, z je RGB), siehe SkyLight.
    let setSky (l: Lights) (coefficients: float[]) =
        for i in 0 .. 11 do
            l.SkySh.[i] <- float32 coefficients.[i]

    /// Flacher Sektorwert (Nebel, Saum). Setzt zugleich ein Standard-Himmelslicht wie vor
    /// dem Himmelslicht: oben heller als unten, dazu ein kuehler Fuelllicht-Anteil von
    /// links vorn. SkyLight.apply ersetzt es durch den Himmel des Sektors.
    let setAmbient (l: Lights) (r: float) (g: float) (b: float) =
        l.Ambient.[0] <- float32 r
        l.Ambient.[1] <- float32 g
        l.Ambient.[2] <- float32 b
        let ambient = [| r; g; b |]
        let low = [| 0.55; 0.66; 0.86 |]
        let high = [| 1.15; 1.28; 1.45 |]
        let cool = [| 0.08; 0.20; 0.27 |]
        let lift = [| 0.02; 0.05; 0.07 |]
        let dirLen = sqrt (0.8 * 0.8 + 0.3 * 0.3 + 0.4 * 0.4)
        let dir = [| -0.8 / dirLen; 0.3 / dirLen; -0.4 / dirLen |]
        for c in 0 .. 2 do
            let fill = cool.[c] * 0.55 + (ambient.[c] * 0.95 + lift.[c]) * 0.45
            // Ein geklemmter Kosinus hat die L1-Anteile 1/4 (konstant) und 1/2 (Richtung).
            l.SkySh.[c] <- float32 (ambient.[c] * 0.5 * (low.[c] + high.[c]) + fill * 0.25)
            l.SkySh.[3 + c] <- float32 (fill * 0.5 * dir.[0])
            l.SkySh.[6 + c] <- float32 (ambient.[c] * 0.5 * (high.[c] - low.[c]) + fill * 0.5 * dir.[1])
            l.SkySh.[9 + c] <- float32 (fill * 0.5 * dir.[2])

    /// Hoechstzahl aktiver Punktlichter ab dem naechsten Frame (0 .. Layout.MaxPointLights).
    let setBudget (l: Lights) (n: int) =
        l.Budget <- System.Math.Max(0, System.Math.Min(Layout.MaxPointLights, n))

    /// Entfernt alle Point Lights (einmal pro Frame vor addPoint aufrufen).
    let inline clearPoints (l: Lights) =
        l.CandidateCount <- 0
        l.PointCount <- 0

    /// Meldet ein Point Light fuer diesen Frame. Welche Lichter der Shader bekommt,
    /// entscheidet select nach Wichtigkeit; die Reihenfolge der Aufrufe spielt keine Rolle.
    /// Sind alle Kandidatenplaetze belegt, ersetzt ein staerkeres Licht das schwaechste.
    let addPoint
        (l: Lights)
        (x: float)
        (y: float)
        (z: float)
        (range: float)
        (r: float)
        (g: float)
        (b: float)
        (intensity: float)
        =
        if range > 0.0 && intensity > 0.0 then
            let mutable slot = -1

            if l.CandidateCount < LightSelection.Capacity then
                slot <- l.CandidateCount
                l.CandidateCount <- l.CandidateCount + 1
            else
                let mutable weakest = LightSelection.power r g b * intensity * range

                for i in 0 .. LightSelection.Capacity - 1 do
                    let o = i * LightSelection.Stride
                    let s =
                        LightSelection.power (float l.CandidateColor.[o]) (float l.CandidateColor.[o + 1]) (float l.CandidateColor.[o + 2])
                        * float l.CandidatePosRange.[o + 3]
                    if s < weakest then
                        weakest <- s
                        slot <- i

            if slot >= 0 then
                let o = slot * LightSelection.Stride
                l.CandidatePosRange.[o] <- float32 x
                l.CandidatePosRange.[o + 1] <- float32 y
                l.CandidatePosRange.[o + 2] <- float32 z
                l.CandidatePosRange.[o + 3] <- float32 range
                l.CandidateColor.[o] <- float32 (r * intensity)
                l.CandidateColor.[o + 1] <- float32 (g * intensity)
                l.CandidateColor.[o + 2] <- float32 (b * intensity)
                l.CandidateColor.[o + 3] <- 0.0f

    /// Uebernimmt die nach LightSelection wichtigsten Kandidaten (hoechstens Budget) in die
    /// Shader-Puffer. Laeuft in beginFrame mit der Kameraposition.
    let select (l: Lights) (cx: float) (cy: float) (cz: float) =
        let n = LightSelection.selectInto l.CandidatePosRange l.CandidateColor l.CandidateCount cx cy cz l.Budget l.Scores l.Order

        for k in 0 .. n - 1 do
            let src = l.Order.[k] * LightSelection.Stride
            let dst = k * 4

            for c in 0 .. 3 do
                l.PointPosRange.[dst + c] <- l.CandidatePosRange.[src + c]
                l.PointColor.[dst + c] <- l.CandidateColor.[src + c]

        l.PointCount <- n

// -------------------------------------------------------------------------------------
//  Instanz-Batches
// -------------------------------------------------------------------------------------

[<RequireQualifiedAccess>]
module InstanceBatch =

    /// Verwirft alle Instanzen des letzten Frames (Speicher bleibt erhalten).
    let inline clear (batch: InstanceBatch) =
        batch.Count <- 0
        batch.NeedsUpload <- true

    /// Schreibt eine Instanz aus reinen Skalaren - der allokationsfreie Pfad fuer
    /// Pools und Schleifen. Ist der Batch voll, wird die Instanz verworfen.
    let pushTRS
        (batch: InstanceBatch)
        (px: float)
        (py: float)
        (pz: float)
        (qx: float)
        (qy: float)
        (qz: float)
        (qw: float)
        (sx: float)
        (sy: float)
        (sz: float)
        (r: float)
        (g: float)
        (b: float)
        (emissive: float)
        =
        if batch.Count < batch.Capacity then
            let o = batch.Count * Layout.InstanceFloats
            let d = batch.Data
            Mat4.composeTRS d o px py pz qx qy qz qw sx sy sz
            d.[o + 16] <- float32 r
            d.[o + 17] <- float32 g
            d.[o + 18] <- float32 b
            d.[o + 19] <- float32 emissive
            batch.Count <- batch.Count + 1
            batch.NeedsUpload <- true

    /// Schreibt eine Instanz aus Vec3/Quat (bequem fuer Einzelobjekte wie Schiffe).
    let push
        (batch: InstanceBatch)
        (position: Vec3)
        (rotation: Quat)
        (scale: Vec3)
        (r: float)
        (g: float)
        (b: float)
        (emissive: float)
        =
        pushTRS
            batch
            position.X
            position.Y
            position.Z
            rotation.X
            rotation.Y
            rotation.Z
            rotation.W
            scale.X
            scale.Y
            scale.Z
            r
            g
            b
            emissive

    /// Schreibt eine Instanz mit fertiger Modellmatrix.
    let pushMatrix (batch: InstanceBatch) (model: Mat4) (r: float) (g: float) (b: float) (emissive: float) =
        if batch.Count < batch.Capacity then
            let o = batch.Count * Layout.InstanceFloats
            let d = batch.Data
            let m = model.Data

            for i in 0..15 do
                d.[o + i] <- m.[i]

            d.[o + 16] <- float32 r
            d.[o + 17] <- float32 g
            d.[o + 18] <- float32 b
            d.[o + 19] <- float32 emissive
            batch.Count <- batch.Count + 1
            batch.NeedsUpload <- true

// -------------------------------------------------------------------------------------
//  Renderer
// -------------------------------------------------------------------------------------

[<RequireQualifiedAccess>]
module Renderer =

    let private compileShader (gl: WebGL2RenderingContext) (kind: float) (label: string) (source: string) : WebGLShader =
        let shader = gl.createShader kind
        gl.shaderSource (shader, source)
        gl.compileShader shader

        if not (unbox<bool> (gl.getShaderParameter (shader, gl.COMPILE_STATUS))) then
            let log = gl.getShaderInfoLog shader
            gl.deleteShader shader
            failwith ("Shader-Kompilierung fehlgeschlagen (" + label + "):\n" + log)

        shader

    let linkProgram (gl: WebGL2RenderingContext) (vertexSource: string) (fragmentSource: string) : WebGLProgram =
        let vs = compileShader gl gl.VERTEX_SHADER "Vertex" vertexSource
        let fs = compileShader gl gl.FRAGMENT_SHADER "Fragment" fragmentSource
        let program = gl.createProgram ()
        gl.attachShader (program, vs)
        gl.attachShader (program, fs)
        gl.linkProgram program
        // Nach dem Linken werden die Shader-Objekte nicht mehr gebraucht.
        gl.deleteShader vs
        gl.deleteShader fs

        if not (unbox<bool> (gl.getProgramParameter (program, gl.LINK_STATUS))) then
            let log = gl.getProgramInfoLog program
            gl.deleteProgram program
            failwith ("Shader-Programm konnte nicht gelinkt werden:\n" + log)

        program

    let private createColorTarget (gl: WebGL2RenderingContext) =
        let tex = gl.createTexture ()
        gl.bindTexture (gl.TEXTURE_2D, tex)
        gl.texParameteri (gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR)
        gl.texParameteri (gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR)
        gl.texParameteri (gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE)
        gl.texParameteri (gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE)
        gl.allocRgbaTexture (1, 1)
        let fbo = gl.createFramebuffer ()
        gl.bindFramebuffer (gl.FRAMEBUFFER, fbo)
        gl.framebufferTexture2D (gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, tex, 0.0)
        fbo, tex

    let private createPostProcess (gl: WebGL2RenderingContext) : PostProcess =
        let vao = gl.createVertexArray ()
        let sceneFbo, sceneTex = createColorTarget gl
        let sceneDepth = gl.createRenderbuffer ()
        gl.bindRenderbuffer (gl.RENDERBUFFER, sceneDepth)
        gl.allocDepth24 (1, 1)
        gl.bindFramebuffer (gl.FRAMEBUFFER, sceneFbo)
        gl.framebufferRenderbuffer (gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, sceneDepth)
        let bloomA = Array.init Layout.MaxBloomLevels (fun _ -> createColorTarget gl)
        let bloomB = Array.init Layout.MaxBloomLevels (fun _ -> createColorTarget gl)
        // Nicht aktive Composite-Eingänge lesen transparentes Schwarz (WebGL null-init).
        let blackFbo, blackTex = createColorTarget gl
        gl.deleteFramebuffer blackFbo
        // Multisample-Ziel: Speicher folgt in resizePostProcess.
        let msaaFbo = gl.createFramebuffer ()
        let msaaColor = gl.createRenderbuffer ()
        let msaaDepth = gl.createRenderbuffer ()
        let samples = min 4 (gl.maxSamples ())
        gl.bindFramebuffer (gl.FRAMEBUFFER, unbox null)
        gl.bindRenderbuffer (gl.RENDERBUFFER, unbox null)
        gl.bindTexture (gl.TEXTURE_2D, unbox null)

        let brightProg = linkProgram gl Shaders.postVertex Shaders.brightFragment
        let blurProg = linkProgram gl Shaders.postVertex Shaders.blurFragment
        let compProg = linkProgram gl Shaders.postVertex Shaders.compositeFragment
        { Vao = vao
          SceneFbo = sceneFbo
          SceneTex = sceneTex
          SceneDepth = sceneDepth
          MsaaFbo = msaaFbo
          MsaaColor = msaaColor
          MsaaDepth = msaaDepth
          MsaaSamples = samples
          Msaa = false
          MsaaAllowed = true
          BloomLevels = Layout.MaxBloomLevels
          BlackTex = blackTex
          NeedsResize = true
          BloomFboA = bloomA |> Array.map fst
          BloomTexA = bloomA |> Array.map snd
          BloomFboB = bloomB |> Array.map fst
          BloomTexB = bloomB |> Array.map snd
          BrightProg = brightProg
          UBrightScene = gl.getUniformLocation (brightProg, "uScene")
          UBrightHdr = gl.getUniformLocation (brightProg, "uHdr")
          BlurProg = blurProg
          UBlurTex = gl.getUniformLocation (blurProg, "uTex")
          UBlurDir = gl.getUniformLocation (blurProg, "uDir")
          CompositeProg = compProg
          UCompScene = gl.getUniformLocation (compProg, "uScene")
          UCompBloom = Array.init Layout.MaxBloomLevels (fun i -> gl.getUniformLocation (compProg, "uBloom" + string i))
          UCompBoost = gl.getUniformLocation (compProg, "uBoost")
          UCompHit = gl.getUniformLocation (compProg, "uHitFlash")
          UCompWeapon = gl.getUniformLocation (compProg, "uWeapon[0]")
          Weapon = JS.Constructors.Float32Array.Create 12
          UCompHdr = gl.getUniformLocation (compProg, "uHdr")
          SupportsHdr = not (isNull (gl.getExtension "EXT_color_buffer_float"))
          Hdr = false
          BoostEffect = 0.0
          HitEffect = 0.0
          BloomW = Array.create Layout.MaxBloomLevels 1
          BloomH = Array.create Layout.MaxBloomLevels 1
          Ready = false }

    let private resizePostProcess (gl: WebGL2RenderingContext) (post: PostProcess) (width: int) (height: int) =
        for level in 0 .. post.BloomLevels - 1 do
            post.BloomW.[level] <- max 1 (width / (4 <<< level))
            post.BloomH.[level] <- max 1 (height / (4 <<< level))
        gl.bindRenderbuffer (gl.RENDERBUFFER, post.SceneDepth)
        gl.allocDepth24 (width, height)
        let depthReady = gl.getError () = gl.NO_ERROR
        gl.bindRenderbuffer (gl.RENDERBUFFER, unbox null)
        let allocate hdr tex fbo w h =
            gl.bindTexture (gl.TEXTURE_2D, tex)
            if hdr then gl.allocHalfFloatTexture (w, h) else gl.allocRgbaTexture (w, h)
            gl.bindFramebuffer (gl.FRAMEBUFFER, fbo)
            gl.getError () = gl.NO_ERROR && gl.checkFramebufferStatus gl.FRAMEBUFFER = gl.FRAMEBUFFER_COMPLETE
        let allocateTargets hdr =
            let mutable ok = allocate hdr post.SceneTex post.SceneFbo width height
            for level in 0 .. post.BloomLevels - 1 do
                ok <- ok
                      && allocate hdr post.BloomTexA.[level] post.BloomFboA.[level] post.BloomW.[level] post.BloomH.[level]
                      && allocate hdr post.BloomTexB.[level] post.BloomFboB.[level] post.BloomW.[level] post.BloomH.[level]
            ok
        // An advertised format can still fail at this resolution. Commit a mode
        // only after all its attachments are usable, including on later resizes.
        post.Hdr <- depthReady && post.SupportsHdr && allocateTargets true
        post.Ready <- post.Hdr || (depthReady && allocateTargets false)

        // Echte Kantenglaettung: Die Szene entsteht in einem Multisample-Ziel und wird
        // vor dem Post-Processing nach SceneTex aufgeloest. Schlaegt die Anlage fehl,
        // zeichnet der Renderer wie bisher direkt nach SceneFbo.
        post.Msaa <- false
        if post.Ready && post.MsaaAllowed && post.MsaaSamples > 1 then
            gl.bindRenderbuffer (gl.RENDERBUFFER, post.MsaaColor)
            gl.allocMsaaColor (post.MsaaSamples, post.Hdr, width, height)
            gl.bindRenderbuffer (gl.RENDERBUFFER, post.MsaaDepth)
            gl.allocMsaaDepth (post.MsaaSamples, width, height)
            gl.bindRenderbuffer (gl.RENDERBUFFER, unbox null)
            gl.bindFramebuffer (gl.FRAMEBUFFER, post.MsaaFbo)
            gl.framebufferRenderbuffer (gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.RENDERBUFFER, post.MsaaColor)
            gl.framebufferRenderbuffer (gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, post.MsaaDepth)
            post.Msaa <- gl.getError () = gl.NO_ERROR && gl.checkFramebufferStatus gl.FRAMEBUFFER = gl.FRAMEBUFFER_COMPLETE
        gl.bindTexture (gl.TEXTURE_2D, unbox null)
        gl.bindFramebuffer (gl.FRAMEBUFFER, unbox null)

    /// Initialisiert WebGL2 auf dem Canvas, kompiliert die Shader und setzt den
    /// festen GL-Zustand. Wirft eine Exception mit Klartext, wenn WebGL2 fehlt.
    let create (canvas: HTMLCanvasElement) : Renderer =
        let attributes =
            JsInterop.createObj
                [ // Geglaettet wird im Offscreen-Ziel; der Canvas zeigt nur das fertige Bild.
                  "antialias", box false
                  "alpha", box false
                  "depth", box true
                  "stencil", box false
                  "powerPreference", box "high-performance" ]

        let context = canvas.getContext ("webgl2", attributes)

        if isNull context then
            failwith "WebGL2 wird von diesem Browser bzw. dieser Grafikkarte nicht unterstuetzt."

        let gl = unbox<WebGL2RenderingContext> context
        let program = linkProgram gl Shaders.vertex Shaders.fragment
        let uniform (name: string) = gl.getUniformLocation (program, name)

        gl.enable gl.DEPTH_TEST
        gl.depthFunc gl.LEQUAL
        gl.enable gl.CULL_FACE
        gl.cullFace gl.BACK
        gl.frontFace gl.CCW
        gl.disable gl.BLEND

        // Schattenkarte: eine Tiefentextur, die der Hauptshader ueber sampler2DShadow liest.
        let shadowProgram = linkProgram gl Shaders.shadowVertex Shaders.shadowFragment
        let shadowTex = gl.createTexture ()
        gl.activeTexture (gl.TEXTURE0 + float Layout.ShadowUnit)
        gl.bindTexture (gl.TEXTURE_2D, shadowTex)
        gl.texParameteri (gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR)
        gl.texParameteri (gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR)
        gl.texParameteri (gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE)
        gl.texParameteri (gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE)
        let initial = GraphicsQuality.preset GraphicsQuality.High
        gl.allocShadowTexture initial.ShadowSize
        let shadowFbo = gl.createFramebuffer ()
        gl.bindFramebuffer (gl.FRAMEBUFFER, shadowFbo)
        gl.framebufferTexture2D (gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, shadowTex, 0.0)
        gl.depthOnlyTarget ()
        let shadowSupported = gl.checkFramebufferStatus gl.FRAMEBUFFER = gl.FRAMEBUFFER_COMPLETE
        gl.bindFramebuffer (gl.FRAMEBUFFER, unbox null)
        gl.activeTexture gl.TEXTURE0
        // Der Sampler zeigt dauerhaft auf die Einheit der Schattenkarte.
        gl.useProgram program
        gl.uniform1i (uniform "uShadowMap", float Layout.ShadowUnit)

        let clearColor = JS.Constructors.Float32Array.Create 3
        clearColor.[0] <- 0.004f
        clearColor.[1] <- 0.006f
        clearColor.[2] <- 0.016f
        let post = createPostProcess gl

        { Canvas = canvas
          Gl = gl
          Program = program
          UViewProj = uniform "uViewProj"
          UCameraPos = uniform "uCameraPos"
          UVeil = uniform "uVeil"
          VeilDensity = 0.
          UHaze = uniform "uHaze"
          HazeNear = 700.
          HazeFar = 2600.
          USunDir = uniform "uSunDir"
          USunColor = uniform "uSunColor"
          UAmbient = uniform "uAmbient"
          UPointCount = uniform "uPointCount"
          UPointPosRange = uniform "uPointPosRange[0]"
          UPointColor = uniform "uPointColor[0]"
          UShininess = uniform "uShininess"
          USpecular = uniform "uSpecular"
          UMaterial = uniform "uMaterial"
          USweep = uniform "uSweep"
          UTime = uniform "uTime"
          USkySh = uniform "uSkySh[0]"
          UHdr = uniform "uHdr"
          UShadowMatrix = uniform "uShadowMatrix"
          UShadowStrength = uniform "uShadowStrength"
          UShadowOffset = uniform "uShadowOffset"
          ShadowProgram = shadowProgram
          UShadowLight = gl.getUniformLocation (shadowProgram, "uLight")
          ShadowFbo = shadowFbo
          ShadowTex = shadowTex
          ShadowMatrix = Mat4.create ()
          ShadowSupported = shadowSupported
          ShadowSize = initial.ShadowSize
          ShadowsOn = shadowSupported
          Lights = Lights.create ()
          ViewProj = Mat4.create ()
          SkyView = Mat4.create ()
          SkyViewProj = Mat4.create ()
          CameraPos = JS.Constructors.Float32Array.Create 3
          ClearColor = clearColor
          Width = 0
          Height = 0
          PixelRatio = 1.0
          RenderScale = initial.RenderScale
          DprLimit = initial.DprLimit
          MaxTargetSize = min (unbox<float> (gl.getParameter gl.MAX_TEXTURE_SIZE)) (unbox<float> (gl.getParameter gl.MAX_RENDERBUFFER_SIZE))
          BlendState = 0
          ViewProjState = 0
          DrawCalls = 0
          InstancesDrawn = 0
          Post = post }

    /// Laedt Geometrie in statische GPU-Buffer. Nur beim Setup aufrufen.
    let createMesh (renderer: Renderer) (data: MeshData) : Mesh =
        let gl = renderer.Gl
        // Kein VAO gebunden lassen, damit der ELEMENT_ARRAY_BUFFER-Bind unten
        // nicht versehentlich den Zustand eines fremden VAOs veraendert.
        gl.bindVertexArray (unbox null)

        let vbo = gl.createBuffer ()
        gl.bindBuffer (gl.ARRAY_BUFFER, vbo)
        gl.bufferData (gl.ARRAY_BUFFER, U3.Case2(unbox<JS.ArrayBufferView> data.Vertices), gl.STATIC_DRAW)

        let ibo = gl.createBuffer ()
        gl.bindBuffer (gl.ELEMENT_ARRAY_BUFFER, ibo)
        gl.bufferData (gl.ELEMENT_ARRAY_BUFFER, U3.Case2(unbox<JS.ArrayBufferView> data.Indices), gl.STATIC_DRAW)

        { VertexBuffer = vbo
          IndexBuffer = ibo
          IndexCount = data.Indices.length }

    /// Legt einen Batch fuer bis zu `capacity` Instanzen eines Meshes an
    /// (VAO + dynamischer Instanz-Buffer). Nur beim Setup aufrufen.
    let createBatch (renderer: Renderer) (mesh: Mesh) (capacity: int) (blend: BlendMode) : InstanceBatch =
        let gl = renderer.Gl
        let floatBytes = 4
        let vertexStride = float (Layout.VertexFloats * floatBytes)
        let instanceStride = float (Layout.InstanceFloats * floatBytes)

        let vao = gl.createVertexArray ()
        gl.bindVertexArray vao

        // Pro-Vertex-Attribute aus dem Mesh
        gl.bindBuffer (gl.ARRAY_BUFFER, mesh.VertexBuffer)
        gl.enableVertexAttribArray 0.0
        gl.vertexAttribPointer (0.0, 3.0, gl.FLOAT, false, vertexStride, 0.0)
        gl.enableVertexAttribArray 1.0
        gl.vertexAttribPointer (1.0, 3.0, gl.FLOAT, false, vertexStride, float (3 * floatBytes))
        gl.enableVertexAttribArray 2.0

        gl.vertexAttribPointer (
            2.0,
            4.0,
            gl.FLOAT,
            false,
            vertexStride,
            float (Layout.VertexColorOffset * floatBytes)
        )
        // Der Index-Buffer gehoert zum VAO-Zustand.
        gl.bindBuffer (gl.ELEMENT_ARRAY_BUFFER, mesh.IndexBuffer)

        // Pro-Instanz-Attribute: eine mat4 belegt vier aufeinanderfolgende Locations.
        let instanceBuffer = gl.createBuffer ()
        gl.bindBuffer (gl.ARRAY_BUFFER, instanceBuffer)
        gl.bufferData (gl.ARRAY_BUFFER, U3.Case1(float capacity * instanceStride), gl.DYNAMIC_DRAW)

        for column in 0..3 do
            let location = float (3 + column)
            gl.enableVertexAttribArray location
            gl.vertexAttribPointer (location, 4.0, gl.FLOAT, false, instanceStride, float (column * 4 * floatBytes))
            gl.vertexAttribDivisor (location, 1.0)

        gl.enableVertexAttribArray 7.0

        gl.vertexAttribPointer (
            7.0,
            4.0,
            gl.FLOAT,
            false,
            instanceStride,
            float (Layout.InstanceColorOffset * floatBytes)
        )

        gl.vertexAttribDivisor (7.0, 1.0)

        gl.bindVertexArray (unbox null)
        gl.bindBuffer (gl.ARRAY_BUFFER, unbox null)

        { Mesh = mesh
          Vao = vao
          InstanceBuffer = instanceBuffer
          Data = JS.Constructors.Float32Array.Create(capacity * Layout.InstanceFloats)
          Capacity = capacity
          Blend = blend
          Count = 0
          NeedsUpload = true
          CameraRelative = false
          Shininess = 48.0
          Specular = 0.5
          Material = 0.0 }

    /// Gleicht den Drawing Buffer an CSS-Groesse, Gerät und aktuelle Renderskala an.
    /// Liefert true, wenn sich die Groesse geaendert hat. Pro Frame aufrufbar.
    let resize (renderer: Renderer) : bool =
        let cssWidth = renderer.Canvas.clientWidth
        let cssHeight = renderer.Canvas.clientHeight
        let targetRatio = min (max 1.0 window.devicePixelRatio) renderer.DprLimit * renderer.RenderScale
        let ratio = min targetRatio (renderer.MaxTargetSize / max 1.0 (max cssWidth cssHeight))
        let width = max 1 (int (cssWidth * ratio))
        let height = max 1 (int (cssHeight * ratio))
        renderer.PixelRatio <- ratio

        let resized = width <> renderer.Width || height <> renderer.Height
        if resized then
            renderer.Canvas.width <- float width
            renderer.Canvas.height <- float height
            renderer.Width <- width
            renderer.Height <- height
        if resized || renderer.Post.NeedsResize then
            resizePostProcess renderer.Gl renderer.Post width height
            renderer.Post.NeedsResize <- false
        resized

    /// Seitenverhaeltnis des Drawing Buffers.
    let inline aspect (renderer: Renderer) =
        float renderer.Width / float renderer.Height

    /// Uhr der Plasmaadern. Sie läuft auch in Menüs weiter und berührt die Simulation nicht.
    [<Emit("performance.now() / 1000 % 1800")>]
    let private flowTime () : float = jsNative

    /// Beginnt einen Frame: Viewport, Clear, Kamera- und Licht-Uniforms.
    let beginFrame (renderer: Renderer) (view: Mat4) (projection: Mat4) (cameraPosition: Vec3) =
        let gl = renderer.Gl
        let lights = renderer.Lights
        renderer.DrawCalls <- 0
        renderer.InstancesDrawn <- 0

        if renderer.Post.Ready then
            gl.bindFramebuffer (gl.FRAMEBUFFER, (if renderer.Post.Msaa then renderer.Post.MsaaFbo else renderer.Post.SceneFbo))
        else
            gl.bindFramebuffer (gl.FRAMEBUFFER, unbox null)

        // Deckenden Zustand herstellen - depthMask muss vor dem Clear aktiv sein,
        // sonst wird der Tiefenpuffer nicht geloescht.
        gl.disable gl.BLEND
        gl.depthMask true
        renderer.BlendState <- 0

        gl.viewport (0.0, 0.0, float renderer.Width, float renderer.Height)

        gl.clearColor (
            float renderer.ClearColor.[0],
            float renderer.ClearColor.[1],
            float renderer.ClearColor.[2],
            1.0
        )

        gl.clear (gl.COLOR_BUFFER_BIT + gl.DEPTH_BUFFER_BIT)

        Mat4.multiply renderer.ViewProj projection view
        Vec3.writeTo renderer.CameraPos 0 cameraPosition

        // Kamerarelative Variante: dieselbe Blickrichtung, aber ohne Translation.
        Mat4.copy renderer.SkyView view
        let skyView = renderer.SkyView.Data
        skyView.[12] <- 0.0f
        skyView.[13] <- 0.0f
        skyView.[14] <- 0.0f
        Mat4.multiply renderer.SkyViewProj projection renderer.SkyView

        gl.useProgram renderer.Program
        gl.uniform1i (renderer.UHdr, if renderer.Post.Hdr then 1.0 else 0.0)
        gl.uniformMatrix4fv (renderer.UViewProj, false, renderer.ViewProj.Data)
        renderer.ViewProjState <- 0
        gl.uniform3fv (renderer.UCameraPos, renderer.CameraPos)
        gl.uniform1f (renderer.UVeil, renderer.VeilDensity)
        gl.uniform1f (renderer.UTime, flowTime ())
        gl.uniform2f (renderer.UHaze, renderer.HazeNear, renderer.HazeFar)
        gl.uniform3fv (renderer.USunDir, lights.SunDirection)
        gl.uniform3fv (renderer.USunColor, lights.SunColor)
        gl.uniform3fv (renderer.UAmbient, lights.Ambient)
        gl.uniform3fv (renderer.USkySh, lights.SkySh)
        // Die wichtigsten gemeldeten Punktlichter aus Sicht dieser Kamera.
        Lights.select lights cameraPosition.X cameraPosition.Y cameraPosition.Z
        gl.uniform1i (renderer.UPointCount, float lights.PointCount)
        gl.uniform4fv (renderer.UPointPosRange, lights.PointPosRange)
        gl.uniform4fv (renderer.UPointColor, lights.PointColor)

    /// Laedt geaenderte Instanzdaten hoch und setzt den Draw-Call ab (Haupt- und Schatten-Pass).
    let private drawInstances (renderer: Renderer) (batch: InstanceBatch) =
        let gl = renderer.Gl
        gl.bindVertexArray batch.Vao

        if batch.NeedsUpload then
            gl.bindBuffer (gl.ARRAY_BUFFER, batch.InstanceBuffer)

            // Nur den tatsaechlich benutzten Teil des Instanz-Buffers hochladen.
            gl.bufferSubDataRange (
                gl.ARRAY_BUFFER,
                0.0,
                batch.Data,
                0.0,
                float (batch.Count * Layout.InstanceFloats)
            )

            batch.NeedsUpload <- false

        gl.drawElementsInstanced (
            gl.TRIANGLES,
            float batch.Mesh.IndexCount,
            gl.UNSIGNED_SHORT,
            0.0,
            float batch.Count
        )

        renderer.DrawCalls <- renderer.DrawCalls + 1

    /// Zeichnet alle Instanzen eines Batches in EINEM Draw-Call.
    /// Reihenfolge im Frame: erst alle Opaque-Batches, dann die Additive-Batches.
    let draw (renderer: Renderer) (batch: InstanceBatch) =
        if batch.Count > 0 then
            let gl = renderer.Gl

            match batch.Blend with
            | Opaque ->
                if renderer.BlendState <> 0 then
                    gl.disable gl.BLEND
                    gl.depthMask true
                    renderer.BlendState <- 0
            | Additive ->
                if renderer.BlendState <> 1 then
                    gl.enable gl.BLEND
                    gl.blendFunc (gl.ONE, gl.ONE)
                    gl.depthMask false
                    renderer.BlendState <- 1
            | Alpha ->
                if renderer.BlendState <> 2 then
                    gl.enable gl.BLEND
                    gl.blendFunc (gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA)
                    gl.depthMask false
                    renderer.BlendState <- 2

            if batch.CameraRelative then
                if renderer.ViewProjState <> 1 then
                    gl.uniformMatrix4fv (renderer.UViewProj, false, renderer.SkyViewProj.Data)
                    renderer.ViewProjState <- 1
            elif renderer.ViewProjState <> 0 then
                gl.uniformMatrix4fv (renderer.UViewProj, false, renderer.ViewProj.Data)
                renderer.ViewProjState <- 0

            gl.uniform1f (renderer.UShininess, batch.Shininess)
            gl.uniform1f (renderer.USpecular, batch.Specular)
            gl.uniform1f (renderer.UMaterial, batch.Material)

            drawInstances renderer batch
            renderer.InstancesDrawn <- renderer.InstancesDrawn + batch.Count

    /// Nur dieser Batch wird bis zur lokalen Z-Front mit leuchtendem Saum gezeichnet.
    let drawSweep (renderer: Renderer) batch front width =
        renderer.Gl.uniform2f (renderer.USweep, front, width)
        draw renderer batch
        renderer.Gl.uniform2f (renderer.USweep, 0.0, 0.0)

    /// Beginnt den Schatten-Pass: richtet die Sonnenmatrix auf `center` aus und bindet
    /// die Tiefenkarte. `radius` ist die halbe Kantenlaenge des beschatteten Bereichs:
    /// klein = scharfe Schatten am Schiff, gross = auch ein nahes Bauwerk liegt darin.
    /// Zwischen beginFrame und den Draw-Calls der Szene aufrufen, danach drawShadow
    /// fuer jeden Schattenwerfer und zum Schluss endShadows.
    let beginShadows (renderer: Renderer) (center: Vec3) (radius: float) =
        let gl = renderer.Gl
        let sun = renderer.Lights.SunDirection
        let lx = float sun.[0]
        let ly = float sun.[1]
        let lz = float sun.[2]
        // Rechts = Hilfsachse x Sonne, Oben = Sonne x Rechts: Rechts x Oben zeigt zur
        // Sonne, die Windungsrichtung der Dreiecke bleibt also erhalten.
        let ax, ay, az = if abs ly > 0.95 then 1.0, 0.0, 0.0 else 0.0, 1.0, 0.0
        let mutable rx = ay * lz - az * ly
        let mutable ry = az * lx - ax * lz
        let mutable rz = ax * ly - ay * lx
        let inv = 1.0 / sqrt (rx * rx + ry * ry + rz * rz)
        rx <- rx * inv
        ry <- ry * inv
        rz <- rz * inv
        let ux = ly * rz - lz * ry
        let uy = lz * rx - lx * rz
        let uz = lx * ry - ly * rx
        let depth = Layout.ShadowDepth
        // Mittelpunkt auf das Texelraster legen, sonst flimmern die Schattenkanten im Flug.
        let texel = 2.0 * radius / float renderer.ShadowSize
        let snap (v: float) = floor (v / texel) * texel
        let cr = snap (rx * center.X + ry * center.Y + rz * center.Z)
        let cu = snap (ux * center.X + uy * center.Y + uz * center.Z)
        let cl = lx * center.X + ly * center.Y + lz * center.Z
        let m = renderer.ShadowMatrix.Data
        m.[0] <- float32 (rx / radius)
        m.[4] <- float32 (ry / radius)
        m.[8] <- float32 (rz / radius)
        m.[12] <- float32 (-cr / radius)
        m.[1] <- float32 (ux / radius)
        m.[5] <- float32 (uy / radius)
        m.[9] <- float32 (uz / radius)
        m.[13] <- float32 (-cu / radius)
        // Tiefe waechst von der Sonne weg.
        m.[2] <- float32 (-lx / depth)
        m.[6] <- float32 (-ly / depth)
        m.[10] <- float32 (-lz / depth)
        m.[14] <- float32 (cl / depth)
        m.[3] <- 0.0f
        m.[7] <- 0.0f
        m.[11] <- 0.0f
        m.[15] <- 1.0f
        // Der Hauptshader ist hier noch aktiv (beginFrame).
        gl.uniform1f (renderer.UShadowOffset, System.Math.Max((if radius < 40.0 then 0.012 else 0.10), 1.3 * texel))

        if renderer.ShadowsOn then
            gl.bindFramebuffer (gl.FRAMEBUFFER, renderer.ShadowFbo)
            gl.viewport (0.0, 0.0, float renderer.ShadowSize, float renderer.ShadowSize)
            gl.disable gl.BLEND
            gl.depthMask true
            renderer.BlendState <- 0
            gl.clear gl.DEPTH_BUFFER_BIT
            gl.useProgram renderer.ShadowProgram
            gl.uniformMatrix4fv (renderer.UShadowLight, false, m)
            gl.enableDepthBias (2.0, 4.0)

    /// Zeichnet einen deckenden Batch in die Schattenkarte.
    let drawShadow (renderer: Renderer) (batch: InstanceBatch) =
        if renderer.ShadowsOn && batch.Count > 0 && not batch.CameraRelative then
            match batch.Blend with
            | Opaque -> drawInstances renderer batch
            | _ -> ()

    /// Beendet den Schatten-Pass und stellt Ziel, Viewport und Hauptshader wieder her.
    let endShadows (renderer: Renderer) =
        let gl = renderer.Gl

        if renderer.ShadowsOn then
            gl.disableDepthBias ()
            let post = renderer.Post

            if post.Ready then
                gl.bindFramebuffer (gl.FRAMEBUFFER, (if post.Msaa then post.MsaaFbo else post.SceneFbo))
            else
                gl.bindFramebuffer (gl.FRAMEBUFFER, unbox null)

            gl.viewport (0.0, 0.0, float renderer.Width, float renderer.Height)
            gl.useProgram renderer.Program

        gl.uniformMatrix4fv (renderer.UShadowMatrix, false, renderer.ShadowMatrix.Data)
        gl.uniform1f (renderer.UShadowStrength, (if renderer.ShadowsOn then 1.0 else 0.0))
        gl.activeTexture (gl.TEXTURE0 + float Layout.ShadowUnit)
        gl.bindTexture (gl.TEXTURE_2D, renderer.ShadowTex)
        gl.activeTexture gl.TEXTURE0

    let private setShadows (renderer: Renderer) enabled size =
        if renderer.ShadowsOn <> enabled || renderer.ShadowSize <> size then
            let gl = renderer.Gl
            gl.activeTexture (gl.TEXTURE0 + float Layout.ShadowUnit)
            gl.bindTexture (gl.TEXTURE_2D, renderer.ShadowTex)
            gl.bindFramebuffer (gl.FRAMEBUFFER, renderer.ShadowFbo)
            // texImage2D ersetzt den alten Speicher. Auch ohne Schatten braucht
            // sampler2DShadow eine vollständige Tiefentextur.
            gl.allocShadowTexture (if enabled then size else 1)
            let ready = gl.getError () = gl.NO_ERROR && gl.checkFramebufferStatus gl.FRAMEBUFFER = gl.FRAMEBUFFER_COMPLETE
            renderer.ShadowSupported <- ready
            renderer.ShadowsOn <- enabled && ready
            renderer.ShadowSize <- size
            if not ready then gl.allocShadowTexture 1
            gl.bindFramebuffer (gl.FRAMEBUFFER, unbox null)
            gl.activeTexture gl.TEXTURE0

    let toggleShadows (renderer: Renderer) : bool =
        setShadows renderer (not renderer.ShadowsOn) renderer.ShadowSize
        renderer.ShadowsOn

    let applyQuality (renderer: Renderer) (preset: GraphicsQuality.Preset) scale =
        let gl = renderer.Gl
        let post = renderer.Post
        renderer.RenderScale <- max 0.5 (min scale preset.RenderScale)
        renderer.DprLimit <- preset.DprLimit
        setShadows renderer preset.Shadows (min preset.ShadowSize (int renderer.MaxTargetSize))
        if preset.Msaa <> post.MsaaAllowed then
            post.MsaaAllowed <- preset.Msaa
            if preset.Msaa then
                post.MsaaFbo <- gl.createFramebuffer ()
                post.MsaaColor <- gl.createRenderbuffer ()
                post.MsaaDepth <- gl.createRenderbuffer ()
            else
                gl.deleteFramebuffer post.MsaaFbo
                gl.deleteRenderbuffer post.MsaaColor
                gl.deleteRenderbuffer post.MsaaDepth
                post.MsaaFbo <- unbox null
                post.MsaaColor <- unbox null
                post.MsaaDepth <- unbox null
                post.Msaa <- false
            post.NeedsResize <- true
        if preset.BloomLevels <> post.BloomLevels then
            let setLevels (fbos: WebGLFramebuffer[]) (textures: WebGLTexture[]) =
                for i in preset.BloomLevels .. post.BloomLevels - 1 do
                    gl.deleteFramebuffer fbos.[i]
                    gl.deleteTexture textures.[i]
                    fbos.[i] <- unbox null
                    textures.[i] <- unbox null
                for i in post.BloomLevels .. preset.BloomLevels - 1 do
                    let fbo, tex = createColorTarget gl
                    fbos.[i] <- fbo
                    textures.[i] <- tex
            setLevels post.BloomFboA post.BloomTexA
            setLevels post.BloomFboB post.BloomTexB
            gl.bindFramebuffer (gl.FRAMEBUFFER, unbox null)
            gl.bindTexture (gl.TEXTURE_2D, unbox null)
            post.BloomLevels <- preset.BloomLevels
            post.NeedsResize <- true

    /// Schliesst den Frame ab: MSAA aufloesen, Bright-Pass, dreistufige Bloom-Kette
    /// und Composite-Pass auf den Default-Framebuffer.
    let endFrame (renderer: Renderer) =
        let post = renderer.Post
        if post.Ready then
            let gl = renderer.Gl
            if post.Msaa then
                gl.resolveColor (post.MsaaFbo, post.SceneFbo, renderer.Width, renderer.Height)
            gl.disable gl.DEPTH_TEST
            gl.disable gl.CULL_FACE
            gl.disable gl.BLEND
            gl.depthMask false
            gl.bindVertexArray post.Vao
            gl.activeTexture gl.TEXTURE0

            // 1) Bright-Pass + 1/4-Downsample in die erste Stufe
            gl.bindFramebuffer (gl.FRAMEBUFFER, post.BloomFboA.[0])
            gl.viewport (0.0, 0.0, float post.BloomW.[0], float post.BloomH.[0])
            gl.useProgram post.BrightProg
            gl.bindTexture (gl.TEXTURE_2D, post.SceneTex)
            gl.uniform1i (post.UBrightScene, 0.0)
            gl.uniform1i (post.UBrightHdr, if post.Hdr then 1.0 else 0.0)
            gl.drawArrays (gl.TRIANGLES, 0.0, 3.0)

            // 2) Pro Stufe ein separierter Gauss. Der horizontale Durchgang liest ab der
            //    zweiten Stufe die fertige groessere Stufe und halbiert sie dabei.
            gl.useProgram post.BlurProg
            gl.uniform1i (post.UBlurTex, 0.0)
            for level in 0 .. post.BloomLevels - 1 do
                let dx = 1.0 / float post.BloomW.[level]
                let dy = 1.0 / float post.BloomH.[level]
                gl.viewport (0.0, 0.0, float post.BloomW.[level], float post.BloomH.[level])
                // Die erste Stufe traegt den harten Schwellwert des Bright-Pass und wird
                // zweimal geglaettet, damit duenne helle Kanten nicht als Bloecke durchschlagen.
                for round in 0 .. (if level = 0 then 1 else 0) do
                    gl.bindFramebuffer (gl.FRAMEBUFFER, post.BloomFboB.[level])
                    gl.bindTexture (gl.TEXTURE_2D, post.BloomTexA.[(if round = 0 then max 0 (level - 1) else level)])
                    gl.uniform2f (post.UBlurDir, dx, 0.0)
                    gl.drawArrays (gl.TRIANGLES, 0.0, 3.0)

                    gl.bindFramebuffer (gl.FRAMEBUFFER, post.BloomFboA.[level])
                    gl.bindTexture (gl.TEXTURE_2D, post.BloomTexB.[level])
                    gl.uniform2f (post.UBlurDir, 0.0, dy)
                    gl.drawArrays (gl.TRIANGLES, 0.0, 3.0)

            // 3) Composite auf den Default-Framebuffer
            gl.bindFramebuffer (gl.FRAMEBUFFER, unbox null)
            gl.viewport (0.0, 0.0, float renderer.Width, float renderer.Height)
            gl.useProgram post.CompositeProg
            gl.bindTexture (gl.TEXTURE_2D, post.SceneTex)
            gl.uniform1i (post.UCompScene, 0.0)
            for level in 0 .. Layout.MaxBloomLevels - 1 do
                gl.activeTexture (gl.TEXTURE1 + float level)
                gl.bindTexture (gl.TEXTURE_2D, (if level < post.BloomLevels then post.BloomTexA.[level] else post.BlackTex))
                gl.uniform1i (post.UCompBloom.[level], float (1 + level))
            gl.uniform1i (post.UCompHdr, if post.Hdr then 1.0 else 0.0)
            gl.uniform1f (post.UCompBoost, post.BoostEffect)
            gl.uniform1f (post.UCompHit, post.HitEffect)
            gl.uniform4fv (post.UCompWeapon, post.Weapon)
            gl.drawArrays (gl.TRIANGLES, 0.0, 3.0)

            for level in 0 .. Layout.MaxBloomLevels - 1 do
                gl.activeTexture (gl.TEXTURE1 + float level)
                gl.bindTexture (gl.TEXTURE_2D, unbox null)
            gl.activeTexture gl.TEXTURE0
            gl.bindTexture (gl.TEXTURE_2D, unbox null)
            gl.bindVertexArray (unbox null)
            gl.enable gl.DEPTH_TEST
            gl.enable gl.CULL_FACE
            gl.depthMask true
            gl.useProgram renderer.Program
            renderer.BlendState <- 0
            renderer.DrawCalls <- renderer.DrawCalls + 4 + 2 * post.BloomLevels
        // Der nächste Frame kann zu einer anderen Kamera oder zum Prolog gehören.
        post.Weapon.[2] <- 0.0f
        post.Weapon.[6] <- 0.0f
        post.Weapon.[11] <- 0.0f

    /// Setzt dynamische Post-Processing-Effekte (Boost-Aberration + Treffer-Randimpuls).
    let setEffects (renderer: Renderer) (boost: float) (hitFlash: float) =
        renderer.Post.BoostEffect <- max 0.0 (min 1.0 boost)
        renderer.Post.HitEffect <- max 0.0 (min 1.0 hitFlash)
