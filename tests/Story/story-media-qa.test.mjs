import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { execFileSync } from "node:child_process";

const ROOT = path.resolve(import.meta.dirname, "../..");

function runPy(args) {
  return execFileSync("py", args, {
    cwd: ROOT,
    encoding: "utf8",
    stdio: ["ignore", "pipe", "pipe"],
  });
}

test("voice-bible.json has valid schema and exact KestrelWake texts", () => {
  const biblePath = path.join(ROOT, "tools", "voice-bible.json");
  const bible = JSON.parse(fs.readFileSync(biblePath, "utf8"));
  assert.equal(bible.schema_version, 1);

  const profileIds = new Set(Object.keys(bible.acoustic_profiles));
  for (const required of ["in_person_dock", "radio_analog", "radio_aether", "ai_onboard"]) {
    assert.ok(profileIds.has(required), `Missing acoustic profile: ${required}`);
  }

  const charIds = new Set();
  for (const ch of bible.characters) {
    assert.ok(ch.id && !charIds.has(ch.id), `Duplicate or empty character id: ${ch.id}`);
    charIds.add(ch.id);
    assert.ok(profileIds.has(ch.acoustic_profile), `Invalid profile for ${ch.id}: ${ch.acoustic_profile}`);
  }

  const wakeSource = fs.readFileSync(path.join(ROOT, "src", "Story/KestrelWake.fs"), "utf8");
  const clipIds = new Set();
  for (const clip of bible.reference_clips) {
    assert.ok(clip.id && !clipIds.has(clip.id), `Duplicate or empty clip id: ${clip.id}`);
    clipIds.add(clip.id);
    assert.ok(charIds.has(clip.character), `Unknown character '${clip.character}' in ${clip.id}`);
  }

  const wakeIds = [...wakeSource.matchAll(/Id = "(kestrel_wake_\w+)"/g)].map((m) => m[1]);
  assert.equal(wakeIds.length, 11);
  for (const id of wakeIds) {
    const clip = bible.reference_clips.find((c) => c.id === id);
    assert.ok(clip, `Missing reference clip: ${id}`);
    const re = new RegExp(`Id = "${id}"[\\s\\S]*?Text = "([^"]+)"`);
    const match = wakeSource.match(re);
    assert.ok(match, `Could not extract ${id} text from src/Story/KestrelWake.fs`);
    assert.equal(clip.text, match[1], `Text mismatch for ${id}`);
  }
});

test("story-media-qa detects known transition audio and video issues", () => {
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), "s2601-qa-"));
  const jsonOut = path.join(tmpDir, "audit.json");
  try {
    runPy(["tools/story-media-qa.py", "--audit-transition", "--no-sheets",
      "--json", jsonOut, "--html", path.join(tmpDir, "report.html")]);
    const report = JSON.parse(fs.readFileSync(jsonOut, "utf8"));
    assert.equal(report.videos.length, 5);
    assert.equal(report.audios.length, 20);

    const byName = new Map();
    for (const item of [...report.videos, ...report.audios]) {
      byName.set(path.basename(item.path), item);
    }
    const codes = (name) => new Set((byName.get(name)?.issues ?? []).map((i) => i.code));

    // The foley limits are made for heavy blows. A knuckle on the meter and a small plate in its
    // chain are quiet and bright on purpose, approved by ear with the films.
    const approved = {
      "kestrel_sfx_klopfen.mp3": ["LUFS_OUT_OF_RANGE"],
      "kestrel_sfx_kette.mp3": ["LUFS_OUT_OF_RANGE", "THIN_LOW_END"],
    };
    for (const name of byName.keys()) {
      assert.deepEqual([...codes(name)].sort(), approved[name] ?? [], name);
    }
    assert.equal(report.summary.pass, 23, "every other transition asset must pass QA gates");
    assert.equal(report.summary.fail, 0, "no transition asset may fail hard QA gates");
  } finally {
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});

test("stage-voices --list and --dry-run work offline without API keys", () => {
  const listOut = runPy(["tools/stage-voices.py", "--list"]);
  assert.match(listOut, /Voice Bible:/);
  assert.match(listOut, /kestrel_wake_01_voss/);
  assert.match(listOut, /kestrel_wake_06_voss/);

  const dryOut = runPy(["tools/stage-voices.py", "--dry-run", "--engine", "compare"]);
  assert.match(dryOut, /DRY-RUN/);
  assert.match(dryOut, /gemini_take_01\.wav/);
  assert.match(dryOut, /voxtral_take_01\.wav/);
  assert.match(dryOut, /elevenlabs_take_01\.wav/);
});

test("speech check flags misheard words but not spelling variants", () => {
  // [script, transcript, missing, extra], all taken from real recordings
  const cases = [
    ["Hier Voss. Hat die Kapsel \u2019ne Kennung?", "Air Force? Hat die Kapsel eine Kennung?", ["hier", "voss"], ["air", "force"]],
    ["Hier Tariff Vier. Waffen sichern.", "Hier Tarif 4. Waffen sichern.", [], []],
    ["Backbord-Tank hat \u2019nen Volltreffer!", "Backbordtank hat einen Volltreffer.", [], []],
    ["Unsere Schilde fallen unter f\u00fcnfzig. [Rauschen]", "Unsere Schilde fallen unter 50.", [], []],
    ["Ich bin Voss. Ich schieb die Wracks.", "Ich bin Foss. Ich schiebe die Frax.", [], []],
  ];
  const script = `
import importlib.util, json, sys
spec = importlib.util.spec_from_file_location("qa", "tools/story-media-qa.py")
qa = importlib.util.module_from_spec(spec); spec.loader.exec_module(qa)
print(json.dumps([qa._misheard(qa._normalize_de(a), qa._normalize_de(b)) for a, b in json.loads(sys.argv[1])]))`;
  const found = JSON.parse(runPy(["-c", script, JSON.stringify(cases.map(([a, b]) => [a, b]))]));
  assert.deepEqual(found, cases.map(([, , missing, extra]) => [missing, extra]));
});
