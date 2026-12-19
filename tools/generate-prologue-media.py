"""Complete media production pipeline for the Space 2601AE Prologue ("NULL-SIGNATUR").

Three stages (run independently or together):

  1. --sfx     Generate 8 layered 48 kHz stereo studio SFX locally via
               numpy + scipy (NO API key required), stored as MP3:
                 - public/assets/sfx/prolog_sfx_burst_ping.mp3
                 - public/assets/sfx/prolog_sfx_phase_charge.mp3
                 - public/assets/sfx/prolog_sfx_phase_snap.mp3
                 - public/assets/sfx/prolog_sfx_stack_glitch.mp3
                 - public/assets/sfx/prolog_sfx_capsule_eject.mp3
                 - public/assets/sfx/prolog_sfx_wraith_implode.mp3
                 - public/assets/sfx/prolog_sfx_beacon_pulse.mp3
                 - public/assets/sfx/prolog_sfx_tug_clamp.mp3

  2. --voices  Generate all 28 German voiceover clips (prolog_01..prolog_28)
               via Gemini 3.8 Flash TTS (Interactions REST API) ->
               public/assets/sfx/<clipId>.mp3

  3. --videos  Generate 3 × 16 s (6 × 8 s) cinema reels via Gemini Omni 1.2 Flash
               using EEA-safe multi-turn previous_interaction_id extension
               (zero external video uploads) guided by real WebGL2 renders ->
               public/assets/intro/prolog-01a-verband.mp4
               public/assets/intro/prolog-01b-hinterhalt.mp4
               public/assets/intro/prolog-02a-notsprung.mp4
               public/assets/intro/prolog-02b-spurenvernichtung.mp4
               public/assets/intro/prolog-03a-notbake.mp4
               public/assets/intro/prolog-03b-zange.mp4

Usage:
  py tools/generate-prologue-media.py --sfx
  py tools/generate-prologue-media.py --all --dry-run
  $env:GEMINI_API_KEY = "AIza..."
  py tools/generate-prologue-media.py --voices
  py tools/generate-prologue-media.py --videos --resolution 1080p
  py tools/generate-prologue-media.py --videos --seq jump --resolution 4k
"""

from __future__ import annotations

import argparse
import base64
from concurrent.futures import ThreadPoolExecutor, as_completed
import json
import mimetypes
import os
import re
import sys
import time
import urllib.error
import urllib.request
import wave
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SFX_DIR = ROOT / "public" / "assets" / "sfx"
INTRO_DIR = ROOT / "public" / "assets" / "intro"

INTERACTIONS_URL = "https://generativelanguage.googleapis.com/v1beta/interactions"
FILES_API_BASE = "https://generativelanguage.googleapis.com/v1beta"
FILES_DOWNLOAD_BASE = "https://generativelanguage.googleapis.com/download/v1beta"

DEFAULT_TTS_MODEL = "gemini-3.8-flash-tts"
DEFAULT_VIDEO_MODEL = "gemini-omni-1.2-flash"
MISTRAL_SPEECH_URL = "https://api.mistral.ai/v1/audio/speech"
DEFAULT_VOXTRAL_MODEL = "voxtral-mini-tts-3-0"
DEFAULT_VOXTRAL_VOICE = "fr_marie_neutral"
SR = 48000

# --------------------------------------------------------------------------------------
#  5 Mistral Voxtral TTS clips for BERYLLIUM-2 (Claire) — French accent, tragic arc
#  Tuple: (stem, voxtral_input, expressiveness, cutoff_burst)
# --------------------------------------------------------------------------------------
VOXTRAL_CLAIRE_CLIPS: list[tuple[str, str, float, bool]] = [
    ("prolog_07_beryllium_wing",
     "[emotion=determined][pace=fast] Abfangjäger auf Achse zwei! [emotion=curious] Hey, schwarzer Jäger ohne Kennung — keine Ahnung, von welchem Dock du kommst, aber du fliegst sauber! [emotion=confident][pace=fast] Allez, bleib an meinem Flügel — allein fressen sie uns!",
     1.7, False),
    ("prolog_07b_beryllium_banter",
     "[emotion=excited][pace=fast] Haha — magnifique! Hast du gesehen, wie der zerplatzt ist?! [emotion=happy] Wenn wir hier lebend rauskommen, schuldest du mir ’nen echten Kaffee auf der Osmium — [emotion=amused] kein Dock-Zeug!",
     2.0, False),
    ("prolog_12b_beryllium_hit",
     "[emotion=angry][pace=fast] Merde! Steuerbord-Triebwerk brennt! [emotion=frustrated][pace=fast] Meine Schilde sind weg, ich krieg die nicht mehr aus dem Nacken — verdammt, das sind zu viele! [emotion=determined] Ich halt die Linie… bleib bei der Osmium, hörst du?!",
     2.2, False),
    ("prolog_16b_beryllium_trapped",
     "[emotion=anxious][pace=fast] Nein, nein, nein… Druckabfall im Cockpit, Steuerung klemmt! [emotion=sad][pace=slow] Ich komm hier nicht mehr raus… Mon dieu, mein Schub ist tot! [emotion=anxious][pace=fast] Schwarzer — dreh ab, ich zieh die Staffel auf mich…",
     2.4, False),
    ("prolog_18_beryllium_lost",
     "[emotion=anxious][pace=fast] Osmium ist weg! Alles was noch fliegt — raus hier! [emotion=sad][pace=fast] Schwarzer, bitte — lauf! [emotion=angry][pace=fast] Hinter dir, sie schalten alle auf dich—",
     2.5, True),
]

# --------------------------------------------------------------------------------------
#  31 approved German Prologue voiceovers (verbatim match with src/Prologue.fs)
# --------------------------------------------------------------------------------------
PROLOG_CLIPS: list[tuple[str, str, str, str]] = [
    ("prolog_01_wraith_init", "Kore",
     "Calm clinical onboard AI voice in crisp standard German, quiet, unhurried, detached, zero radio static, zero melodrama",
     "Gefechtsmodus aktiv. Transponder unterdrückt. Waffensysteme bereit."),
    ("prolog_02_osm_ambush", "Aoede",
     "Natural spoken German, tense focused female ship commander speaking urgently during a surprise ambush over combat radio, understated realism",
     "Osmium an gesamten Verband — AETHER-Kontakte aus dem toten Winkel! Wie haben die uns hier draußen geortet?! Alle Schiffe sofort Gefechtsformation!"),
    ("prolog_03_wolfram_flank", "Fenrir",
     "Natural spoken German, gruff deep weathered male cruiser captain speaking steadily over ship radio, stubborn and protective",
     "Wolfram hat verstanden! Ich schieb den Brechkopf vor eure Steuerbordflanke — die müssen erst durch zehn Meter Stahl, bevor sie an die Kuppel kommen!"),
    ("prolog_04_aether_tariff_open", "Charon",
     "Natural high-register German, calm polite bureaucratic corporate customs officer reading a routine violation, chillingly neutral, zero cartoon villainy",
     "Flugkontrolle Tariff Vier. Nicht angemeldete Fracht- und Forschungsschiffe im Sperrkorridor bestätigt. Keine Zollfreigabe, keine Ladepapiere."),
    ("prolog_05_aether_audit_open", "Orus",
     "Natural high-register German, ice-cold matter-of-fact corporate auditor issuing a clearance code like closing an account",
     "Als schweren Schmuggel einstufen. Aufbringung ausgesetzt — sofortige Räumung freigegeben. Keine Fracht, keine Rückläufer."),
    ("prolog_06_rhodium_swarms", "Zephyr",
     "Natural colloquial spoken German, quick alert female picket corvette pilot reporting incoming interceptors calmly under fire",
     "Rhodium drei meldet zwei Schwärme Abfangjäger von oben! Die kleben sich direkt an die Beryllium-Staffel!"),
    ("prolog_07_beryllium_wing", "fr_marie_neutral",
     "Mistral Voxtral (fr_marie_neutral, expressiveness 1.7) — French-accented female wingman pilot, energetic and focused",
     "Abfangjäger auf Achse zwei! Hey, schwarzer Jäger ohne Kennung — keine Ahnung, von welchem Dock du kommst, aber du fliegst sauber! Allez, bleib an meinem Flügel — allein fressen sie uns!"),
    ("prolog_07b_beryllium_banter", "fr_marie_neutral",
     "Mistral Voxtral (fr_marie_neutral, expressiveness 2.0) — French-accented female wingman pilot laughing in brief relief",
     "Haha — magnifique! Hast du gesehen, wie der zerplatzt ist?! Wenn wir hier lebend rauskommen, schuldest du mir ’nen echten Kaffee auf der Osmium — kein Dock-Zeug!"),
    ("prolog_08_niob_salvo", "Puck",
     "Natural colloquial spoken German, young intense male rocket-fighter pilot sounding increasingly stunned by enemy numbers",
     "Niob vier, Außenlasten sind raus! Aber das ist kein normaler Zollstreifen — seit wann schicken die für Schmuggelware ganze Jägerstaffeln?!"),
    ("prolog_09_iridium_hit", "Leda",
     "Natural spoken German, urgent technical female officer on a damaged tug frigate over warning chimes, stressed but trying to keep control",
     "Iridium unter schwerem Beschuss! Backbord-Tank hat ’nen Treffer — wir verlieren Schub! Wenn uns keiner die Bomber vom Hals hält, gehen wir hoch!"),
    ("prolog_10_osm_shields", "Aoede",
     "Natural spoken German, strained female commander directing a retreat while comms suffer jamming, terse and sharp",
     "Iridium, abdrehen hinter die Wolfram! Unsere Schilde fallen unter fünfzig — die legen jedes Langstreckenband mit Störträgern zu!"),
    ("prolog_11_aether_tariff_id", "Charon",
     "Natural high-register German, calm bureaucratic corporate customs officer logging an anomaly without emotion",
     "Begleitschlepper der Schmugglergruppe kampfunfähig. Hinweis: Ein dunkler Jäger im Verband führt keine gültige Kennung — weder FTA noch Gilde."),
    ("prolog_12_aether_audit_writeoff", "Orus",
     "Natural high-register German, ice-cold corporate auditor dismissing a human life as an accounting write-off",
     "Sonderposten. Nicht ins Register aufnehmen — direkt abschreiben. Der verlässt diesen Sektor nicht."),
    ("prolog_12b_beryllium_hit", "fr_marie_neutral",
     "Mistral Voxtral (fr_marie_neutral, expressiveness 2.2) — French-accented female wingman pilot under heavy fire, angry and desperate",
     "Merde! Steuerbord-Triebwerk brennt! Meine Schilde sind weg, ich krieg die nicht mehr aus dem Nacken — verdammt, das sind zu viele! Ich halt die Linie… bleib bei der Osmium, hörst du?!"),
    ("prolog_13_wraith_shields", "Kore",
     "Calm clinical onboard AI voice in crisp standard German, completely unbothered despite critical damage, quiet and precise",
     "Schildintegrität kritisch. Feindliche Feuerleitung priorisiert diese Einheit."),
    ("prolog_14_wolfram_capitals", "Fenrir",
     "Natural spoken German, gruff deep male cruiser captain shouting over hull rumble, grim realism",
     "Verdammt — AETHER-Kreuzer direkt voraus! Das ist ’ne ganze Sperrflotte! Alle Jäger, weicht aus der Hauptachse!"),
    ("prolog_15_aether_smilodon", "Charon",
     "Deep authoritative high-register German, heavy unhurried cruiser commander ordering main batteries to fire, zero passion",
     "Sperrkreuzer Smilodon im Schussfeld. Zollverstoß bestätigt. Hauptbatterien auf Primärziel Osmium — Feuer frei."),
    ("prolog_16_niob_wolfram_burning", "Puck",
     "Natural colloquial spoken German, shaken young male pilot watching a cruiser burn in front of him, raw disbelief",
     "Wolfram brennt! Der halbe Bug ist weg — die schneiden einfach durch uns durch!"),
    ("prolog_16b_beryllium_trapped", "fr_marie_neutral",
     "Mistral Voxtral (fr_marie_neutral, expressiveness 2.4) — French-accented female wingman pilot trapped with dead engines, terrified and tragic",
     "Nein, nein, nein… Druckabfall im Cockpit, Steuerung klemmt! Ich komm hier nicht mehr raus… Mon dieu, mein Schub ist tot! Schwarzer — dreh ab, ich zieh die Staffel auf mich…"),
    ("prolog_17_osm_breach", "Aoede",
     "Natural spoken German, desperate strained female commander during hull breach, speaking urgently until her voice cuts off sharply",
     "Hüllenbruch am Laborring! Die Kisten — versiegelt die Datenkerne, das darf nicht in deren Beschlagnahme—"),
    ("prolog_18_beryllium_lost", "fr_marie_neutral",
     "Mistral Voxtral (fr_marie_neutral, expressiveness 2.5) — French-accented female wingman pilot final warning before abrupt cutoff",
     "Osmium ist weg! Alles was noch fliegt — raus hier! Schwarzer, bitte — lauf! Hinter dir, sie schalten alle auf dich—"),
    ("prolog_19_wraith_multilock", "Kore",
     "Calm clinical onboard AI voice in crisp standard German, flat serene delivery right before fatal impact",
     "Mehrfach-Aufschaltung. Ausweichwahrscheinlichkeit: null."),
    ("prolog_20_wraith_schleier", "Kore",
     "Calm serene clinical onboard AI voice in crisp standard German, taking autonomous control with eerie composure",
     "Hüllenintegrität kritisch. Pilotensteuerung gesperrt. Protokoll Schleier-Null aktiviert."),
    ("prolog_21_wraith_jump", "Kore",
     "Calm serene clinical onboard AI voice in crisp standard German, quiet finality on the last word",
     "Autonome Evakuierung. Torloses Sprungfeld aufgebaut. Sprung."),
    ("prolog_22_wraith_seal", "Kore",
     "Calm clinical onboard AI voice in crisp standard German, methodical and emotionally blank while sealing the pilot's memory stack",
     "Randsektor erreicht. Niedrige Registerdichte bestätigt. Kortikal-Stack wird versiegelt — Einsatz- und Herkunftsdaten gesperrt."),
    ("prolog_23_wraith_destruct", "Kore",
     "Calm clinical onboard AI voice in crisp standard German, quiet, crisp, zero empathy",
     "Kapsel-Auswurf abgeschlossen. Spurenvernichtung eingeleitet."),
    ("prolog_24_ader_hail", "Umbriel",
     "Natural colloquial spoken German, tired grounded older outer-rim belt prospector talking casually into an old radio, slightly puzzled",
     "Kalte Ader an Kestrel Dispo… kommst du durch? Ich bin ganz draußen am äußeren Rand, noch hinter Zeche Null. Hier treibt ’ne Rettungskapsel im toten Gestein."),
    ("prolog_25_voss_check", "Algenib",
     "Natural colloquial spoken German, dry weathered veteran harbor dispatcher replying unhurriedly over station radio",
     "Voss hier. Schon wieder ein Wrack? Oder läuft da ’ne Schleife?"),
    ("prolog_26_ader_anomaly", "Umbriel",
     "Natural colloquial spoken German, grounded belt prospector genuinely puzzled, candid and unhurried",
     "Nee, das isses ja — weit und breit kein Wrack, nicht mal ’n Splitter. Keine Kennung auf dem Blech, kein Puffer-Loop auf dem Band. Nur ’n ganz nackter Vitalpuls im Doppeltakt."),
    ("prolog_27_ader_clamp", "Umbriel",
     "Natural colloquial spoken German, quiet relieved older prospector confirming the grapple clamp locked gently",
     "Ich hab sie in der Zange. Anzeige sagt, da atmet noch wer drin… aber frag mich nicht, wo die Kiste hergefallen ist."),
    ("prolog_28_voss_dock", "Algenib",
     "Natural colloquial spoken German, dry cautious veteran dispatcher lowering his voice slightly at the end, understated",
     "Gut. Zieh sie rein, Dock zwei bleibt für dich offen. Und halt den Kanal klein — AETHER dreht heute wieder Runden am Tor."),
]

# --------------------------------------------------------------------------------------
#  3 × 16 s (6 × 8 s) Gemini Omni 1.2 Flash cinema sequences (EEA-safe multi-turn)
# --------------------------------------------------------------------------------------
VIDEO_SEQUENCES = [
    {
        "key": "opening",
        "title": "Sequenz 1 — Auftakt „Toter Sektor“ (2 × 8 s = 16 s)",
        "refs": [
            ("FTA Civilian-Conversion Fleet", ROOT / "artifacts" / "sektorflug" / "fta-zivilflotte.webp"),
            ("FTA Ship Details (Osmium/Wolfram)", ROOT / "artifacts" / "sektorflug" / "fta-details.webp"),
            ("Stealth Fleet (Spectre Silhouette)", ROOT / "artifacts" / "sektorflug" / "unbekannte-tarnflotte.webp"),
            ("AETHER Strike Fleet", ROOT / "artifacts" / "sektorflug" / "aether-einsatzflotte.webp"),
            ("Wraith Stealth Fighter", ROOT / "artifacts" / "sektorflug" / "wraith-kettenblitz.png"),
        ],
        "reel_a": INTRO_DIR / "prolog-01a-verband.mp4",
        "reel_b": INTRO_DIR / "prolog-01b-hinterhalt.mp4",
        "prompt_a": (
            "Ultra-cinematic hard science-fiction film sequence in 16:9 widescreen, shot on 65mm anamorphic "
            "lenses with grounded industrial realism inspired by The Expanse and Blade Runner 2049. "
            "Strictly NO on-screen text, NO subtitles, NO HUD graphics, NO watermarks, NO dialogue or vocals. "
            "Match reference images 1 and 2 for the weathered ivory-and-ochre industrial FTA fleet led by "
            "the Osmium research cruiser (armored command deck and forward glass observatory dome), flanked "
            "by the heavy ram-prow cruiser Wolfram and tug-frigate Iridium drifting through pitch-dark "
            "uncharted deep space with cold blue distant starlight. "
            "Seconds 0 to 4: Slow, majestic wide tracking shot gliding past the illuminated hulls of the "
            "FTA formation suspended silently in empty darkness, warm amber running lights catching scarred steel. "
            "Seconds 4 to 8: Camera pans slightly past the outer shadow edge where a colossal, matte obsidian "
            "stealth cruiser silhouette (matching reference image 3) briefly glints with faint cyan edge seams "
            "and vanishes silently into pitch darkness. "
            "Audio: deep sub-bass orbital vacuum rumble, distant subtle hull resonance, one faint crystalline "
            "encrypted ping fading into silence — zero speech, zero singing."
        ),
        "prompt_b": (
            "Continue seamlessly from the final frame for 8 more seconds in identical 65mm anamorphic hard "
            "sci-fi realism, cold high-contrast lighting, NO on-screen text, NO subtitles, NO HUD graphics, "
            "NO dialogue or vocals. "
            "Seconds 0 to 4: Sleek white-and-graphite AETHER interceptor squadrons and cruisers (matching "
            "reference image 4) surge brutally out of the shadow above the FTA formation, unleashing sharp "
            "crimson-white laser streaks across the darkness while warm flak flashes back from the Osmium. "
            "Seconds 4 to 8: Hard cinematic cut behind the dark matte-obsidian twin-engine Wraith stealth "
            "fighter (matching reference image 5). Its electric-cyan thruster nozzles flare alive as the "
            "camera accelerates tightly behind its tail plunging toward the growing battle. "
            "Audio: distant muffled energy weapon thumps, rising low Nordic war-drum tension, deep turbine-free "
            "cyan plasma ignition — zero vocals."
        ),
    },
    {
        "key": "jump",
        "title": "Sequenz 2 — „SCHLEIER-0“ (2 × 8 s = 16 s)",
        "refs": [
            ("Wraith Stealth Fighter", ROOT / "artifacts" / "sektorflug" / "wraith-kettenblitz.png"),
            ("Stealth Detail & Cyan Seams", ROOT / "artifacts" / "sektorflug" / "unbekannte-details.webp"),
        ],
        "reel_a": INTRO_DIR / "prolog-02a-notsprung.mp4",
        "reel_b": INTRO_DIR / "prolog-02b-spurenvernichtung.mp4",
        "prompt_a": (
            "Ultra-cinematic hard science-fiction sequence in 16:9 widescreen, 65mm anamorphic lens, gritty "
            "grounded realism like The Expanse and Blade Runner 2049. Strictly NO on-screen text, NO subtitles, "
            "NO HUD letters or numbers, NO watermarks, NO speech or vocals. "
            "Match reference images 1 and 2 for the dark obsidian stealth fighter Wraith with sharp chines "
            "and cyan edge seams. "
            "Seconds 0 to 3.5: Tight interior view inside the damaged dark cockpit; drifting sparks and red "
            "emergency strobes abruptly snap off and cool calm cyan console illumination floods the pilot visor "
            "and smoked canopy glass. "
            "Seconds 3.5 to 8: Smooth exterior chase shot behind the smoking, scarred Wraith pulling autonomously "
            "away from distant red battle flashes. Its cyan wing emitters overcharge intensely until a violent "
            "circular cyan spatial rift tears open directly ahead of the nose WITHOUT any jump gate. The Wraith "
            "stretches into the cyan vortex ending in a blinding cyan-white flash. "
            "Audio: muffled cockpit sparks snapping into eerie calm hum, rising deep sub-bass charge sweep, "
            "brief vacuum silence, sharp tearing phase-jump snap — zero vocals."
        ),
        "prompt_b": (
            "Continue seamlessly from the cyan-white flash for 8 more seconds in identical 65mm anamorphic hard "
            "sci-fi realism, cold desaturated deep-space asteroid lighting. Strictly NO on-screen text, NO subtitles, "
            "NO HUD graphics, NO dialogue or vocals. "
            "Seconds 0 to 3: The heavily damaged Wraith violently bursts out of a collapsing cyan spatial tear "
            "into a desolate, pitch-dark outer asteroid belt filled with cold drifting rock dust and distant "
            "cragged boulders. A brief optical lens glitch flickers across the frame as frost clings to the hull. "
            "Seconds 3 to 8: Explosive bolts pop — a compact, dark matte-obsidian pilot escape capsule with a thin "
            "cyan signature seam and small blinking red strobe ejects backward, tumbling slowly away. Looking back "
            "from beside the capsule, the drifting Wraith silently flashes bright cyan at its core and collapses "
            "inward in a clean, traceless vacuum implosion leaving zero wreckage or debris. Drift into darkness. "
            "Audio: muffled ejection thump, brief digital glitch pulse, hollow inward implosion whoosh dropping "
            "into cold deep silence — zero vocals."
        ),
    },
    {
        "key": "salvage",
        "title": "Sequenz 3 — Bergung durch „Kalte Ader“ (2 × 8 s = 16 s)",
        "refs": [
            ("Industrial Belt Traffic & Tug", ROOT / "public" / "assets" / "raumverkehr.webp"),
            ("Weathered Industrial Hull Tone", ROOT / "public" / "assets" / "ships" / "kutter.webp"),
            ("Dark Obsidian Cyan Capsule Tone", ROOT / "artifacts" / "sektorflug" / "unbekannte-details.webp"),
        ],
        "reel_a": INTRO_DIR / "prolog-03a-notbake.mp4",
        "reel_b": INTRO_DIR / "prolog-03b-zange.mp4",
        "prompt_a": (
            "Ultra-cinematic hard science-fiction sequence in 16:9 widescreen, 65mm anamorphic film, grounded "
            "rust-and-oil industrial realism like Alien and The Expanse. Strictly NO on-screen text, NO subtitles, "
            "NO HUD graphics, NO watermarks, NO speech or vocals. "
            "Seconds 0 to 3.5: Fade in from pitch black to a frosted, scarred matte-obsidian pilot escape capsule "
            "with a thin faded cyan seam (matching reference image 3) tumbling slowly among dark dead asteroids "
            "and ice dust. A small red emergency beacon blinks in a steady double-pulse rhythm on its spine. "
            "Seconds 3.5 to 8: From above in the darkness, two powerful warm yellow sodium floodlights cut sharp "
            "volumetric cones through the dust. A battered, rusted industrial ore-tug prospector ship (inspired "
            "by reference images 1 and 2) with exposed hydraulic grapple jaws slowly emerges into view, lighting "
            "the dark capsule. "
            "Audio: sparse analog double-pulse beacon tones echoing softly in dark stillness, deep faint industrial "
            "hull thrum arriving — zero speech, zero singing."
        ),
        "prompt_b": (
            "Continue seamlessly from the final frame for 8 more seconds in identical 65mm anamorphic hard "
            "sci-fi realism, warm yellow sodium worklights contrasting sharply against the cold obsidian capsule "
            "and icy dark asteroid belt. Strictly NO on-screen text, NO subtitles, NO HUD graphics, NO speech. "
            "Seconds 0 to 4.5: Tiny attitude-thruster puffs kick up glowing ice dust as the rusted prospector "
            "tug eases forward; its heavy hydraulic grapple arms slowly converge around the drifting obsidian "
            "capsule and clamp shut with a sturdy mechanical lock. "
            "Seconds 4.5 to 8: Slow, calm wide pull-back showing the secured dark capsule cradled warmly inside "
            "the tug's glowing yellow floodlights against the vast dark asteroid rim, gently fading down to black. "
            "Audio: soft RCS gas hiss, strained hydraulic servo groan, single solid metallic clamp thud on steel, "
            "quiet warm ambient drift fading out — zero speech, zero vocals."
        ),
    },
]


# --------------------------------------------------------------------------------------
#  Stage 1: Local studio 48 kHz stereo WAV SFX synthesis (zero API key required)
# --------------------------------------------------------------------------------------
def _ffmpeg_exe() -> str:
    import shutil

    exe = shutil.which("ffmpeg")
    if exe:
        return exe
    try:
        import imageio_ffmpeg
    except ImportError:
        raise RuntimeError("MP3 output needs ffmpeg: install it, or run  py -m pip install imageio-ffmpeg") from None
    return imageio_ffmpeg.get_ffmpeg_exe()


def _wav_to_mp3(wav: Path, mp3: Path) -> None:
    """Encode the rendered WAV as MP3 (the format src/Prologue.fs and the tests load) and drop the WAV."""
    import subprocess

    r = subprocess.run(
        [_ffmpeg_exe(), "-y", "-loglevel", "error", "-i", str(wav), "-codec:a", "libmp3lame", "-q:a", "2", str(mp3)],
        capture_output=True, text=True,
    )
    if r.returncode != 0 or not mp3.exists():
        raise RuntimeError(f"{mp3.name}: MP3 encoding failed, WAV kept at {wav}. {r.stderr.strip()}")
    wav.unlink()


def _write_stereo_mp3(path: Path, stereo: "np.ndarray") -> float:
    import numpy as np

    path.parent.mkdir(parents=True, exist_ok=True)
    peak = float(np.max(np.abs(stereo))) if stereo.size else 1.0
    if peak > 0.94:
        stereo = stereo * (0.94 / peak)
    pcm = np.clip(stereo * 32767.0, -32768, 32767).astype("<i2")
    wav = path.with_suffix(".wav")
    with wave.open(str(wav), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    _wav_to_mp3(wav, path)
    return stereo.shape[0] / float(SR)


def _butter(sig, cutoff, btype="low", order=3):
    from scipy import signal

    nyq = SR * 0.5
    if isinstance(cutoff, (tuple, list)):
        wn = [max(0.0005, min(0.99, c / nyq)) for c in cutoff]
    else:
        wn = max(0.0005, min(0.99, cutoff / nyq))
    sos = signal.butter(order, wn, btype=btype, output="sos")
    return signal.sosfilt(sos, sig)


def _stereo_pair(mono, spread=0.08, delay_ms=9.0):
    import numpy as np

    d = max(1, int(SR * delay_ms / 1000.0))
    left = mono.copy()
    right = np.roll(mono, d)
    right[:d] = 0.0
    return np.stack([left * (1.0 - spread * 0.4), right * (1.0 + spread * 0.4)], axis=1)


def run_sfx(force: bool, dry_run: bool) -> None:
    print("\n=== [1/3] SFX: Local 48 kHz stereo synthesis (numpy/scipy) -> MP3 ===")
    specs = [
        "prolog_sfx_burst_ping.mp3",
        "prolog_sfx_phase_charge.mp3",
        "prolog_sfx_phase_snap.mp3",
        "prolog_sfx_stack_glitch.mp3",
        "prolog_sfx_capsule_eject.mp3",
        "prolog_sfx_wraith_implode.mp3",
        "prolog_sfx_beacon_pulse.mp3",
        "prolog_sfx_tug_clamp.mp3",
    ]
    if dry_run:
        for name in specs:
            print(f"  sfx: public/assets/sfx/{name}")
        return

    import numpy as np

    rng = np.random.default_rng(2601)

    def build_burst_ping():
        t = np.linspace(0, 0.78, int(SR * 0.78), endpoint=False)
        env1 = np.exp(-t * 16.0) * (1.0 - np.exp(-t * 480.0))
        carrier = np.sin(2 * np.pi * (1820 * t + 360 * (1 - np.exp(-t * 18))))
        harm = 0.42 * np.sin(2 * np.pi * 2730 * t) * np.exp(-t * 24.0)
        shimmer = 0.28 * np.sin(2 * np.pi * 4120 * t) * np.exp(-t * 36.0)
        sub = 0.22 * np.sin(2 * np.pi * 112 * t) * np.exp(-t * 6.5) * (1 - np.exp(-t * 90))
        mono = (carrier * env1 * 0.75 + harm + shimmer + sub) * 0.85
        return _stereo_pair(mono, spread=0.22, delay_ms=14.0)

    def build_phase_charge():
        dur = 2.6
        t = np.linspace(0, dur, int(SR * dur), endpoint=False)
        u = t / dur
        f_sub = 44.0 + 180.0 * (u ** 2.1)
        ph_sub = 2 * np.pi * np.cumsum(f_sub) / SR
        f_hi = 180.0 + 820.0 * (u ** 1.8)
        ph_hi = 2 * np.pi * np.cumsum(f_hi) / SR
        amp = (u ** 0.75) * np.exp(-np.maximum(0.0, u - 0.90) * 18.0)
        sub = np.sin(ph_sub) * 0.62 + 0.25 * np.tanh(2.2 * np.sin(ph_sub * 2.0))
        res = 0.35 * np.sin(ph_hi) * (0.6 + 0.4 * np.sin(2 * np.pi * 11.0 * t))
        crackle = _butter(rng.standard_normal(t.size), (900, 4800), "band") * 0.16 * (u ** 1.4)
        mono = (sub + res + crackle) * amp
        return _stereo_pair(mono, spread=0.18, delay_ms=11.0)

    def build_phase_snap():
        dur = 1.25
        t = np.linspace(0, dur, int(SR * dur), endpoint=False)
        # Brief vacuum dip (0.0 - 0.08 s) then brutal phase rip + sub drop
        gate = np.where(t < 0.06, 0.15, 1.0)
        tt = np.maximum(0.0, t - 0.06)
        f_drop = 860.0 * np.exp(-tt * 7.8) + 34.0
        ph = 2 * np.pi * np.cumsum(f_drop) / SR
        rip = _butter(rng.standard_normal(t.size), (220, 5600), "band") * np.exp(-tt * 5.2) * 0.55
        boom = np.sin(2 * np.pi * (95.0 * np.exp(-tt * 3.8) + 28.0) * tt) * np.exp(-tt * 2.8) * 0.85
        tear = np.tanh(2.0 * np.sin(ph)) * np.exp(-tt * 4.2) * 0.45
        mono = (rip + boom + tear) * gate * (1.0 - np.exp(-tt * 320.0))
        return _stereo_pair(mono, spread=0.25, delay_ms=8.0)

    def build_stack_glitch():
        dur = 0.92
        n = int(SR * dur)
        t = np.linspace(0, dur, n, endpoint=False)
        mono = np.zeros(n)
        for idx, (st, d, f0, f1) in enumerate([
            (0.00, 0.09, 640, 220),
            (0.11, 0.05, 1320, 940),
            (0.20, 0.12, 480, 1180),
            (0.36, 0.06, 1740, 320),
            (0.46, 0.16, 860, 140),
            (0.66, 0.08, 1520, 740),
        ]):
            i0 = int(st * SR)
            m = int(d * SR)
            tl = np.linspace(0, d, m, endpoint=False)
            fr = np.linspace(f0, f1, m)
            ph = 2 * np.pi * np.cumsum(fr) / SR
            tone = 0.55 * np.sign(np.sin(ph)) * 0.35 + 0.55 * np.sin(ph)
            nz = _butter(rng.standard_normal(m), (1400, 6200), "band") * 0.25
            env = np.exp(-tl * 18.0) * (1 - np.exp(-tl * 400.0))
            mono[i0:i0 + m] += (tone + nz) * env * (0.85 if idx % 2 == 0 else 0.65)
        mono = _butter(mono, 5400, "low")
        return _stereo_pair(mono, spread=0.35, delay_ms=5.0)

    def build_capsule_eject():
        dur = 0.85
        t = np.linspace(0, dur, int(SR * dur), endpoint=False)
        thump = np.sin(2 * np.pi * (165 * np.exp(-t * 14) + 42) * t) * np.exp(-t * 7.5) * 0.88
        bolt = _butter(rng.standard_normal(t.size), (1100, 4200), "band") * np.exp(-t * 32.0) * 0.65
        hiss = _butter(rng.standard_normal(t.size), (1800, 6800), "band") * np.exp(-t * 3.8) * (1 - np.exp(-t * 120)) * 0.35
        mono = thump + bolt + hiss
        return _stereo_pair(mono, spread=0.14, delay_ms=6.0)

    def build_wraith_implode():
        dur = 1.65
        t = np.linspace(0, dur, int(SR * dur), endpoint=False)
        # Inward suction sweep (0..0.55 s) -> silent core collapse (0.55..1.65 s)
        suck = np.where(t < 0.55, (t / 0.55) ** 2.0, 0.0)
        nz_in = _butter(rng.standard_normal(t.size), (160, 2400), "band") * suck * 0.55
        tt = np.maximum(0.0, t - 0.54)
        f_col = 720.0 * np.exp(-tt * 5.2) + 32.0
        ph = 2 * np.pi * np.cumsum(f_col) / SR
        collapse = np.sin(ph) * np.exp(-tt * 2.6) * (1 - np.exp(-tt * 140)) * 0.82
        sub = np.sin(2 * np.pi * 46.0 * tt) * np.exp(-tt * 2.2) * 0.55 * (t >= 0.54)
        shimmer = 0.20 * np.sin(2 * np.pi * 1980.0 * tt) * np.exp(-tt * 4.5) * (t >= 0.54)
        mono = nz_in + collapse + sub + shimmer
        return _stereo_pair(mono, spread=0.28, delay_ms=13.0)

    def build_beacon_pulse():
        dur = 1.15
        n = int(SR * dur)
        t = np.linspace(0, dur, n, endpoint=False)
        mono = np.zeros(n)
        for st in (0.04, 0.38):
            i0 = int(st * SR)
            m = int(0.13 * SR)
            tl = np.linspace(0, 0.13, m, endpoint=False)
            env = (1 - np.exp(-tl * 260.0)) * np.exp(-np.maximum(0.0, tl - 0.095) * 90.0)
            tone = 0.78 * np.sin(2 * np.pi * 1040.0 * tl) + 0.14 * np.sin(2 * np.pi * 2080.0 * tl)
            mono[i0:i0 + m] += tone * env * 0.72
        # Subtle warm analog tape floor + faint vital-sign pulse beneath
        hiss = _butter(rng.standard_normal(n), (500, 3400), "band") * 0.022
        vital = 0.09 * np.sin(2 * np.pi * 58.0 * t) * (np.exp(-((t - 0.09) ** 2) / 0.002) + 0.7 * np.exp(-((t - 0.25) ** 2) / 0.002))
        mono = mono + hiss + vital
        return _stereo_pair(mono, spread=0.06, delay_ms=4.0)

    def build_tug_clamp():
        dur = 1.32
        t = np.linspace(0, dur, int(SR * dur), endpoint=False)
        # Hydraulic groan (0..0.48 s) -> heavy metallic jaw lock (0.48 s)
        groan_env = np.where(t < 0.48, (1 - np.exp(-t * 18)) * np.exp(-np.maximum(0, t - 0.38) * 28), 0.0)
        groan = (0.35 * np.sin(2 * np.pi * 88 * t) + 0.22 * np.sin(2 * np.pi * 134 * t)) * groan_env
        tt = np.maximum(0.0, t - 0.48)
        on = (t >= 0.48).astype(np.float64)
        clang = (
            0.78 * np.sin(2 * np.pi * (122 * np.exp(-tt * 9.5) + 48) * tt) * np.exp(-tt * 5.2)
            + 0.36 * np.sin(2 * np.pi * 418 * tt) * np.exp(-tt * 14.0)
            + 0.22 * np.sin(2 * np.pi * 684 * tt) * np.exp(-tt * 19.0)
            + _butter(rng.standard_normal(t.size), (280, 2600), "band") * np.exp(-tt * 16.0) * 0.45
        ) * on
        mono = groan + clang
        return _stereo_pair(mono, spread=0.18, delay_ms=7.0)

    builders = {
        "prolog_sfx_burst_ping.mp3": build_burst_ping,
        "prolog_sfx_phase_charge.mp3": build_phase_charge,
        "prolog_sfx_phase_snap.mp3": build_phase_snap,
        "prolog_sfx_stack_glitch.mp3": build_stack_glitch,
        "prolog_sfx_capsule_eject.mp3": build_capsule_eject,
        "prolog_sfx_wraith_implode.mp3": build_wraith_implode,
        "prolog_sfx_beacon_pulse.mp3": build_beacon_pulse,
        "prolog_sfx_tug_clamp.mp3": build_tug_clamp,
    }
    for name, fn in builders.items():
        out = SFX_DIR / name
        if out.exists() and not force:
            print(f"  SKIP {name} (exists; use --force to regenerate)")
            continue
        dur = _write_stereo_mp3(out, fn())
        kb = out.stat().st_size / 1024.0
        print(f"  OK   {name:32s} {dur:4.2f}s  {kb:6.1f} KB")


# --------------------------------------------------------------------------------------
#  Helpers for Gemini Interactions REST API
# --------------------------------------------------------------------------------------
def _sanitize(text: str, key: str) -> str:
    return text.replace(key, "[REDACTED]") if key else text


def _post_json(url: str, payload: dict, api_key: str, timeout: int = 900) -> dict:
    req = urllib.request.Request(
        url,
        data=json.dumps(payload).encode("utf-8"),
        headers={"Content-Type": "application/json", "x-goog-api-key": api_key},
        method="POST",
    )
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            return json.loads(resp.read().decode("utf-8"))
    except urllib.error.HTTPError as e:
        detail = _sanitize(e.read().decode("utf-8", errors="replace")[:600], api_key)
        raise RuntimeError(f"HTTP {e.code}: {detail}") from None


def _get_json(url: str, api_key: str, timeout: int = 60) -> dict:
    req = urllib.request.Request(url, headers={"x-goog-api-key": api_key}, method="GET")
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8"))


def _download_bytes(url: str, api_key: str, timeout: int = 300) -> bytes:
    req = urllib.request.Request(url, headers={"x-goog-api-key": api_key}, method="GET")
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return resp.read()


def _extract_media(data: dict, media_type: str) -> dict | None:
    for container_key in ("steps", "outputs"):
        items = data.get(container_key)
        if not isinstance(items, list):
            continue
        for item in items:
            if not isinstance(item, dict):
                continue
            if item.get("type") == media_type and (item.get("data") or item.get("uri")):
                return item
            for part in item.get("content", []) or []:
                if isinstance(part, dict) and part.get("type") == media_type and (part.get("data") or part.get("uri")):
                    return part
    return None


def _save_video(part: dict, out_path: Path, api_key: str) -> None:
    out_path.parent.mkdir(parents=True, exist_ok=True)
    if part.get("data"):
        out_path.write_bytes(base64.b64decode(part["data"]))
        return
    uri = part.get("uri") or ""
    m = re.search(r"files/([a-zA-Z0-9_-]+)", uri)
    if m:
        fid = m.group(1)
        for attempt in range(60):
            info = _get_json(f"{FILES_API_BASE}/files/{fid}", api_key)
            state = info.get("state")
            if isinstance(state, dict):
                state = state.get("name")
            if state in (None, "ACTIVE"):
                break
            if state == "FAILED":
                raise RuntimeError(f"Files processing FAILED for files/{fid}")
            if attempt % 4 == 0:
                print(f"    waiting files/{fid} ({state})...")
            time.sleep(3.0)
        out_path.write_bytes(_download_bytes(f"{FILES_DOWNLOAD_BASE}/files/{fid}:download?alt=media", api_key))
        return
    sep = "&" if "?" in uri else "?"
    out_path.write_bytes(_download_bytes(f"{uri}{sep}alt=media", api_key))


# --------------------------------------------------------------------------------------
#  Stage 2: 28 German voiceovers via Gemini 3.8 Flash TTS
# --------------------------------------------------------------------------------------
def _call_tts(api_key: str, model: str, voice: str, style: str, text: str) -> bytes:
    payload = {
        "model": model,
        "input": [{
            "type": "user_input",
            "content": [{
                "type": "text",
                "text": text,
                "annotations": [{"type": "speech_metadata", "style": style}],
            }],
        }],
        "response_format": {"type": "audio"},
        "generation_config": {"speech_config": [{"voice": voice}]},
    }
    for attempt in range(8):
        try:
            data = _post_json(INTERACTIONS_URL, payload, api_key, timeout=90)
            part = _extract_media(data, "audio")
            if part and part.get("data"):
                return base64.b64decode(part["data"])
            raise RuntimeError(f"No audio output in response: {list(data.keys())}")
        except RuntimeError as err:
            msg = str(err)
            if any(c in msg for c in ("HTTP 429", "HTTP 500", "HTTP 503")) and attempt < 7:
                m = re.search(r"retry in (\d+(?:\.\d+)?)s", msg, flags=re.IGNORECASE)
                if m:
                    wait = min(90.0, float(m.group(1)) + 2.0)
                else:
                    wait = min(65.0, 6.0 * (2 ** attempt))
                print(f"  retrying in {wait:.0f}s ({msg})", file=sys.stderr, flush=True)
                time.sleep(wait)
                continue
            raise


def _write_pcm_mp3(path: Path, raw: bytes, sr: int = 24000) -> float:
    path.parent.mkdir(parents=True, exist_ok=True)
    wav = path.with_suffix(".wav")
    if raw[:4] == b"RIFF":
        wav.write_bytes(raw)
        with wave.open(str(wav), "rb") as wf:
            dur = wf.getnframes() / float(wf.getframerate() or sr)
    else:
        with wave.open(str(wav), "wb") as wf:
            wf.setnchannels(1)
            wf.setsampwidth(2)
            wf.setframerate(sr)
            wf.writeframes(raw)
        dur = len(raw) / float(sr * 2)
    _wav_to_mp3(wav, path)
    return dur


def _call_voxtral_tts(api_key: str, model: str, voice_id: str, text_input: str, expressiveness: float) -> bytes:
    payload = {
        "model": model,
        "input": text_input,
        "voice_id": voice_id,
        "response_format": "wav",
        "expressiveness": expressiveness,
    }
    body = json.dumps(payload).encode("utf-8")
    for attempt in range(6):
        req = urllib.request.Request(
            MISTRAL_SPEECH_URL,
            data=body,
            headers={
                "Content-Type": "application/json",
                "Authorization": f"Bearer {api_key}",
            },
            method="POST",
        )
        try:
            with urllib.request.urlopen(req, timeout=90) as resp:
                raw = resp.read()
                if raw[:4] == b"RIFF":
                    return raw
                data = json.loads(raw.decode("utf-8"))
                audio_b64 = data.get("audio_data") or data.get("audio")
                if not audio_b64:
                    raise RuntimeError(f"No audio_data in Voxtral response: {list(data.keys())}")
                return base64.b64decode(audio_b64)
        except urllib.error.HTTPError as e:
            detail = _sanitize(e.read().decode("utf-8", errors="replace")[:600], api_key)
            if e.code in (429, 500, 502, 503) and attempt < 5:
                wait = min(45.0, 4.0 * (2 ** attempt))
                print(f"  retrying Voxtral in {wait:.0f}s (HTTP {e.code}: {detail})", file=sys.stderr, flush=True)
                time.sleep(wait)
                continue
            raise RuntimeError(f"Mistral Voxtral HTTP {e.code}: {detail}") from None
    raise RuntimeError("Mistral Voxtral failed after retries")


def _apply_cutoff_burst(wav_bytes: bytes) -> bytes:
    import io
    import numpy as np

    with wave.open(io.BytesIO(wav_bytes), "rb") as wf:
        nch = wf.getnchannels()
        sw = wf.getsampwidth()
        sr = wf.getframerate()
        frames = wf.readframes(wf.getnframes())
    if sw != 2:
        return wav_bytes
    pcm = np.frombuffer(frames, dtype=np.int16).astype(np.float32) / 32768.0
    if nch > 1:
        pcm = pcm.reshape(-1, nch).mean(axis=1)
    # Trim trailing silence above -45 dBFS so the break happens mid-breath
    thresh = 10 ** (-45.0 / 20.0)
    idx = np.where(np.abs(pcm) > thresh)[0]
    if len(idx) > 0:
        end = min(len(pcm), int(idx[-1]) + int(0.015 * sr))
        pcm = pcm[:end]
    # Hard 12 ms voice cut + 0.22 s analog radio static burst / carrier drop
    cut = min(len(pcm), int(0.012 * sr))
    if cut > 0:
        pcm[-cut:] *= np.linspace(1.0, 0.25, cut, dtype=np.float32)
    rng = np.random.default_rng(260118)
    burst_n = int(0.22 * sr)
    t = np.arange(burst_n, dtype=np.float32) / float(sr)
    noise = rng.standard_normal(burst_n).astype(np.float32)
    # Simple one-pole high/low shaping for harsh VHF static pop
    shaped = np.empty_like(noise)
    acc = 0.0
    for i in range(burst_n):
        acc = 0.62 * acc + 0.38 * noise[i]
        shaped[i] = acc
    burst = shaped * 0.55
    # Sharp carrier whine dropping off into dead air
    whine = 0.14 * np.sin(2.0 * np.pi * (1450.0 * t - 2600.0 * t * t))
    tail_env = np.clip(1.0 - (t / 0.22) ** 3.2, 0.0, 1.0)
    tail_env[-int(0.03 * sr):] *= np.linspace(1.0, 0.0, int(0.03 * sr), dtype=np.float32)
    burst = np.clip((burst + whine) * tail_env, -0.95, 0.95)
    out = np.concatenate([pcm, burst])
    out_i16 = np.clip(out * 32767.0, -32768, 32767).astype(np.int16)
    buf = io.BytesIO()
    with wave.open(buf, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(out_i16.tobytes())
    return buf.getvalue()


def run_voxtral(args: argparse.Namespace, api_key: str) -> None:
    selected = [c for c in VOXTRAL_CLAIRE_CLIPS if not args.only or any(c[0].startswith(p) for p in args.only)]
    print(f"\n=== [VOXTRAL] {args.voxtral_model} / {args.voxtral_voice} ({len(selected)} Claire clips) ===")
    if args.dry_run:
        for stem, text_input, expr, cutoff in selected:
            print(f"  {stem:34s} expr={expr:.1f} cutoff={cutoff}  {text_input[:68]}")
        return
    for idx, (stem, text_input, expr, cutoff) in enumerate(selected, 1):
        out = SFX_DIR / f"{stem}.mp3"
        if out.exists() and not args.force:
            print(f"  [{idx:02d}/{len(selected):02d}] SKIP {out.name} (use --force to overwrite)", flush=True)
            continue
        raw = _call_voxtral_tts(api_key, args.voxtral_model, args.voxtral_voice, text_input, expr)
        if cutoff:
            raw = _apply_cutoff_burst(raw)
        dur = _write_pcm_mp3(out, raw)
        kb = out.stat().st_size / 1024.0
        tag = " +cutoff" if cutoff else ""
        print(f"  [{idx:02d}/{len(selected):02d}] OK   {out.name:36s} expr={expr:.1f}{tag:8s} {dur:5.2f}s  {kb:6.1f} KB", flush=True)
        if args.pace > 0 and idx < len(selected):
            time.sleep(args.pace)


def run_voices(args: argparse.Namespace, api_key: str) -> None:
    selected = [c for c in PROLOG_CLIPS if not args.only or any(c[0].startswith(p) for p in args.only)]
    chars = sum(len(c[3]) for c in selected)
    print(f"\n=== [2/3] VOICES: {args.tts_model} ({len(selected)} clips, {chars} chars) ===")
    if args.dry_run:
        for stem, voice, _style, text in selected:
            print(f"  {stem:34s} [{voice:8s}]  {text[:68]}")
        return

    def render_one(idx: int, clip):
        stem, voice, style, text = clip
        out = SFX_DIR / f"{stem}.mp3"
        if out.exists() and not args.force:
            return f"[{idx:02d}/{len(selected):02d}] SKIP {out.name}"
        raw = _call_tts(api_key, args.tts_model, voice, style, text)
        dur = _write_pcm_mp3(out, raw)
        if args.pace > 0:
            time.sleep(args.pace)
        return f"[{idx:02d}/{len(selected):02d}] OK   {out.name:36s} [{voice:8s}] {dur:4.2f}s"

    workers = max(1, min(6, args.workers))
    with ThreadPoolExecutor(max_workers=workers) as pool:
        futs = [pool.submit(render_one, i, c) for i, c in enumerate(selected, 1)]
        for fut in as_completed(futs):
            print(" ", fut.result(), flush=True)


# --------------------------------------------------------------------------------------
#  Stage 3: 3 × 16 s (6 × 8 s) Gemini Omni 1.2 Flash cinema reels (EEA-safe)
# --------------------------------------------------------------------------------------
def run_videos(args: argparse.Namespace, api_key: str) -> None:
    chosen = [seq for seq in VIDEO_SEQUENCES if not args.seq or seq["key"] in args.seq]
    print(f"\n=== [3/3] VIDEOS: {args.video_model} ({len(chosen)} × 16 s = {len(chosen) * 2} × 8 s, {args.resolution}) ===")
    missing = 0
    for seq in chosen:
        print(f"\n  {seq['title']}")
        for label, path in seq["refs"]:
            if path.exists():
                print(f"    ref: {label:<34s} -> {path.relative_to(ROOT)} ({path.stat().st_size / 1024:.1f} KB)")
            else:
                missing += 1
                print(f"    ref: {label:<34s} -> MISSING ({path})")
        print(f"    out: {seq['reel_a'].relative_to(ROOT)}  +  {seq['reel_b'].relative_to(ROOT)}")
    if missing:
        raise FileNotFoundError(f"{missing} reference image(s) missing.")
    if args.dry_run:
        print("\n  note: multi-turn previous_interaction_id works in EEA/DE (no external video upload).")
        return

    for seq in chosen:
        reel_a: Path = seq["reel_a"]
        reel_b: Path = seq["reel_b"]
        if reel_a.exists() and reel_b.exists() and not args.force:
            print(f"  SKIP {seq['key']}: both reels already exist (pass --force to regenerate).")
            continue

        parts = []
        for _label, path in seq["refs"]:
            mime = mimetypes.guess_type(str(path))[0] or "image/webp"
            parts.append({"type": "image", "data": base64.b64encode(path.read_bytes()).decode("ascii"), "mime_type": mime})
        parts.append({"type": "text", "text": seq["prompt_a"]})

        print(f"\n  [{seq['key']}] Turn 1/2: rendering 8s {reel_a.name} ({args.resolution})...", flush=True)
        t0 = time.time()
        resp1 = _post_json(
            INTERACTIONS_URL,
            {
                "model": args.video_model,
                "input": parts,
                "response_format": {"type": "video", "aspect_ratio": "16:9", "duration": "8s", "resolution": args.resolution, "delivery": "uri"},
            },
            api_key,
            timeout=900,
        )
        iid = resp1.get("id")
        vid1 = _extract_media(resp1, "video")
        if not vid1:
            raise RuntimeError(f"{reel_a.name}: no video output returned.")
        _save_video(vid1, reel_a, api_key)
        print(f"    saved {reel_a.name} ({reel_a.stat().st_size / (1024 * 1024):.2f} MB in {time.time() - t0:.1f}s)")

        if not iid:
            raise RuntimeError(f"{reel_a.name}: missing interaction id; cannot extend Turn 2.")
        print(f"  [{seq['key']}] Turn 2/2: extending +8s {reel_b.name} via {iid}...", flush=True)
        t1 = time.time()
        resp2 = _post_json(
            INTERACTIONS_URL,
            {
                "model": args.video_model,
                "previous_interaction_id": iid,
                "input": [{"type": "text", "text": seq["prompt_b"]}],
                "response_format": {"type": "video", "duration": "8s", "resolution": args.resolution, "delivery": "uri"},
            },
            api_key,
            timeout=900,
        )
        vid2 = _extract_media(resp2, "video")
        if not vid2:
            raise RuntimeError(f"{reel_b.name}: no video output returned (Part A kept at {reel_a.name}).")
        _save_video(vid2, reel_b, api_key)
        print(f"    saved {reel_b.name} ({reel_b.stat().st_size / (1024 * 1024):.2f} MB in {time.time() - t1:.1f}s)")


def main() -> int:
    ap = argparse.ArgumentParser(description="Space 2601AE Prologue media pipeline (SFX + TTS voices + Mistral Voxtral Claire + 6×8s Omni videos).")
    ap.add_argument("--all", action="store_true", help="Run SFX + voices + videos")
    ap.add_argument("--sfx", action="store_true", help="Generate 8 local 48 kHz stereo SFX as MP3 (no API key needed)")
    ap.add_argument("--voices", action="store_true", help="Generate German voiceovers via Gemini 3.8 Flash TTS")
    ap.add_argument("--voxtral", action="store_true", help="Generate 5 emotional French-accented Claire clips via Mistral Voxtral TTS")
    ap.add_argument("--videos", action="store_true", help="Generate 3×16 s (6×8 s) reels via Gemini Omni 1.2 Flash")
    ap.add_argument("--seq", nargs="*", choices=["opening", "jump", "salvage"], help="Filter video sequences")
    ap.add_argument("--only", nargs="*", help="Filter voice clips by prefix")
    ap.add_argument("--resolution", choices=["720p", "1080p", "4k"], default="1080p")
    ap.add_argument("--tts-model", default=DEFAULT_TTS_MODEL)
    ap.add_argument("--voxtral-model", default=DEFAULT_VOXTRAL_MODEL)
    ap.add_argument("--voxtral-voice", default=DEFAULT_VOXTRAL_VOICE)
    ap.add_argument("--video-model", default=DEFAULT_VIDEO_MODEL)
    ap.add_argument("--workers", type=int, default=1)
    ap.add_argument("--pace", type=float, default=1.0)
    ap.add_argument("--force", action="store_true")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()

    do_sfx = args.all or args.sfx
    do_voices = args.all or args.voices
    do_voxtral = args.voxtral
    do_videos = args.all or args.videos
    if not (do_sfx or do_voices or do_voxtral or do_videos):
        do_sfx = do_voices = do_videos = True

    api_key = os.environ.get("GEMINI_API_KEY") or os.environ.get("GOOGLE_API_KEY") or ""
    mistral_key = os.environ.get("MISTRAL_API_KEY") or ""
    if not args.dry_run and (do_voices or do_videos) and not api_key:
        print(
            "ERROR: GEMINI_API_KEY is not set.\n"
            "  Run local SFX anytime without a key:\n"
            "    py tools/generate-prologue-media.py --sfx\n"
            "  For voices & videos, set your key first:\n"
            '    $env:GEMINI_API_KEY = "AIza..."\n',
            file=sys.stderr,
        )
        return 2
    if not args.dry_run and do_voxtral and not mistral_key:
        print("ERROR: MISTRAL_API_KEY is not set.", file=sys.stderr)
        return 2

    if do_sfx:
        run_sfx(args.force, args.dry_run)
    if do_voices:
        run_voices(args, api_key)
    if do_voxtral:
        run_voxtral(args, mistral_key)
    if do_videos:
        run_videos(args, api_key)

    print("\nDone. src/Prologue.fs automatically loads prolog_sfx_*.mp3, prolog_*.mp3, and prolog-0[1-3][ab]-*.mp4.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
