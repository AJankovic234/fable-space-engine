// Nimmt die Gesichtsfarben vom Charakterbild ab und legt sie auf die Gesichtsform aus SilexFace.fs.
// Aufruf nach einem Fable-Lauf: node tools/silex-portrait.mjs [--probe datei.ppm]
// Schreibt src/Story/Silex/SilexPortrait.fs. Das Bild zeigt sie halb von rechts: Die rechte
// Gesichtshälfte kommt aus dem Bild, die linke ist ihr Spiegel ohne die Narben.
import { readFileSync, writeFileSync } from "node:fs";
import { inflateSync } from "node:zlib";
import { point as facePoint, width as halfWidth, columns, rows, turnAt, heightAt }
    from "../build/Story/Silex/SilexFace.js";

function png(file) {
    const raw = readFileSync(file);
    let at = 8, width = 0, height = 0, channels = 3;
    const parts = [];
    while (at < raw.length) {
        const size = raw.readUInt32BE(at), kind = raw.toString("latin1", at + 4, at + 8), body = raw.subarray(at + 8, at + 8 + size);
        if (kind === "IHDR") {
            width = body.readUInt32BE(0);
            height = body.readUInt32BE(4);
            channels = { 2: 3, 6: 4 }[body[9]];
            if (body[8] !== 8 || !channels || body[12]) throw new Error("Nur 8-Bit-RGB(A) ohne Zeilensprung.");
        } else if (kind === "IDAT") parts.push(body);
        at += size + 12;
    }
    const data = inflateSync(Buffer.concat(parts)), stride = width * channels, out = new Uint8Array(stride * height);
    for (let y = 0; y < height; y++) {
        const filter = data[y * (stride + 1)];
        for (let x = 0; x < stride; x++) {
            const left = x >= channels ? out[y * stride + x - channels] : 0;
            const up = y ? out[(y - 1) * stride + x] : 0;
            const corner = y && x >= channels ? out[(y - 1) * stride + x - channels] : 0;
            const p = left + up - corner, a = Math.abs(p - left), b = Math.abs(p - up), c = Math.abs(p - corner);
            const guess = [0, left, up, (left + up) >> 1, a <= b && a <= c ? left : b <= c ? up : corner][filter];
            out[y * stride + x] = data[y * (stride + 1) + 1 + x] + guess;
        }
    }
    return { width, height, at: (x, y, k) => out[Math.min(height - 1, Math.max(0, y)) * stride + Math.min(width - 1, Math.max(0, x)) * channels + k] };
}

const image = png("public/assets/crew/silex-cockpit.png");
const linear = v => (v /= 255) <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
/** Bilineare Probe in linearem Licht. */
function sample(x, y) {
    const i = Math.floor(x), j = Math.floor(y), u = x - i, v = y - j;
    return [0, 1, 2].map(k => (1 - v) * ((1 - u) * linear(image.at(i, j, k)) + u * linear(image.at(i + 1, j, k)))
                            + v * ((1 - u) * linear(image.at(i, j + 1, k)) + u * linear(image.at(i + 1, j + 1, k))));
}

// Merkpunkte: [mm rechts von der Nase, mm über der Augenlinie] und ihr Ort im vierfach vergrößerten Ausschnitt.
const marks = [
    [46, -0.5, 530, 668], [16, -2, 688, 700], [31, 5.5, 618, 645], [31, -6, 628, 712], [31, 0, 624, 676],
    [-16, -2, 818, 706], [-46, -0.5, 936, 690], [-31, 0, 876, 696],
    [0, -42, 808, 846], [0, -53, 772, 925], [15.5, -46, 694, 872], [0, -8, 778, 712], [0, -25, 800, 775],
    [25, -73, 607, 998], [-25, -73, 822, 1000], [0, -73.2, 754, 1008], [0, -64.5, 752, 978], [0, -84.5, 762, 1064],
    [0, -104, 730, 1128], [0, -120, 700, 1190],
    [10, 14, 748, 636], [42, 25, 588, 573], [57, 17, 494, 598], [-10, 14, 838, 654], [-48, 21, 948, 608],
    [0, 62, 730, 350], [66, -50, 340, 960],
].map(([x, y, u, v]) => ({ x, y, u: u / 4 + 270, v: v / 4 + 150 }));

const spot = (x, y) => facePoint(Math.asin(Math.max(-1, Math.min(1, x / halfWidth(y)))), y);
/** Schwache Perspektive: Drehung, Größe, Lage. Im Bild wächst v nach unten; ihr Rechts (+X) liegt links. */
function project(q, p) {
    const [yaw, pitch, roll, scale, tu, tv] = q, X = -p.X, Y = p.Y, Z = -p.Z;
    const x1 = X * Math.cos(yaw) + Z * Math.sin(yaw), z1 = -X * Math.sin(yaw) + Z * Math.cos(yaw);
    const y2 = Y * Math.cos(pitch) + z1 * Math.sin(pitch);
    return [tu + scale * (x1 * Math.cos(roll) - y2 * Math.sin(roll)), tv - scale * (x1 * Math.sin(roll) + y2 * Math.cos(roll))];
}
function solve(A, b) {
    const n = b.length, M = A.map((r, i) => [...r, b[i]]);
    for (let i = 0; i < n; i++) {
        let p = i;
        for (let r = i; r < n; r++) if (Math.abs(M[r][i]) > Math.abs(M[p][i])) p = r;
        [M[i], M[p]] = [M[p], M[i]];
        for (let r = 0; r < n; r++) if (r !== i) { const f = M[r][i] / M[i][i]; for (let c = i; c <= n; c++) M[r][c] -= f * M[i][c]; }
    }
    return M.map((r, i) => r[n] / r[i]);
}
let pose = [0.62, 0.05, -0.03, 1.1, 455, 320];
const error = q => marks.flatMap(m => { const [u, v] = project(q, spot(m.x, m.y)); return [u - m.u, v - m.v]; });
for (let turn = 0; turn < 60; turn++) {
    const e = error(pose), J = pose.map((_, k) => { const q = [...pose], h = 1e-4 * Math.max(1, Math.abs(q[k])); q[k] += h; return error(q).map((x, i) => (x - e[i]) / h); });
    const A = J.map((a, i) => J.map((b, j) => a.reduce((s, x, n) => s + x * b[n], 0) + (i === j ? 1e-6 : 0)));
    const step = solve(A, J.map(a => -a.reduce((s, x, n) => s + x * e[n], 0)));
    pose = pose.map((x, k) => x + step[k]);
}
const rest = marks.map(m => { const [u, v] = project(pose, spot(m.x, m.y)); return [m.u - u, m.v - v]; });
console.log("Blickwinkel", pose.slice(0, 3).map(a => (a * 180 / Math.PI).toFixed(1) + "°").join(" / "), "Maßstab", pose[3].toFixed(3), "px/mm");
console.log("Rest in px:", marks.map((m, i) => `${m.x},${m.y}: ${rest[i].map(a => a.toFixed(1)).join("/")}`).join("  "));

// Den Rest gleicht eine dünne Platte aus, damit Augen und Mund genau auf der Form sitzen.
const kernel = r2 => r2 < 1e-9 ? 0 : r2 * Math.log(r2);
const n = marks.length, size = n + 3, plate = [];
for (let i = 0; i < size; i++) plate.push(Array.from({ length: size }, (_, j) =>
    i < n && j < n ? kernel((marks[i].x - marks[j].x) ** 2 + (marks[i].y - marks[j].y) ** 2) + (i === j ? 40 : 0)
    : i < n ? [1, marks[i].x, marks[i].y][j - n] : j < n ? [1, marks[j].x, marks[j].y][i - n] : 0));
const bend = [0, 1].map(k => solve(plate, [...rest.map(r => r[k]), 0, 0, 0]));
const shift = (x, y) => bend.map(w => marks.reduce((s, m, i) => s + w[i] * kernel((x - m.x) ** 2 + (y - m.y) ** 2), w[n] + w[n + 1] * x + w[n + 2] * y));
function look(x, y) {
    const [u, v] = project(pose, spot(x, y)), [du, dv] = shift(x, y);
    return sample(u + du, v + dv);
}

// Narben gehören nur auf die rechte Seite: Im Spiegel deckt sie die Haut ringsum ab.
const scars = [[49, -21, 17, 15], [51, 33, 8, 14], [28, 47, 10, 12], [57, -66, 13, 12], [7, -18, 12, 8], [28, -96, 6, 6]];
const light = c => 0.3 * c[0] + 0.55 * c[1] + 0.15 * c[2];
function clean(x, y) {
    let best = look(x, y);
    for (const [cx, cy, rx, ry] of scars) {
        const d = Math.hypot((x - cx) / rx, (y - cy) / ry);
        if (d > 1) continue;
        const around = [];
        for (let i = -3; i <= 3; i++) for (let j = -3; j <= 3; j++) around.push(look(Math.max(0, x + i * 2.2), y + j * 2.2));
        around.sort((a, b) => light(a) - light(b));
        const pick = around.slice(26, 42), mean = [0, 1, 2].map(k => pick.reduce((s, c) => s + c[k], 0) / pick.length);
        const t = Math.min(1, (1 - d) * 4);
        best = best.map((v, k) => v + (mean[k] - v) * t);
    }
    return best;
}
const ease = (a, b, x) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const map = [];
for (let j = 0; j < rows; j++) for (let i = 0; i < columns; i++) {
    const y = heightAt(j), x = halfWidth(y) * Math.sin(turnAt(i));
    const own = look(Math.max(x, -3), y), other = clean(Math.max(0, -x), y), t = ease(-1, -5, x);
    const c = own.map((v, k) => v + (other[k] - v) * t), l = light(c);
    // Gemalte Glanzlichter zurücknehmen, das Spiel setzt eigene. Schläfen und Wangenrand laufen ins Haar.
    const dim = l > 0.40 ? (0.40 + (l - 0.40) * 0.45) / l : 1;
    const edge = ease(0.93, 1.09, Math.abs(turnAt(i)) + 0.05 * Math.sin(y * 0.5) * Math.sin(y * 0.13) - 0.10 * ease(-20, -70, y));
    map.push(c.map((v, k) => v * dim + ([0.016, 0.011, 0.009][k] * (0.7 + 0.6 * Math.abs(Math.sin(y * 0.9 + i))) - v * dim) * edge));
}

// 64 Farben genügen: Medianschnitt, dann ein paar Runden k-Means.
const code = v => Math.max(0, Math.min(1, v)) ** (1 / 2.2);
const points = map.map(c => c.map(code));
let boxes = [points.slice()];
while (boxes.length < 64) {
    let pick = 0, axis = 0, most = -1;
    boxes.forEach((b, i) => { for (let k = 0; k < 3; k++) {
        const v = b.map(p => p[k]), mean = v.reduce((s, x) => s + x, 0) / v.length, spread = v.reduce((s, x) => s + (x - mean) ** 2, 0);
        if (spread > most) [pick, axis, most] = [i, k, spread];
    } });
    const b = boxes[pick].sort((p, q) => p[axis] - q[axis]), half = b.length >> 1;
    boxes.splice(pick, 1, b.slice(0, half), b.slice(half));
}
let palette = boxes.map(b => [0, 1, 2].map(k => b.reduce((s, p) => s + p[k], 0) / b.length));
const nearest = p => palette.reduce((best, c, i) => { const d = (c[0] - p[0]) ** 2 + (c[1] - p[1]) ** 2 + (c[2] - p[2]) ** 2; return d < best[1] ? [i, d] : best; }, [0, 9])[0];
for (let round = 0; round < 8; round++) {
    const sum = palette.map(() => [0, 0, 0, 0]);
    for (const p of points) { const s = sum[nearest(p)]; for (let k = 0; k < 3; k++) s[k] += p[k]; s[3]++; }
    palette = palette.map((c, i) => sum[i][3] ? [0, 1, 2].map(k => sum[i][k] / sum[i][3]) : c);
}
palette.sort((a, b) => light(a) - light(b));
const hex = palette.map(c => c.map(v => Math.round(v * 255).toString(16).padStart(2, "0")).join("")).join("");
const sign = i => String.fromCharCode(i < 26 ? 65 + i : i < 52 ? 71 + i : i < 62 ? i - 4 : i === 62 ? 43 : 45);
const text = points.map(p => sign(nearest(p)));
const lines = Array.from({ length: rows }, (_, j) => "           \"" + text.slice(j * columns, (j + 1) * columns).join("") + "\"");
writeFileSync("src/Story/Silex/SilexPortrait.fs", `namespace SpaceEngine

/// Gesichtsfarben, abgenommen vom Charakterbild. Erzeugt mit tools/silex-portrait.mjs, nicht von Hand ändern.
/// Zeilen laufen vom Kinn zur Stirn, Spalten von ihrer linken zur rechten Seite.
module internal SilexPortrait =
    /// 64 Farben, je sechs Hexziffern, mit Gamma 2,2.
    let palette =
        "${hex}"

    let rows =
        [| ${lines.join("\n").trimStart()} |]
`);
const probe = process.argv.indexOf("--probe");
if (probe > 0) {
    const out = Buffer.alloc(columns * rows * 3);
    for (let j = 0; j < rows; j++) for (let i = 0; i < columns; i++) {
        const c = palette[nearest(points[(rows - 1 - j) * columns + (columns - 1 - i)])];
        for (let k = 0; k < 3; k++) out[(j * columns + i) * 3 + k] = Math.round(c[k] * 255);
    }
    writeFileSync(process.argv[probe + 1], Buffer.concat([Buffer.from(`P6 ${columns} ${rows} 255\n`), out]));
}
