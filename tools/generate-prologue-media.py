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

  2. --voices  Generate all 31 German voiceover clips (prolog_01..prolog_28)
               via Gemini 3.8 Flash TTS (Interactions REST API) ->
               public/assets/sfx/<clipId>.mp3

  2b. --voxtral Generate all 31 German voiceover clips (prolog_01..prolog_28)
               via Mistral Voxtral 3 (voxtral-mini-tts-3-1) with inline
               emotion/pace tags, per-character ref_audio cloning from clean
               German samples, emotional fr_marie_* presets for Claire (Silex),
               combat-radio compression/beds, and hard analog cutoffs ->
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
import importlib.util
import json
import mimetypes
import os
import re
import shutil
import subprocess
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
DEFAULT_VOXTRAL_MODEL = "voxtral-mini-tts-3-1"
DEFAULT_VOXTRAL_VOICE = "fr_marie_neutral"
ELEVENLABS_SFX_URL = "https://api.elevenlabs.io/v1/sound-generation?output_format=mp3_44100_128"
DEFAULT_ELEVENLABS_SFX_MODEL = "eleven_text_to_sound_v3"
SFX_RAW_DIR = ROOT / "assets-src" / "sfx" / "prologue"  # ElevenLabs-Rohfassungen, siehe tools/master-prologue-sfx.py
INTRO_RAW_DIR = ROOT / "assets-src" / "intro"
SR = 48000

# --------------------------------------------------------------------------------------
#  9 signature Prologue SFX via ElevenLabs Sound Effects v3 (eleven_text_to_sound_v3)
#  Tuple: (filename, duration_seconds, prompt_influence, prompt)
# --------------------------------------------------------------------------------------
ELEVENLABS_SFX_CLIPS: list[tuple[str, float, float, str]] = [
    ("prolog_sfx_burst_ping.mp3", 1.2, 0.55,
     "Ultra-clean encrypted stealth spacecraft burst ping in deep vacuum, crisp glassy crystalline high-tech digital pulse followed by a single muted sub-bass resonance, cold minimalist sci-fi telemetry, completely dry, no music, no voices"),
    ("prolog_sfx_phase_charge.mp3", 2.8, 0.55,
     "Sci-fi stealth fighter gateless phase-jump drive charging up rapidly, rising deep sub-bass electromagnetic hum layered with crackling high-voltage plasma harmonics building intense tension and stopping abruptly at peak charge, dark cinematic hard sci-fi, no music"),
    ("prolog_sfx_phase_snap.mp3", 1.6, 0.55,
     "Violent sci-fi spatial rift phase-jump snap in space, brief sharp vacuum suction followed immediately by a massive chest-shaking sub-bass tear and crackling high-energy discharge fading into hollow void resonance, cinematic hard sci-fi, no music"),
    ("prolog_sfx_stack_glitch.mp3", 1.2, 0.55,
     "Chilling cyberpunk neural cortical-stack memory lock and data corruption glitch, sharp staggered digital static tears, brief crisp electronic relay lock-in clicks, and a cold heavy low-frequency shutdown thump, clinical dark sci-fi, no music, no voice"),
    ("prolog_sfx_capsule_eject.mp3", 1.3, 0.55,
     "Heavy aerospace escape pod ejection from a starship hull, sharp metallic pyrotechnic explosive bolts shearing followed by heavy pneumatic piston thump and cold compressed nitrogen RCS gas venting hiss, grounded industrial sci-fi, no music"),
    ("prolog_sfx_wraith_implode.mp3", 2.2, 0.55,
     "Stealth spacecraft traceless vacuum implosion, accelerating inward airless energy suction snapping into a tiny dead silence then collapsing inward with a deep hollow sub-bass gravity drop and faint fading crystalline shimmer, no debris explosion, cinematic sci-fi, no music"),
    ("prolog_sfx_beacon_pulse.mp3", 1.2, 0.72,
     "Isolated vintage spacecraft emergency radio beacon sound, two short clean crisp identical electronic beep tones (beep, pause, beep) at a steady medium-high pitch in a completely quiet room with extremely subtle faint radio hiss, clean narrow-band hardware telemetry, no static burst, no screeching, no music, no voice"),
    ("prolog_sfx_tug_clamp.mp3", 1.8, 0.55,
     "Rusted heavy industrial ore-tug hydraulic grapple arms groaning under pressure for half a second then slamming shut onto a hollow metal escape capsule with a solid heavy steel mechanical clamp impact and latch lock, grounded industrial sci-fi, no music"),
    ("prolog_sfx_arc_lance.mp3", 0.8, 0.60,
     "High-voltage sci-fi chain-lightning arc lance weapon discharge, sudden sharp electric plasma whip crack with heavy sub-bass punch and sizzling crackling blue electrical arc tail, crisp punchy combat SFX, no music"),
    # --- Übergang Prolog -> Spiel (DREHBUCH_UEBERGANG_2601AE.md, Tonpaket T1-T5) ---
    ("kestrel_sfx_hatch.mp3", 2.6, 0.60,
     "Rusted metal pry bar scraping and popping a sealed space escape capsule hatch open right at the start, immediate metallic impact followed by pressurized seal hiss and heavy steel lid creaking open on rusty industrial hinges, grounded hard sci-fi foley, no music, no voice"),
    ("kestrel_amb_dock2.mp3", 26.0, 0.55,
     "Quiet dark industrial asteroid mining depot hangar ambience, deep low ventilation rumble, warm subtle sodium-lamp hum, faint dripping condensation water, rare distant metallic clank and muffled hydraulic sigh, distant soft room tone leaving vocal midrange clear, zero speech, no music"),
    ("kestrel_sfx_scan_line.mp3", 0.5, 0.65,
     "Vintage analog handheld industrial scanner readout, brief dry mechanical relay click and tiny dot-matrix printer chatter followed immediately by one short warm slightly detuned amber CRT beep, grounded lo-fi hardware telemetry, no music, no voice"),
    ("kestrel_sfx_stamp.mp3", 0.9, 0.65,
     "Heavy mechanical steel ID embosser stamp slamming immediately at start in two crisp stages, heavy lever clunk and solid steel punch impact followed by two short dry mechanical relay ticks, grounded industrial dock hardware, no music, no voice"),
    # The air of a man without a number (KestrelWake.fs, films B and C).
    ("kestrel_sfx_klappe.mp3", 2.2, 0.62,
     "Heavy steel ventilation louvers slam shut in a rusty industrial shaft right at the start, hard metal clack with a short rattle, the rushing air stream that was blowing is cut off and dies into a falling hollow duct sigh, then silence, grounded industrial foley, no music, no voice"),
    ("kestrel_sfx_klopfen.mp3", 1.0, 0.70,
     "Two quick separate knuckle knocks on a small sheet metal box, knock knock, starting immediately, dry close foley, short and tight, silence afterwards, no music, no voice"),
    ("kestrel_sfx_kette.mp3", 1.6, 0.65,
     "A stamped steel dog tag drops on its ball chain right at the start, the chain snaps tight with a small bright metallic jingle, the tag swings and ticks softly against the beads, close dry foley, no music, no voice"),
    ("kestrel_sfx_luft.mp3", 4.0, 0.60,
     "Stuck steel ventilation louvers creak and clack open right at the start, then a strong warm stream of air rushes back into the room, cloth ribbons flutter in it, the stream settles to a soft steady breeze and fades, grounded industrial foley, no music, no voice"),
    ("prolog_sfx_stack_memory.mp3", 5.2, 0.62,
     "Underwater muffled memory fragments of a space battle, distant dull low-passed explosions, cut-off radio squelch, muted distorted cockpit alarm tone, each fragment cut abruptly by a cold sharp electronic memory-sealing click, ending with one final crisp sealing click into complete dead vacuum silence, dark clinical sci-fi, no music, no voice"),
]

# --------------------------------------------------------------------------------------
#  Mistral Voxtral 3.1 (voxtral-mini-tts-3-1) clips for the prologue and the Kestrel scene.
#  The words must match the cues in PrologueSimulation.fs and KestrelWake.fs.
#  Voice spec:
#    ("char", id)          -> voice of that character in tools/voice-bible.json
#    ("preset", voice_id)  -> built-in Mistral voice preset (Claire changes with her mood)
#
#  Tuple: (stem, voice_spec, voxtral_input, expressiveness, flags)
#    flags is a set/string containing any of:
#      "battle" -> speech compression + RMS punch for combat clarity
#      "alarm"  -> subtle (-24 dB) muffled bridge/cockpit stress bed
#      "cutoff" -> hard mid-breath VHF static drop at end of line
#      "cut240" -> with "cutoff": drop the last 240 ms of speech first, so the break falls inside the last word
# --------------------------------------------------------------------------------------
VOXTRAL_CLIPS: list[tuple[str, tuple, str, float, str]] = [
    # --- Banshee and wing, private channel ---
    ("prolog_shadow_two", ("char", "wing_two"),
     "[emotion=calm][pace=moderate] Zwei an Führung. Tarnung steht. Die sehen uns nicht.",
     2.0, ""),
    ("prolog_fta_bollwerk_kontakt", ("char", "brenner"),
     "[emotion=urgent][pace=fast] Bollwerk an Merian! Jäger, elf Uhr hoch!",
     3.5, "battle"),
    ("prolog_fta_kranich_mayday", ("char", "kranich"),
     "[emotion=panicked][pace=fast] Mayday! Mayday! Hier Kranich! Wir brauchen Deckung!",
     3.5, "battle,alarm"),
    ("prolog_shadow_three", ("char", "wing_three"),
     "[emotion=tense][pace=fast] Drei an Führung. Die zerlegen die Eskorte. [emotion=urgent][pace=fast] Greifen wir ein?",
     2.6, ""),
    ("prolog_shadow_order", ("char", "banshee"),
     "[emotion=determined][pace=moderate] Tarnung aufheben. Wir greifen ein.",
     1.5, ""),
    ("prolog_00_banshee_online", ("char", "banshee"),
     "[emotion=calm][pace=moderate] Banshee online.",
     1.5, ""),
    ("prolog_00b_banshee_support", ("char", "banshee"),
     "[emotion=calm][pace=fast] Wir sind hier, um zu unterstützen.",
     1.5, ""),
    ("prolog_00c_claire_contact", ("preset", "fr_marie_excited"),
     "[emotion=surprised][pace=fast] Was? Wo kommt ihr denn plötzlich her? [emotion=urgent][pace=fast] Ach, egal! Hier Silex. Nehmt mir die zwei vom Heck!",
     3.4, "battle"),
    ("prolog_shadow_loss2", ("char", "wraith"),
     "[emotion=calm][pace=moderate] Zwei. Signal verloren.",
     1.4, ""),
    ("prolog_shadow_loss3", ("char", "wraith"),
     "[emotion=calm][pace=moderate] Drei. Signal verloren.",
     1.4, ""),
    # --- WRAITH-SYSTEM (calm, clinical, dry, zero radio bed) ---
    ("prolog_01_wraith_init", ("char", "wraith"),
     "[emotion=calm][pace=moderate] Gefechtsmodus aktiv. Transponder unterdrückt. Waffensysteme bereit.",
     1.4, ""),
    # --- FTA MERIAN (Reyes) ---
    ("prolog_02_osm_ambush", ("char", "reyes"),
     "[emotion=urgent][pace=fast] Merian an gesamten Verband — AETHER-Kontakte aus dem toten Winkel! [emotion=surprised][pace=fast] Wie zum Teufel haben die uns hier draußen geortet?! [emotion=urgent][pace=fast] Alle Schiffe, sofort Gefechtsformation!",
     3.7, "battle,alarm"),
    # --- FTA BOLLWERK (Brenner) ---
    ("prolog_03_wolfram_flank", ("char", "brenner"),
     "[emotion=determined][pace=fast] Bollwerk hat verstanden! Ich schieb den Brechkopf vor eure Steuerbordflanke — die müssen erst durch zehn Meter Stahl, bevor die an eure Kuppel kommen!",
     3.6, "battle"),
    # --- AETHER TARIFF-04 (imperious, demanding, condescending) ---
    ("prolog_04_aether_tariff_open", ("char", "tariff"),
     "[emotion=stern][pace=moderate] Hier Tariff Vier. Triebwerke aus. Waffen sichern.",
     2.45, "aether"),
    # --- AETHER AUDIT-09 (cold sneering contempt) ---
    ("prolog_05_aether_audit_open", ("char", "audit"),
     "[emotion=cold][pace=fast] Tariff Vier, die fliegen weiter. Keine Gefangenen.",
     2.45, "aether"),
    # --- BORA (corvette pilot) ---
    ("prolog_06_rhodium_swarms", ("char", "bora"),
     "[emotion=urgent][pace=fast] Hier Bora! Zwei Schwärme Abfangjäger stürzen von oben rein! Die kleben sich direkt an Silex — deckt ihre Flanke!",
     3.6, "battle"),
    # --- SILEX (Claire) — French accent, emotional tragic arc ---
    ("prolog_07_beryllium_wing", ("preset", "fr_marie_excited"),
     "[emotion=urgent][pace=fast] Hier Silex — Abfangjäger auf Achse zwei! [emotion=curious][pace=fast] Hey, Banshee — keine Ahnung, von welchem Dock du kommst, aber du fliegst sauber! [emotion=determined][pace=fast] Allez, bleib an meinem Flügel — allein fressen die uns!",
     3.4, "battle"),
    ("prolog_07b_beryllium_banter", ("preset", "fr_marie_excited"),
     "[emotion=excited][pace=fast] Haha — magnifique! Hast du gesehen, wie der zerplatzt ist?! [emotion=happy][pace=moderate] Wenn wir hier lebend rauskommen, schuldest du mir ’nen echten Kaffee auf der Merian — [emotion=amused] kein Dock-Zeug!",
     3.5, "battle"),
    # --- HAGEL (heavy rocket fighter) ---
    ("prolog_08_niob_salvo", ("char", "hagel"),
     "[emotion=tense][pace=fast] Hier Hagel, Außenlasten sind raus! [emotion=surprised][pace=fast] Aber das ist kein normaler Zollstreifen — seit wann schicken die für Schmuggelware ganze Jägerstaffeln?!",
     3.5, "battle"),
    # --- FTA KRANICH (damaged tug frigate) ---
    ("prolog_09_iridium_hit", ("char", "kranich"),
     "[emotion=anxious][pace=fast] Kranich unter schwerem Beschuss! Backbord-Tank hat ’nen Volltreffer — wir verlieren Schub! [emotion=urgent][pace=fast] Wenn uns keiner diese Bomber vom Hals hält, gehen wir hoch!",
     4.0, "battle,alarm"),
    # --- FTA MERIAN (Reyes) ---
    ("prolog_10_osm_shields", ("char", "reyes"),
     "[emotion=tense][pace=fast] Kranich, sofort abdrehen hinter die Bollwerk! [emotion=urgent][pace=fast] Unsere Schilde fallen unter fünfzig — die legen jedes Langstreckenband mit Störträgern zu!",
     3.7, "battle"),
    # --- AETHER TARIFF-04 (condescending contempt) ---
    ("prolog_11_aether_tariff_id", ("char", "tariff"),
     "[emotion=confused][pace=moderate] Audit Neun, der schwarze Jäger … dem fehlt die Kennung.",
     2.45, "aether"),
    # --- AETHER AUDIT-09 (ruthless Borg-like erasure order) ---
    ("prolog_12_aether_audit_writeoff", ("char", "audit"),
     "[emotion=stern][pace=moderate] Dann wird ihn keiner vermissen. Vollzug Eins, abschießen.",
     2.45, "aether"),
    # --- SILEX (Claire) ---
    ("prolog_12b_beryllium_hit", ("preset", "fr_marie_angry"),
     "[emotion=angry][pace=fast] Merde! Steuerbord-Triebwerk brennt! Meine Schilde sind weg, ich krieg die nicht mehr aus dem Nacken — verdammt, das sind zu viele! [emotion=urgent][pace=fast] Ich halt die Linie… bleib bei der Merian, hörst du?!",
     4.0, "battle,alarm"),
    # --- BORA (malfunction & abort plea) ---
    ("prolog_12c_bora_malfunction", ("char", "bora"),
     "[emotion=anxious][pace=fast] Warnung — meine Feuerleitung ist tot! Die Sensoren spielen komplett verrückt, ich seh nur noch Störrauschen! [emotion=urgent][pace=fast] Merian, wir halten das nicht durch — wir müssen abbrechen und hier raus!",
     4.0, "battle,alarm"),
    # --- WRAITH-SYSTEM ---
    ("prolog_13_wraith_shields", ("char", "wraith"),
     "[emotion=calm][pace=moderate] Schildintegrität kritisch. Feindliche Feuerleitung priorisiert diese Einheit.",
     1.4, ""),
    # --- FTA BOLLWERK (Brenner) ---
    ("prolog_14_wolfram_capitals", ("char", "brenner"),
     "[emotion=angry][pace=fast] Verdammt nochmal — AETHER-Kreuzer direkt voraus! Das ist ’ne ganze Sperrflotte! Alle Jäger, raus aus der Hauptachse!",
     4.0, "battle,alarm"),
    # --- AETHER TILGUNG (heavy cruiser — supreme imperial arrogance) ---
    ("prolog_15_aether_smilodon", ("char", "tilgung"),
     "[emotion=cold][pace=moderate] Hier Sperrkreuzer Tilgung. Hauptbatterie auf die Merian. Feuer frei.",
     2.45, "aether_cap"),
    # --- HAGEL ---
    ("prolog_16_niob_wolfram_burning", ("char", "hagel"),
     "[emotion=anxious][pace=fast] Bollwerk brennt! Der halbe Bug ist weg — oh Gott, die schneiden einfach durch uns durch!",
     4.0, "battle"),
    # --- FTA BOLLWERK (Brenner — reactor failure & urging Reyes to flee) ---
    ("prolog_16a_bollwerk_flee", ("char", "brenner"),
     "[emotion=angry][pace=fast] Kühlkreislauf drei geplatzt — Reaktor geht durch! [emotion=anxious][pace=fast] Verdammt, die Ruder reagieren nicht mehr, meine Sprungberechnung hängt fest! Reyes — rettet die Merian, verschwindet verdammt noch mal ohne mich!",
     4.0, "battle,alarm"),
    # --- SILEX (Claire) ---
    ("prolog_16b_beryllium_trapped", ("preset", "fr_marie_sad"),
     "[emotion=anxious][pace=fast] Nein, nein, nein… Druckabfall im Cockpit, Steuerung klemmt! [emotion=sad][pace=moderate] Ich komm hier nicht mehr raus… Mon dieu, mein Schub ist tot! [emotion=urgent][pace=fast] Banshee — dreh ab, ich zieh die Staffel auf mich…",
     4.0, "battle,alarm"),
    # --- FTA KRANICH (desperate surrender offer) ---
    ("prolog_16c_kranich_surrender", ("char", "kranich"),
     "[emotion=anxious][pace=fast] AETHER, hört auf — wir ergeben uns! Unsere Schilde sind unten, wir fahren alle Waffen runter! [emotion=urgent][pace=fast] Nehmt die Fracht, nehmt alles — lasst nur die Leute leben!",
     4.0, "battle,alarm"),
    # --- AETHER TILGUNG (cold Borg-style rejection of surrender) ---
    ("prolog_16d_aether_reject", ("char", "tilgung"),
     "[emotion=cold][pace=moderate] Kapitulation abgelehnt. Räumung fortsetzen.",
     2.45, "aether_cap"),
    # --- HAGEL (realization & panic) ---
    ("prolog_16e_hagel_panic", ("char", "hagel"),
     "[emotion=anxious][pace=fast] Die lassen niemanden raus! Mein Antrieb überhitzt — Notausstieg klemmt! [emotion=urgent][pace=fast] Alle fliehen, sofort auseinanderbrechen — die vernichten uns alle!",
     4.0, "battle,alarm"),
    # --- FTA MERIAN (Reyes) — hull breach cutoff ---
    ("prolog_17_osm_breach", ("char", "reyes"),
     "[emotion=anxious][pace=fast] Hüllenbruch am Laborring! Die Kisten — versiegelt die Datenkerne, das darf nicht in deren Beschlagnahme—",
     4.0, "battle,alarm,cutoff"),
    # --- SILEX (Claire) — final warning cutoff ---
    ("prolog_18_beryllium_lost", ("preset", "fr_marie_sad"),
     "[emotion=urgent][pace=fast] Merian ist weg! Alles was noch fliegt — raus hier! [emotion=anxious][pace=fast] Banshee, bitte — lauf! Hinter dir, die schalten alle auf dich—",
     4.0, "battle,alarm,cutoff"),
    # --- WRAITH-SYSTEM (SCHLEIER-0) ---
    ("prolog_19_wraith_multilock", ("char", "wraith"),
     "[emotion=calm][pace=moderate] Mehrfach-Aufschaltung. Ausweichwahrscheinlichkeit: null.",
     1.3, ""),
    ("prolog_20_wraith_schleier", ("char", "wraith"),
     "[emotion=calm][pace=moderate] Steuerung gesperrt. Schleier Null aktiviert.",
     1.4, ""),
    ("prolog_21_wraith_jump", ("char", "wraith"),
     "[emotion=calm][pace=moderate] Kein Tor in Reichweite. Sprung.",
     1.4, ""),
    ("prolog_22_wraith_seal", ("char", "wraith"),
     "[emotion=calm][pace=moderate] Kortikal-Stack versiegelt. Herkunftsdaten gesperrt.",
     1.4, ""),
    ("prolog_23_wraith_destruct", ("char", "wraith"),
     "[emotion=calm][pace=moderate] Kapsel frei. Spurenvernichtung.",
     1.4, ""),
    # --- SCHÜRFER „KALTE ADER“ (grounded outer-rim prospector) ---
    ("prolog_24_ader_hail", ("char", "ader"),
     "[emotion=concerned][pace=moderate] Kestrel, hier Kalte Ader. Ich hab ’ne Kapsel. Hinter Zeche Null.",
     2.45, ""),
    # --- KESTREL DISPO (Voss) ---
    ("prolog_25_voss_check", ("char", "voss"),
     "[emotion=questioning][pace=fast] Hier Voss. Hat die Kapsel ’ne Kennung?",
     2.45, ""),
    # --- SCHÜRFER „KALTE ADER“ ---
    ("prolog_26_ader_anomaly", ("char", "ader"),
     "[emotion=confused][pace=moderate] Da ist keine. Kein Wrack, keine Trümmer. Warte … hörst du das?",
     2.45, ""),
    ("prolog_27_ader_clamp", ("char", "ader"),
     "[emotion=relieved][pace=fast] Hab sie. Da drin atmet jemand.",
     2.45, ""),
    # --- KESTREL DISPO (Voss) ---
    ("prolog_28_voss_dock", ("char", "voss"),
     "[emotion=serious][pace=moderate] Nimm Dock zwei. Und mach die Bake aus.",
     2.45, ""),
    # --- Übergang ins Spiel: Voss und der Pilot an Dock zwei (src/Story/KestrelWake.fs, kein Funkfilter) ---
    ("kestrel_wake_a1_voss", ("char", "voss"),
     "[emotion=friendly][pace=moderate] Ganz ruhig, bleib liegen. Ich bin Voss. Weißt du, wie du heißt?",
     2.4, ""),
    ("kestrel_wake_a2_vier", ("char", "banshee"),
     "[emotion=questioning][pace=moderate] Nein. Wo bin ich?",
     1.7, ""),
    ("kestrel_wake_a3_voss", ("char", "voss"),
     "[emotion=serious][pace=moderate] Auf Kestrel, Dock zwei. Ein Erzschlepper hat deine Kapsel aufgelesen. Und im Register stehst du auch nicht.",
     2.2, ""),
    ("kestrel_wake_b1_vier", ("char", "banshee"),
     "[emotion=questioning][pace=fast] Was war das?",
     1.8, ""),
    ("kestrel_wake_b2_voss", ("char", "voss"),
     "[emotion=serious][pace=fast] Die Lüftung. Die Station bucht jeden Atemzug auf eine Kennung, und du hast keine. Also dreht sie dir die Luft ab.",
     2.3, ""),
    ("kestrel_wake_b3_vier", ("char", "banshee"),
     "[emotion=skeptical][pace=moderate] Dann dreh sie wieder auf.",
     1.7, ""),
    ("kestrel_wake_b4_voss", ("char", "voss"),
     "[emotion=somber][pace=moderate] Kann ich nicht, die Luft gehört Äther. Was hier noch steht, reicht vielleicht zwei Minuten.",
     2.4, ""),
    ("kestrel_wake_b5_voss", ("char", "voss"),
     "[emotion=determined][pace=moderate] Warte, ich hab da was.",
     2.3, ""),
    ("kestrel_wake_b6_voss", ("char", "voss"),
     "[emotion=calm][pace=moderate] Von denen ist keiner zurückgekommen. Ich hab sie nie abgemeldet, deshalb laufen ihre Nummern noch.",
     2.2, ""),
    ("kestrel_wake_c1_voss", ("char", "voss"),
     "[emotion=calm][pace=moderate] Kestrel vier. Die hat Halden gehört, ’nem Kurier. Bei dem war ich zu spät.",
     2.4, ""),
    ("kestrel_wake_c2_vier", ("char", "banshee"),
     "[emotion=questioning][pace=moderate] Ich soll die Nummer von einem Toten nehmen?",
     1.8, ""),
    ("kestrel_wake_c3_voss", ("char", "voss"),
     "[emotion=determined][pace=moderate] Er braucht sie nicht mehr. Du kriegst damit Luft, Sprit und ’nen Liegeplatz, und Äthers Drohnen lassen dich durch.",
     2.4, ""),
    ("kestrel_wake_c4_vier", ("char", "banshee"),
     "[emotion=serious][pace=moderate] Und was willst du dafür?",
     1.7, ""),
    ("kestrel_wake_c5_voss", ("char", "voss"),
     "[emotion=determined][pace=moderate] Dass du sie abarbeitest. Ich hab Fracht hier stehen und zu wenig Piloten.",
     2.3, ""),
    ("kestrel_wake_c6_vier", ("char", "banshee"),
     "[emotion=somber][pace=moderate] Ich weiß nicht mal, ob ich fliegen kann.",
     1.7, ""),
    ("kestrel_wake_c7_voss", ("char", "voss"),
     "[emotion=warm][pace=fast] Du hast in ’ner Pilotenkapsel gelegen, das reicht mir. Los, schieb sie rein, bevor dir schwarz wird.",
     2.3, ""),
    ("kestrel_wake_c8_voss", ("char", "voss"),
     "[emotion=relieved][pace=moderate] Na also. Jetzt atme erst mal durch.",
     2.5, ""),
    ("kestrel_wake_c9_vier", ("char", "banshee"),
     "[emotion=questioning][pace=moderate] Und wie nennst du mich jetzt?",
     1.8, ""),
    ("kestrel_wake_c10_voss", ("char", "voss"),
     "[emotion=warm][pace=moderate] Vier. Das steht drauf, und im Funk versteht’s jeder.",
     2.4, ""),
    ("kestrel_wake_d1_voss", ("char", "voss"),
     "[emotion=determined][pace=moderate] Siehst du die Rümpfe da hinten? Such dir einen aus. Wenn du mit anpackst, kriegen wir ihn wieder hoch.",
     2.3, ""),
    ("kestrel_wake_d2_vier", ("char", "banshee"),
     "[emotion=questioning][pace=moderate] Und wenn ich damit abhaue?",
     1.7, ""),
    ("kestrel_wake_d3_voss", ("char", "voss"),
     "[emotion=serious][pace=moderate] Dann melde ich die Nummer ab, und du stehst wieder ohne Luft da. Aber so schätz ich dich nicht ein.",
     2.3, ""),
    ("kestrel_wake_d4_voss", ("char", "voss"),
     "[emotion=calm][pace=moderate] Und wenn du da draußen Äther begegnest, ruf mich an, bevor du mit denen redest. Mit denen hab ich noch was zu klären.",
     2.4, ""),
    # --- Squad calls during the battle (PrologueWing.squadLines). Short, they yield to every story line ---
    ("squad_two_attack", ("char", "wing_two"),
     "[emotion=calm][pace=fast] Zwei geht links rein.",
     2.0, ""),
    ("squad_two_target", ("char", "wing_two"),
     "[emotion=calm][pace=fast] Zwei sieht dein Ziel. Bin dran.",
     2.0, ""),
    ("squad_two_kill", ("char", "wing_two"),
     "[emotion=calm][pace=moderate] Der ist weg. Zwei zurück an deinem Flügel.",
     2.0, ""),
    ("squad_two_praise", ("char", "wing_two"),
     "[emotion=calm][pace=moderate] Guter Schuss, Führung.",
     2.0, ""),
    ("squad_two_cover", ("char", "wing_two"),
     "[emotion=tense][pace=fast] Dein Schild ist unten. Zwei ist bei dir.",
     2.0, ""),
    ("squad_two_hit", ("char", "wing_two"),
     "[emotion=tense][pace=fast] Zwei hat was abbekommen. Fliegt noch.",
     2.0, ""),
    ("squad_two_bomber", ("char", "wing_two"),
     "[emotion=determined][pace=fast] Bomber erfasst. Wir nehmen ihn in die Zange.",
     2.0, ""),
    ("squad_two_silex", ("char", "wing_two"),
     "[emotion=calm][pace=moderate] Silex hält sich links. Zwei macht ihr Platz.",
     2.0, ""),
    ("squad_three_attack", ("char", "wing_three"),
     "[emotion=determined][pace=fast] Drei kommt von rechts.",
     2.6, ""),
    ("squad_three_target", ("char", "wing_three"),
     "[emotion=determined][pace=fast] Drei schneidet ihm den Weg ab.",
     2.6, ""),
    ("squad_three_kill", ("char", "wing_three"),
     "[emotion=excited][pace=fast] Erledigt! Drei schließt wieder auf.",
     2.6, ""),
    ("squad_three_praise", ("char", "wing_three"),
     "[emotion=excited][pace=fast] Sauber, Führung! Der Nächste.",
     2.6, ""),
    ("squad_three_cover", ("char", "wing_three"),
     "[emotion=urgent][pace=fast] Dreh ab, Führung! Drei hält sie auf.",
     2.6, ""),
    ("squad_three_hit", ("char", "wing_three"),
     "[emotion=tense][pace=fast] Drei getroffen. Ich bleib dran.",
     2.6, ""),
    ("squad_three_bomber", ("char", "wing_three"),
     "[emotion=urgent][pace=fast] Drei ist am Bomber. Los!",
     2.6, ""),
    ("squad_claire_wing", ("preset", "fr_marie_excited"),
     "[emotion=curious][pace=fast] Banshee, deine zwei Leute fliegen verdammt eng! Ich häng mich links dran.",
     3.4, "battle"),
    ("squad_claire_bomber", ("preset", "fr_marie_excited"),
     "[emotion=determined][pace=fast] Allez, alle auf den Bomber!",
     3.4, "battle"),
    ("squad_claire_lost", ("preset", "fr_marie_angry"),
     "[emotion=anxious][pace=fast] Nein … einer von euch ist weg. Ich rück auf, Banshee.",
     3.4, "battle"),
    ("squad_claire_second", ("preset", "fr_marie_excited"),
     "[emotion=determined][pace=fast] Bleib dran, ich nehm den Zweiten!",
     3.4, "battle"),
    ("squad_claire_tail", ("preset", "fr_marie_excited"),
     "[emotion=urgent][pace=fast] Ich nehm dir den vom Heck!",
     3.4, "battle"),
    ("squad_claire_shooter", ("preset", "fr_marie_excited"),
     "[emotion=urgent][pace=fast] Allez, den Schützen nehm ich!",
     3.4, "battle"),
    ("squad_claire_right", ("preset", "fr_marie_excited"),
     "[emotion=urgent][pace=fast] Rechts offen. Ich deck dich!",
     3.4, "battle"),
    ("squad_claire_left", ("preset", "fr_marie_excited"),
     "[emotion=urgent][pace=fast] Links offen. Ich deck dich!",
     3.4, "battle"),
    ("squad_claire_rear", ("preset", "fr_marie_excited"),
     "[emotion=urgent][pace=fast] Schild weg! Ich nehm dein Heck!",
     3.4, "battle"),
    ("squad_claire_front", ("preset", "fr_marie_excited"),
     "[emotion=urgent][pace=fast] Vorne offen. Ich geh dazwischen!",
     3.4, "battle"),
    ("squad_claire_saved", ("preset", "fr_marie_excited"),
     "[emotion=happy][pace=fast] Den hab ich dir abgefangen, Banshee!",
     3.4, "battle"),
    # --- Losses of WRAITH 02 and 03 (PrologueStrike). The falling pilots are cut off inside the last word ---
    ("squad_two_hunted", ("char", "wing_two"),
     "[emotion=urgent][pace=fast] Hier Zwei! Die hängen mir im Heck, ich krieg sie nicht los!",
     2.4, ""),
    ("squad_two_again", ("char", "wing_two"),
     "[emotion=urgent][pace=fast] Da sind neue in meinem Heck! Diesmal sind es drei!",
     2.4, ""),
    ("squad_two_saved", ("char", "wing_two"),
     "[emotion=calm][pace=moderate] Die sind weg. Danke, Führung. Das war knapp.",
     2.0, ""),
    ("squad_two_falls", ("char", "wing_two"),
     "[emotion=anxious][pace=moderate] Triebwerk ist weg. Führung, dreh nicht um. Flieg einfach weiter.",
     2.4, "battle,cutoff,cut340"),
    ("squad_two_grief", ("char", "wing_two"),
     "[emotion=somber][pace=moderate] Drei ist weg. Ich seh nur noch Trümmer.",
     2.2, ""),
    ("squad_three_hunted", ("char", "wing_three"),
     "[emotion=urgent][pace=fast] Drei hier! Ich werd die nicht los! Schieß sie mir vom Heck!",
     2.8, ""),
    ("squad_three_saved", ("char", "wing_three"),
     "[emotion=excited][pace=fast] Weg sind sie! Führung, ich schuld dir was.",
     2.6, ""),
    ("squad_three_falls", ("char", "wing_three"),
     "[emotion=urgent][pace=fast] Volltreffer! Ich halt sie noch gerade. Los, weg hier, Führung.",
     2.8, "cutoff,cut260"),
    ("squad_three_beam", ("char", "wing_three"),
     "[emotion=urgent][pace=fast] Die Tilgung zielt auf mich! Führung, weg von mir! Weg von mir.",
     2.8, "cutoff,cut250"),
    ("squad_three_grief", ("char", "wing_three"),
     "[emotion=anxious][pace=moderate] Zwei, melde dich! … Zwei!",
     2.8, ""),
    ("squad_claire_alone", ("preset", "fr_marie_sad"),
     "[emotion=somber][pace=moderate] Jetzt sind nur noch wir zwei übrig, Banshee. Ich bleib bei dir.",
     3.4, "battle"),
]

# --------------------------------------------------------------------------------------
#  31 approved German Prologue voiceovers (verbatim match with src/Story/Prologue/Prologue.fs)
# --------------------------------------------------------------------------------------
VOSS_RADIO_STYLE = (
    'Professional natural German dialogue. One older male dockyard foreman, age sixty, weathered, sandpapery baritone with a little north German colouring. A normal open speaking voice over machine noise, perfectly intelligible native German. Confident working man, conversational and very present. He has handled a hundred accidents. Rough edges, dry wit and a kind heart. No whispering, panting, "uh", inhalations, hesitation, forced pauses or speaker changes. No background noise. '
)

PROLOG_CLIPS: list[tuple[str, str, str, str]] = [
    ("prolog_01_wraith_init", "Kore",
     "Calm clinical onboard AI voice in crisp standard German, quiet, unhurried, detached, zero radio static, zero melodrama",
     "Gefechtsmodus aktiv. Transponder unterdrückt. Waffensysteme bereit."),
    ("prolog_02_osm_ambush", "Aoede",
     "Natural spoken German, urgent panicked female ship commander shouting during a surprise ambush over combat radio, breathless energy",
     "Merian an gesamten Verband — AETHER-Kontakte aus dem toten Winkel! Wie zum Teufel haben die uns hier draußen geortet?! Alle Schiffe, sofort Gefechtsformation!"),
    ("prolog_03_wolfram_flank", "Fenrir",
     "Natural spoken German, gruff deep weathered male cruiser captain shouting steadily over ship radio, stubborn and protective",
     "Bollwerk hat verstanden! Ich schieb den Brechkopf vor eure Steuerbordflanke — die müssen erst durch zehn Meter Stahl, bevor die an eure Kuppel kommen!"),
    ("prolog_04_aether_tariff_open", "Charon",
     "Natural high-register German, imperious commanding corporate officer speaking with absolute cold superiority and contempt",
     "Hier Tariff Vier. Triebwerke aus. Waffen sichern."),
    ("prolog_05_aether_audit_open", "Orus",
     "Natural high-register German, sneering ice-cold corporate auditor issuing an extermination order with total arrogance",
     "Tariff Vier, die fliegen weiter. Keine Gefangenen."),
    ("prolog_06_rhodium_swarms", "Zephyr",
     "Natural colloquial spoken German, quick urgent female picket corvette pilot reporting incoming interceptors under fire",
     "Hier Bora! Zwei Schwärme Abfangjäger stürzen von oben rein! Die kleben sich direkt an Silex — deckt ihre Flanke!"),
    ("prolog_07_beryllium_wing", "fr_marie_excited",
     "Mistral Voxtral (fr_marie_excited, expressiveness 3.4) — French-accented female wingman pilot, energetic and urgent",
     "Hier Silex — Abfangjäger auf Achse zwei! Hey, Banshee — keine Ahnung, von welchem Dock du kommst, aber du fliegst sauber! Allez, bleib an meinem Flügel — allein fressen die uns!"),
    ("prolog_07b_beryllium_banter", "fr_marie_excited",
     "Mistral Voxtral (fr_marie_excited, expressiveness 3.5) — French-accented female wingman pilot laughing in brief relief",
     "Haha — magnifique! Hast du gesehen, wie der zerplatzt ist?! Wenn wir hier lebend rauskommen, schuldest du mir ’nen echten Kaffee auf der Merian — kein Dock-Zeug!"),
    ("prolog_08_niob_salvo", "Puck",
     "Natural colloquial spoken German, young intense male rocket-fighter pilot sounding stunned by enemy numbers",
     "Hier Hagel, Außenlasten sind raus! Aber das ist kein normaler Zollstreifen — seit wann schicken die für Schmuggelware ganze Jägerstaffeln?!"),
    ("prolog_09_iridium_hit", "Leda",
     "Natural spoken German, panicked urgent female officer on a damaged tug frigate over warning chimes",
     "Kranich unter schwerem Beschuss! Backbord-Tank hat ’nen Volltreffer — wir verlieren Schub! Wenn uns keiner diese Bomber vom Hals hält, gehen wir hoch!"),
    ("prolog_10_osm_shields", "Aoede",
     "Natural spoken German, strained urgent female commander directing a retreat while comms suffer jamming",
     "Kranich, sofort abdrehen hinter die Bollwerk! Unsere Schilde fallen unter fünfzig — die legen jedes Langstreckenband mit Störträgern zu!"),
    ("prolog_11_aether_tariff_id", "Charon",
     "Natural high-register German, mocking imperious corporate officer contemptuous of the crippled convoy",
     "Audit Neun, der schwarze Jäger … dem fehlt die Kennung."),
    ("prolog_12_aether_audit_writeoff", "Orus",
     "Natural high-register German, absolute Borg-like arrogance dismissing the dark fighter as unworthy",
     "Dann wird ihn keiner vermissen. Vollzug Eins, abschießen."),
    ("prolog_12b_beryllium_hit", "fr_marie_angry",
     "Mistral Voxtral (fr_marie_angry, expressiveness 4.0) — French-accented female wingman pilot under heavy fire, angry and desperate",
     "Merde! Steuerbord-Triebwerk brennt! Meine Schilde sind weg, ich krieg die nicht mehr aus dem Nacken — verdammt, das sind zu viele! Ich halt die Linie… bleib bei der Merian, hörst du?!"),
    ("prolog_12c_bora_malfunction", "Zephyr",
     "Natural colloquial spoken German, panicked female picket corvette pilot reporting failing fire control and sensors",
     "Warnung — meine Feuerleitung ist tot! Die Sensoren spielen komplett verrückt, ich seh nur noch Störrauschen! Merian, wir halten das nicht durch — wir müssen abbrechen und hier raus!"),
    ("prolog_13_wraith_shields", "Kore",
     "Calm clinical onboard AI voice in crisp standard German, completely unbothered despite critical damage, quiet and precise",
     "Schildintegrität kritisch. Feindliche Feuerleitung priorisiert diese Einheit."),
    ("prolog_14_wolfram_capitals", "Fenrir",
     "Natural spoken German, gruff deep male cruiser captain shouting urgently over hull rumble, grim shock",
     "Verdammt nochmal — AETHER-Kreuzer direkt voraus! Das ist ’ne ganze Sperrflotte! Alle Jäger, raus aus der Hauptachse!"),
    ("prolog_15_aether_smilodon", "Charon",
     "Deep imperious authoritative German, ruthless Borg-like cruiser commander pronouncing annihilation",
     "Hier Sperrkreuzer Tilgung. Hauptbatterie auf die Merian. Feuer frei."),
    ("prolog_16_niob_wolfram_burning", "Puck",
     "Natural colloquial spoken German, shocked terrified young male pilot watching a cruiser burn in front of him",
     "Bollwerk brennt! Der halbe Bug ist weg — oh Gott, die schneiden einfach durch uns durch!"),
    ("prolog_16a_bollwerk_flee", "Fenrir",
     "Natural spoken German, gruff male cruiser captain desperate and furious as reactor fails, urging flagship to flee",
     "Kühlkreislauf drei geplatzt — Reaktor geht durch! Verdammt, die Ruder reagieren nicht mehr, meine Sprungberechnung hängt fest! Reyes — rettet die Merian, verschwindet verdammt noch mal ohne mich!"),
    ("prolog_16b_beryllium_trapped", "fr_marie_sad",
     "Mistral Voxtral (fr_marie_sad, expressiveness 4.1) — French-accented female wingman pilot trapped with dead engines, terrified and tragic",
     "Nein, nein, nein… Druckabfall im Cockpit, Steuerung klemmt! Ich komm hier nicht mehr raus… Mon dieu, mein Schub ist tot! Banshee — dreh ab, ich zieh die Staffel auf mich…"),
    ("prolog_16c_kranich_surrender", "Leda",
     "Natural spoken German, broken desperate female tug officer pleading for surrender to save her crew",
     "AETHER, hört auf — wir ergeben uns! Unsere Schilde sind unten, wir fahren alle Waffen runter! Nehmt die Fracht, nehmt alles — lasst nur die Leute leben!"),
    ("prolog_16d_aether_reject", "Charon",
     "Deep imperious authoritative German, cold absolute disdain rejecting surrender like an insect",
     "Kapitulation abgelehnt. Räumung fortsetzen."),
    ("prolog_16e_hagel_panic", "Puck",
     "Natural colloquial spoken German, terrified young male pilot panicking as drive overheats and ejection jams",
     "Die lassen niemanden raus! Mein Antrieb überhitzt — Notausstieg klemmt! Alle fliehen, sofort auseinanderbrechen — die vernichten uns alle!"),
    ("prolog_17_osm_breach", "Aoede",
     "Natural spoken German, desperate panicked female commander during hull breach, speaking urgently until her voice cuts off sharply",
     "Hüllenbruch am Laborring! Die Kisten — versiegelt die Datenkerne, das darf nicht in deren Beschlagnahme—"),
    ("prolog_18_beryllium_lost", "fr_marie_sad",
     "Mistral Voxtral (fr_marie_sad, expressiveness 4.0) — French-accented female wingman pilot final warning before abrupt cutoff",
     "Merian ist weg! Alles was noch fliegt — raus hier! Banshee, bitte — lauf! Hinter dir, die schalten alle auf dich—"),
    ("prolog_19_wraith_multilock", "Kore",
     "Calm clinical onboard AI voice in crisp standard German, flat serene delivery right before fatal impact",
     "Mehrfach-Aufschaltung. Ausweichwahrscheinlichkeit: null."),
    ("prolog_20_wraith_schleier", "Kore",
     "Calm serene clinical onboard AI voice in crisp standard German, taking autonomous control with eerie composure",
     "Steuerung gesperrt. Schleier Null aktiviert."),
    ("prolog_21_wraith_jump", "Kore",
     "Calm serene clinical onboard AI voice in crisp standard German, quiet finality on the last word",
     "Kein Tor in Reichweite. Sprung."),
    ("prolog_22_wraith_seal", "Kore",
     "Calm clinical onboard AI voice in crisp standard German, methodical and emotionally blank while sealing the pilot's memory stack",
     "Kortikal-Stack versiegelt. Herkunftsdaten gesperrt."),
    ("prolog_23_wraith_destruct", "Kore",
     "Calm clinical onboard AI voice in crisp standard German, quiet, crisp, zero empathy",
     "Kapsel frei. Spurenvernichtung."),
    ("prolog_24_ader_hail", "Umbriel",
     "Natural colloquial spoken German, tired grounded older outer-rim belt prospector talking casually into an old radio, slightly puzzled",
     "Kestrel, hier Kalte Ader. Ich hab ’ne Kapsel. Hinter Zeche Null."),
    ("prolog_25_voss_check", "Algenib",
     VOSS_RADIO_STYLE + "A short radio call. Direct, professional and clear, one breath.",
     "Hier Voss. Hat die Kapsel ’ne Kennung?"),
    ("prolog_26_ader_anomaly", "Umbriel",
     "Natural colloquial spoken German, grounded belt prospector genuinely puzzled, candid and unhurried",
     "Da ist keine. Kein Wrack, keine Trümmer. Warte … hörst du das?"),
    ("prolog_27_ader_clamp", "Umbriel",
     "Natural colloquial spoken German, quiet relieved older prospector confirming the grapple clamp locked gently",
     "Hab sie. Da drin atmet jemand."),
    ("prolog_28_voss_dock", "Algenib",
     VOSS_RADIO_STYLE + "A short radio reply. Quiet urgency, one breath.",
     "Nimm Dock zwei. Und mach die Bake aus."),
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
    # --- Übergang Prolog → Spiel (DREHBUCH_UEBERGANG_2601AE.md / STORY_MEDIA_REGELN.md: 16 s Still-First, alle stumm) ---
    {
        "key": "kestrel",
        "title": "Film A — „Kestrel · Dock zwei“ (Aufwachen, 2 × 8 s = 16 s, Still-First, stumm)",
        "extract_refs": [
            (INTRO_DIR / "prolog-03b-zange.mp4", 13.0, INTRO_RAW_DIR / "ref_zange_13s.png"),
        ],
        "first_frame": INTRO_RAW_DIR / "key_erwachen_start.png",
        "refs": [
            ("Voss Portrait (Jacket/Ochre Piping)", ROOT / "public" / "assets" / "portraits" / "voss.jpg"),
        ],
        "turn2_refs": [],
        "reel_a": INTRO_RAW_DIR / "kestrel-erwachen-a.mp4",
        "reel_b": INTRO_RAW_DIR / "kestrel-erwachen-b.mp4",
        "out": INTRO_DIR / "kestrel-erwachen.mp4",
        "post_extract": (INTRO_DIR / "kestrel-erwachen.mp4", "end", INTRO_RAW_DIR / "ref_erwachen_end.png"),
        "prompt_a": (
            "Use the first image as the exact starting frame. "
            "Ultra-cinematic hard science-fiction sequence in 16:9 widescreen, 65mm anamorphic film, grounded rust-and-oil "
            "industrial realism like Alien and The Expanse. Pure first-person point of view lying flat inside a dark obsidian "
            "escape capsule, looking straight up at its sealed steel hatch. Strictly NO text, NO subtitles, NO HUD, NO speech, "
            "NO lip movement, NO music, NO lens flare, NO helmet or person in the bottom foreground. "
            "Seconds 0 to 1.2: hold on the razor-thin hairline crack of warm sodium-yellow light across the dark frosted hatch. "
            "Seconds 1.2 to 3.5: a steel pry bar and a worn work glove pry the hatch open in heavy jerks; warm amber sodium "
            "light floods in, frost crystals glitter, cold condensation fog spills outward in soft focus. "
            "At second 2.7 one tiny faint cyan seam along the dark steel capsule rim flickers for 0.3 seconds and dies completely. "
            "Seconds 3.5 to 6: the hatch swings away out of frame; focus pulls onto the rusty steel ceiling girders, cable "
            "bundles, and one slightly swaying warm sodium-amber dock lamp overhead (warm amber exposure bloom only). "
            "Seconds 6 to 8: the weathered man in his sixties from reference 2 (grey stubble, dark worn work jacket with ochre "
            "piping) leans in from the right edge into the right third, backlit by the warm lamp, face and mouth in deep shadow. "
            "Keep the top center and bottom fifth calm and dark."
        ),
        "prompt_b": (
            "Continue seamlessly from the final frame for 8 more seconds in identical 65mm anamorphic hard sci-fi realism, "
            "strictly warm sodium-amber industrial light, rust and oil shadows, cold drifting vapor. Strictly NO text, "
            "NO subtitles, NO HUD, NO speech, NO lip movement, NO blue or teal light. Keep the man in the right third with "
            "his mouth permanently hidden in deep shadow or blocked behind the handheld scanner. "
            "Seconds 0 to 4: in three-quarter profile with lower face in deep shadow, he calmly lifts a battered analog "
            "handheld scanner glowing with abstract warm amber light (NO readable text or symbols) and sweeps it slowly "
            "across the camera lens. "
            "Seconds 4 to 6.5: he lowers the scanner and studies its soft amber glow in half profile, a subtle frown, mouth "
            "still shadowed. "
            "Seconds 6.5 to 8: he stays almost completely still in half profile in the right third as cold vapor drifts "
            "slowly beneath the barely swaying sodium lamp in the upper left. Hold calm for a clean freeze frame."
        ),
    },
    {
        "key": "stack",
        "title": "Film B — „Stack-Versiegelung von innen“ (Phase 4, 8 s, genutzt 5,2 s, stumm)",
        "extract_refs": [
            (INTRO_DIR / "prolog-02b-spurenvernichtung.mp4", 1.5, INTRO_RAW_DIR / "ref_spuren_1_5s.png"),
        ],
        "refs": [
            ("Wraith Cockpit (02b @ 1.5s)", INTRO_RAW_DIR / "ref_spuren_1_5s.png"),
            ("FTA Cruiser Observatory Dome", ROOT / "artifacts" / "sektorflug" / "fta-details.webp"),
            ("FTA Ivory Interceptor", ROOT / "artifacts" / "sektorflug" / "fta-zivilflotte.webp"),
            ("AETHER Capital Ship Line", ROOT / "artifacts" / "sektorflug" / "aether-einsatzflotte.webp"),
            ("Wraith Cyan Reference", ROOT / "artifacts" / "sektorflug" / "wraith-kettenblitz.png"),
        ],
        "reel_a": INTRO_RAW_DIR / "prolog-02c-stack-innen-raw.mp4",
        "reel_b": None,
        "out": INTRO_DIR / "prolog-02c-stack-innen.mp4",
        "prompt_a": (
            "Ultra-cinematic hard science-fiction sequence in 16:9 widescreen, 65mm anamorphic film, cold and clinical. "
            "Strictly NO on-screen text, NO subtitles, NO HUD graphics, NO watermarks, NO speech, NO music, no human face. "
            "Seconds 0 to 0.5: inside the cockpit of a black stealth fighter from the pilot's point of view (reference 1): "
            "blackened glass, pulsing cold cyan protocol light, dead dark asteroids outside. "
            "Seconds 0.5 to 2.1: the image smears into three overexposed, desaturated, silent memory fragments of half a second "
            "each: a glass observatory dome on an ivory-and-ochre cruiser under fire (reference 2); a small ivory interceptor "
            "rolling past close with a burning engine (reference 3); a line of white-and-graphite capital ships opening fire with "
            "white lances (reference 4). Each fragment freezes and cracks along fine glowing cyan seams. "
            "Seconds 2.1 to 2.9: all fragments are pulled into one single horizontal cyan seam across the center of the frame, "
            "closing like a zipper. "
            "Seconds 2.9 to 4.9: the seam closes completely; at second 4.8 one last bright cyan flash. "
            "Seconds 4.9 to 8: black, with a faint cyan afterglow line that fades out by second 5.2, then pure black."
        ),
    },
    {
        "key": "kennung",
        "title": "Film C — „Kestrel-04“ (Kennung aus dem Spind, 2 × 8 s = 16 s, Still-First, stumm)",
        "first_frame": INTRO_RAW_DIR / "key_kennung_start.png",
        "refs": [],
        "turn2_refs": [],
        "reel_a": INTRO_RAW_DIR / "kestrel-kennung-a.mp4",
        "reel_b": INTRO_RAW_DIR / "kestrel-kennung-b.mp4",
        "out": INTRO_DIR / "kestrel-kennung.mp4",
        "prompt_a": (
            "Use this image as the exact starting frame. "
            "Ultra-cinematic hard science-fiction sequence in 16:9 widescreen, 65mm anamorphic film, grounded rust-and-oil "
            "industrial realism like Alien and The Expanse. Strictly warm sodium-amber dock lighting, cold drifting mist, "
            "solid closed steel bulkheads. Strictly NO text, NO labels, NO numbers, NO subtitles, NO HUD, NO speech, NO music. "
            "Keep the camera anchored in this exact single Dock 2 bay room with the dark obsidian capsule rim in the lower-left "
            "foreground and the rusted steel locker on the right. "
            "Seconds 0 to 3.5: the man in the dark jacket with ochre piping (seen strictly from behind, mouth never visible) "
            "smoothly swings the dented rusted steel locker door open. "
            "Seconds 3.5 to 6.5: he reaches inside the dark locker shelf and lifts out a battered, palm-sized metal transponder "
            "module with a completely blank scratched metal face and one chipped corner. "
            "Seconds 6.5 to 8: keeping his back turned, he wipes gray dust off the blank module with his gloved thumb under "
            "the warm amber lamp. Heavy grounded stillness, smooth realistic motion."
        ),
        "prompt_b": (
            "Continue seamlessly from the final frame inside the exact same Dock 2 bay room for 8 more seconds in identical "
            "65mm anamorphic realism, strictly warm sodium-amber light, oil shadows, cold drifting vapor. Strictly NO text, "
            "NO labels, NO HUD, NO speech, NO music. Keep the man turned away so his mouth is never visible. "
            "Seconds 0 to 4: the man turns smoothly and takes two calm steps toward the dark matte-obsidian escape capsule "
            "rim in the lower-left foreground; the camera glides gently left to keep the recessed square transponder port "
            "on the capsule clearly framed. "
            "Seconds 4 to 6.5: he slides the battered blank metal transponder module straight into the square recessed port "
            "and pushes it firmly home until a steel latch clicks shut; a tiny indicator lamp right beside the port turns "
            "steady warm amber. "
            "Seconds 6.5 to 8: his gloved hand eases off the latched module while thin mist drifts slowly past the warm amber "
            "indicator dot. Nearly motionless during the final 1.5 seconds for a clean freeze frame."
        ),
    },
    {
        "key": "wrackplatz",
        "title": "Film D — „Wrackplatz hinter Dock zwei“ (2 × 8 s = 16 s, Still-First, stumm)",
        "first_frame": INTRO_RAW_DIR / "key_wrackplatz_start.png",
        "refs": [],
        "turn2_refs": [],
        "reel_a": INTRO_RAW_DIR / "kestrel-wrackplatz-a.mp4",
        "reel_b": INTRO_RAW_DIR / "kestrel-wrackplatz-b.mp4",
        "out": INTRO_DIR / "kestrel-wrackplatz.mp4",
        "prompt_a": (
            "Use this image as the exact starting frame. "
            "Ultra-cinematic hard science-fiction sequence in 16:9 widescreen, 65mm anamorphic film, grounded rust-and-oil "
            "industrial realism like Alien and The Expanse. Strictly warm sodium-amber floodlights across wet grated floors, "
            "heavy steel girders and solid corrugated roof trusses stretching continuously overhead inside one huge enclosed "
            "indoor mining-depot warehouse. Strictly NO text, NO numbers, NO HUD, NO speech, NO music. "
            "Seconds 0 to 2.5: the man in the right third (seen from behind/three-quarter back view, mouth hidden) gives one "
            "subtle chin nod toward the half-open corrugated steel roller door leading straight into the roofed indoor salvage hall. "
            "Seconds 2.5 to 8: one continuous, slow, heavy 65mm dolly glide forward past him and straight under the half-open "
            "steel roller door into the massive enclosed indoor salvage hangar packed with cable drums, stacked engine casings, "
            "dim stripped freighter hulls, and warm sodium floodlights under the solid steel-trussed warehouse roof."
        ),
        "prompt_b": (
            "Continue seamlessly from the final frame in one continuous slow dolly move deeper inside this exact same massive "
            "enclosed indoor salvage hangar bay, identical 65mm anamorphic realism, heavy steel roof trusses and pipes clearly "
            "overhead, warm sodium-amber floodlights, wet dark floor, cold low mist. Strictly NO cuts, NO text, NO numbers, "
            "NO speech, NO music. "
            "Seconds 0 to 4.5: glide steadily past coiled cable drums and stripped rusted hull ribs; far in the dark rear of "
            "the hall a single distant welder emits tiny warm orange sparks. "
            "Seconds 4.5 to 8: slow gentle deceleration into a calm, nearly still hero frame on one weathered, heavily dented "
            "industrial cutter wreck sitting on skids under a warm overhead sodium lamp, hollow stripped rear engine bay missing "
            "all thruster nozzles, dark scorch marks and completely blank unpainted metal flanks. Nearly motionless for the "
            "final 2 seconds."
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
    """Encode the rendered WAV as MP3 (the format src/Story/Prologue/Prologue.fs and the tests load) and drop the WAV."""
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


def _load_asset(filename: str, sr: int = SR) -> "np.ndarray":
    """Decode any local audio asset in public/assets/sfx/ to stereo float32 via ffmpeg."""
    import subprocess
    import numpy as np

    src = SFX_DIR / filename
    if not src.exists():
        raise FileNotFoundError(f"SFX source asset missing: {src}")
    r = subprocess.run(
        [_ffmpeg_exe(), "-v", "error", "-i", str(src), "-ar", str(sr), "-ac", "2", "-f", "f32le", "pipe:1"],
        capture_output=True,
    )
    if r.returncode != 0:
        raise RuntimeError(f"Failed decoding {filename}: {r.stderr.decode('utf-8', errors='replace')}")
    arr = np.frombuffer(r.stdout, dtype=np.float32)
    return arr.reshape(-1, 2).copy()


def _fit_len(arr: "np.ndarray", n: int) -> "np.ndarray":
    import numpy as np

    if arr.shape[0] >= n:
        return arr[:n].copy()
    out = np.zeros((n, arr.shape[1]), dtype=np.float32)
    out[:arr.shape[0]] = arr
    return out


def _place(dst: "np.ndarray", src: "np.ndarray", start_s: float, gain: float = 1.0) -> None:
    i0 = int(start_s * SR)
    if i0 >= dst.shape[0]:
        return
    if i0 < 0:
        src = src[-i0:]
        i0 = 0
    m = min(src.shape[0], dst.shape[0] - i0)
    if m > 0:
        dst[i0:i0 + m] += src[:m] * gain


def _pitch_shift(arr: "np.ndarray", rate: float) -> "np.ndarray":
    """Resample playback rate (>1 raises pitch & shortens; <1 lowers pitch & lengthens)."""
    import numpy as np
    from scipy import signal

    new_len = max(16, int(round(arr.shape[0] / rate)))
    return np.stack([signal.resample(arr[:, c], new_len).astype(np.float32) for c in range(2)], axis=1)


def _butter_stereo(sig: "np.ndarray", cutoff, btype="low", order=3) -> "np.ndarray":
    import numpy as np

    return np.stack([_butter(sig[:, c], cutoff, btype=btype, order=order).astype(np.float32) for c in range(2)], axis=1)


def _fade_edges(arr: "np.ndarray", fin_s: float = 0.005, fout_s: float = 0.03) -> "np.ndarray":
    import numpy as np

    out = arr.copy()
    n = out.shape[0]
    fi = min(n, max(1, int(fin_s * SR)))
    fo = min(n, max(1, int(fout_s * SR)))
    out[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32)[:, None]
    out[-fo:] *= np.linspace(1.0, 0.0, fo, dtype=np.float32)[:, None]
    return out


def _dark_reverb(arr: "np.ndarray", decay_s: float = 1.2, mix: float = 0.25, seed: int = 42, lp_hz: float = 3400.0) -> "np.ndarray":
    import numpy as np
    from scipy import signal

    rng = np.random.default_rng(seed)
    ir_n = int(decay_s * SR)
    t = np.arange(ir_n, dtype=np.float32) / float(SR)
    env = np.exp(-t * (5.0 / max(0.1, decay_s))) * (1.0 - np.exp(-t * 90.0))
    ir_l = _butter(rng.standard_normal(ir_n).astype(np.float32) * env, lp_hz, "low")
    ir_r = _butter(rng.standard_normal(ir_n).astype(np.float32) * env, lp_hz, "low")
    wet_l = signal.fftconvolve(arr[:, 0], ir_l, mode="full")[:arr.shape[0]]
    wet_r = signal.fftconvolve(arr[:, 1], ir_r, mode="full")[:arr.shape[0]]
    wet = np.stack([wet_l, wet_r], axis=1).astype(np.float32)
    peak_d = float(np.max(np.abs(arr))) + 1e-6
    peak_w = float(np.max(np.abs(wet))) + 1e-6
    wet *= (peak_d / peak_w)
    return arr * (1.0 - mix) + wet * mix


def _soft_limit(arr: "np.ndarray", drive: float = 1.25) -> "np.ndarray":
    import numpy as np

    return (np.tanh(arr * drive) / np.tanh(drive)).astype(np.float32)


def run_sfx(force: bool, dry_run: bool) -> None:
    print("\n=== [1/3] SFX: Layered 48 kHz stereo Foley cinema DSP -> MP3 ===")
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

    def norm_layer(arr: "np.ndarray") -> "np.ndarray":
        p = float(np.max(np.abs(arr)))
        return arr / p if p > 1e-6 else arr

    def build_burst_ping():
        dur = 0.95
        n = int(SR * dur)
        out = np.zeros((n, 2), dtype=np.float32)
        ping = norm_layer(_load_asset("scanner_ping.ogg"))
        lock = norm_layer(_load_asset("target_lock.ogg"))
        # High crystalline encrypted burst
        hi_ping = _butter_stereo(_pitch_shift(ping[:int(SR * 0.65)], 1.68), (1100, 9500), "band")
        hi_lock = _butter_stereo(_pitch_shift(lock[:int(SR * 0.35)], 1.38), (1600, 11000), "band")
        _place(out, _fade_edges(hi_ping, 0.002, 0.14), 0.04, 0.58)
        _place(out, _fade_edges(hi_lock, 0.002, 0.10), 0.03, 0.44)
        # Reversed subtle inhale shimmer before transient
        shimmer = _fade_edges(hi_ping[:int(SR * 0.16)][::-1], 0.02, 0.004)
        _place(out, shimmer, 0.0, 0.22)
        # Muted stealth sub pulse underneath
        t = np.arange(n, dtype=np.float32) / float(SR)
        sub = np.sin(2.0 * np.pi * 48.0 * t) * np.exp(-np.maximum(0.0, t - 0.03) * 8.5) * (t >= 0.03)
        out += sub[:, None] * 0.26
        out = _dark_reverb(out, decay_s=0.95, mix=0.34, seed=11, lp_hz=4200.0)
        return _soft_limit(_fade_edges(out, 0.002, 0.18), 1.15)

    def build_phase_charge():
        dur = 2.80
        n = int(SR * dur)
        out = np.zeros((n, 2), dtype=np.float32)
        t = np.arange(n, dtype=np.float32) / float(SR)
        u = t / dur
        swell = (u ** 1.25)
        jc = norm_layer(_load_asset("jump_charge.ogg"))
        jc_fit = _fit_len(_pitch_shift(jc, max(0.55, jc.shape[0] / float(n))), n)
        ff = norm_layer(_load_asset("forceField_002.ogg"))
        ff_st = _fit_len(_pitch_shift(ff, 0.55), n)
        eng = norm_layer(_load_asset("capital_engine_0.ogg"))[:n]
        eng_lp = _butter_stereo(eng, 210.0, "low")
        arc = norm_layer(_load_asset("hull_arc_0.ogg"))
        arc_rep = np.tile(arc, (int(np.ceil(n / arc.shape[0])), 1))[:n]
        arc_hp = _butter_stereo(arc_rep, (1200, 7200), "band")
        # Rising sub-harmonic turbine-free sweep
        f_sub = 38.0 + 145.0 * (u ** 2.3)
        ph = 2.0 * np.pi * np.cumsum(f_sub) / float(SR)
        sub = np.sin(ph) * 0.52 + 0.22 * np.sin(ph * 1.5)
        out += jc_fit * (0.45 + 0.55 * swell)[:, None] * 0.65
        out += ff_st * (0.25 + 0.75 * (u ** 1.6))[:, None] * 0.34
        out += eng_lp * (0.35 + 0.65 * swell)[:, None] * 0.68
        out += arc_hp * (u ** 2.0)[:, None] * 0.30
        out += sub[:, None] * (u ** 0.9)[:, None] * 0.55
        # Hard energy cut right at the end for dramatic vacuum silence
        out = _soft_limit(out, 1.35)
        return _fade_edges(out, 0.06, 0.04)

    def build_phase_snap():
        dur = 1.50
        n = int(SR * dur)
        out = np.zeros((n, 2), dtype=np.float32)
        # 0.00..0.09 s: reversed suction snap
        ff0 = norm_layer(_load_asset("forceField_000.ogg"))[:int(SR * 0.22)]
        pull = _fade_edges(ff0[::-1][:int(SR * 0.11)], 0.02, 0.002)
        _place(out, pull, 0.0, 0.42)
        # 0.09 s: massive spatial tear impact
        th = norm_layer(_load_asset("deep_thunder.mp3"))
        lfe = norm_layer(_load_asset("lowFrequency_explosion_000.ogg"))
        crunch = norm_layer(_load_asset("explosionCrunch_003.ogg"))
        arc = norm_layer(_load_asset("hull_arc_1.ogg"))
        _place(out, _butter_stereo(th[:n], 260.0, "low"), 0.08, 0.92)
        _place(out, _butter_stereo(lfe[:n], 340.0, "low"), 0.08, 0.78)
        _place(out, _butter_stereo(_pitch_shift(crunch, 1.15), (320, 6200), "band"), 0.085, 0.55)
        _place(out, _butter_stereo(_pitch_shift(arc, 0.92), (900, 8200), "band"), 0.085, 0.52)
        # Tearing sub drop
        tt = np.maximum(0.0, np.arange(n, dtype=np.float32) / float(SR) - 0.09)
        on = (np.arange(n) >= int(0.09 * SR)).astype(np.float32)
        f_drop = 520.0 * np.exp(-tt * 7.2) + 28.0
        ph = 2.0 * np.pi * np.cumsum(f_drop) / float(SR)
        tear = np.sin(ph) * np.exp(-tt * 2.5) * on * 0.62
        out += tear[:, None]
        out = _dark_reverb(out, decay_s=1.05, mix=0.22, seed=23, lp_hz=2800.0)
        return _soft_limit(_fade_edges(out, 0.004, 0.25), 1.45)

    def build_stack_glitch():
        dur = 1.05
        n = int(SR * dur)
        out = np.zeros((n, 2), dtype=np.float32)
        ecm0 = norm_layer(_load_asset("ecm_jam_0.ogg"))
        ecm1 = norm_layer(_load_asset("ecm_jam_1.ogg"))
        arc0 = norm_layer(_load_asset("hull_arc_0.ogg"))
        tick = norm_layer(_load_asset("printer_tick.ogg"))
        lfe = norm_layer(_load_asset("lowFrequency_explosion_001.ogg"))
        slices = [
            (0.00, ecm0, 0.05, 0.11, 1.35, 0.65),
            (0.13, arc0, 0.02, 0.06, 1.60, 0.55),
            (0.21, ecm1, 0.10, 0.13, 0.85, 0.72),
            (0.38, tick, 0.00, 0.06, 0.90, 0.52),
            (0.45, ecm0, 0.30, 0.14, 1.80, 0.58),
            (0.62, arc0, 0.12, 0.09, 0.70, 0.60),
            (0.75, tick, 0.00, 0.07, 0.62, 0.60),
        ]
        for dst_t, src, s0, sd, rate, g in slices:
            i0 = int(s0 * SR)
            m = min(int(sd * SR), src.shape[0] - i0)
            if m > 32:
                seg = _fade_edges(_pitch_shift(src[i0:i0 + m], rate), 0.003, 0.015)
                _place(out, seg, dst_t, g)
        # Heavy neural-seal lock-in thump
        _place(out, _butter_stereo(lfe[:int(SR * 0.55)], 180.0, "low"), 0.02, 0.45)
        _place(out, _butter_stereo(lfe[:int(SR * 0.45)], 150.0, "low"), 0.62, 0.55)
        out = _butter_stereo(out, 6800.0, "low")
        return _soft_limit(_fade_edges(out, 0.002, 0.14), 1.3)

    def build_capsule_eject():
        dur = 1.15
        n = int(SR * dur)
        out = np.zeros((n, 2), dtype=np.float32)
        clank = norm_layer(_load_asset("docking_clank.mp3"))
        metal = norm_layer(_load_asset("impactMetal_001.ogg"))
        undock = norm_layer(_load_asset("undock_release.ogg"))
        air = norm_layer(_load_asset("airlock_open.ogg"))
        lfe = norm_layer(_load_asset("lowFrequency_explosion_001.ogg"))
        rcs = norm_layer(_load_asset("retro_thrust.ogg"))
        # Pyrotechnic bolt shear
        _place(out, _butter_stereo(clank, 3800.0, "low"), 0.0, 0.85)
        _place(out, _butter_stereo(_pitch_shift(metal, 1.25), (450, 5200), "band"), 0.0, 0.55)
        _place(out, _butter_stereo(lfe[:int(SR * 0.85)], 200.0, "low"), 0.01, 0.82)
        # Pneumatic release & cold RCS gas venting
        _place(out, _fade_edges(undock[:int(SR * 0.85)], 0.006, 0.15), 0.04, 0.56)
        _place(out, _fade_edges(air[:int(SR * 0.70)], 0.01, 0.18), 0.06, 0.36)
        _place(out, _fade_edges(_butter_stereo(rcs[:int(SR * 0.90)], (700, 6200), "band"), 0.02, 0.25), 0.10, 0.34)
        out = _dark_reverb(out, decay_s=0.65, mix=0.18, seed=31, lp_hz=2400.0)
        return _soft_limit(_fade_edges(out, 0.002, 0.18), 1.35)

    def build_wraith_implode():
        dur = 2.00
        n = int(SR * dur)
        out = np.zeros((n, 2), dtype=np.float32)
        # 0.00..0.65 s: accelerating inward suction
        suck_n = int(SR * 0.65)
        crunch = norm_layer(_load_asset("explosionCrunch_002.ogg"))
        ff3 = norm_layer(_load_asset("forceField_003.ogg"))
        in1 = _fit_len(_pitch_shift(crunch, 0.95), suck_n)[::-1]
        in2 = _fit_len(_pitch_shift(ff3, 0.85), suck_n)[::-1]
        ramp = (np.linspace(0.0, 1.0, suck_n, dtype=np.float32) ** 1.9)[:, None]
        suction = (_butter_stereo(in1, (140, 2600), "band") * 0.62 + _butter_stereo(in2, (240, 4200), "band") * 0.52) * ramp
        _place(out, _fade_edges(suction, 0.04, 0.003), 0.0, 0.85)
        # 0.65..0.69 s: dead 40 ms vacuum cut, then hollow inward collapse at 0.69 s
        th = norm_layer(_load_asset("deep_thunder.mp3"))
        ff4 = norm_layer(_load_asset("forceField_004.ogg"))
        lfe = norm_layer(_load_asset("lowFrequency_explosion_000.ogg"))
        col_n = n - int(0.69 * SR)
        _place(out, _butter_stereo(th[:col_n], 190.0, "low"), 0.69, 0.96)
        _place(out, _butter_stereo(lfe[:col_n], 240.0, "low"), 0.69, 0.72)
        _place(out, _butter_stereo(_pitch_shift(ff4, 0.52)[:col_n], (180, 2400), "band"), 0.69, 0.50)
        tt = np.arange(col_n, dtype=np.float32) / float(SR)
        sub_drop = np.sin(2.0 * np.pi * (88.0 * np.exp(-tt * 3.2) + 27.0) * tt) * np.exp(-tt * 2.1)
        out[int(0.69 * SR):] += sub_drop[:, None] * 0.48
        out = _dark_reverb(out, decay_s=1.25, mix=0.22, seed=47, lp_hz=1800.0)
        return _soft_limit(_fade_edges(out, 0.02, 0.35), 1.35)

    def build_beacon_pulse():
        # Keeps exact 0.04 s & 0.38 s double-pulse cadence matching Prologue.beaconActive
        dur = 1.15
        n = int(SR * dur)
        t = np.arange(n, dtype=np.float32) / float(SR)
        mono = np.zeros(n, dtype=np.float32)
        sq = norm_layer(_load_asset("radio_squelch.ogg")).mean(axis=1)
        for st in (0.04, 0.38):
            i0 = int(st * SR)
            m = int(0.13 * SR)
            tl = np.arange(m, dtype=np.float32) / float(SR)
            env = (1.0 - np.exp(-tl * 240.0)) * np.exp(-np.maximum(0.0, tl - 0.095) * 85.0)
            tone = 0.76 * np.sin(2.0 * np.pi * 1040.0 * tl) + 0.14 * np.sin(2.0 * np.pi * 2080.0 * tl)
            # Subtle analog carrier drift / warmth
            mono[i0:i0 + m] += tone * env * 0.68
            ck = min(int(0.014 * SR), sq.shape[0])
            mono[i0:i0 + ck] += sq[:ck] * 0.09
        # Warm VHF band hiss + faint deep vital heartbeat double-pulse
        hiss = _butter(rng.standard_normal(n).astype(np.float32), (420, 3100), "band") * 0.024
        vital = 0.14 * np.sin(2.0 * np.pi * 54.0 * t) * (
            np.exp(-((t - 0.08) ** 2) / 0.0022) + 0.72 * np.exp(-((t - 0.25) ** 2) / 0.0024)
        )
        mono = _butter(mono + hiss + vital, (42, 4200), "band")
        out = _stereo_pair(mono, spread=0.05, delay_ms=4.0).astype(np.float32)
        return _soft_limit(_fade_edges(out, 0.004, 0.08), 1.1)

    def build_tug_clamp():
        dur = 1.60
        n = int(SR * dur)
        out = np.zeros((n, 2), dtype=np.float32)
        crane = norm_layer(_load_asset("shipyard_crane_0.ogg"))
        creak = norm_layer(_load_asset("hull_creak.ogg"))
        clank = norm_layer(_load_asset("docking_clank.mp3"))
        m0 = norm_layer(_load_asset("impactMetal_000.ogg"))
        m3 = norm_layer(_load_asset("impactMetal_003.ogg"))
        close = norm_layer(_load_asset("airlock_close.ogg"))
        lfe = norm_layer(_load_asset("lowFrequency_explosion_001.ogg"))
        # 0.00..0.58 s: strained hydraulic servo groan approaching clamp
        _place(out, _fade_edges(_butter_stereo(crane[:int(SR * 0.68)], (90, 2200), "band"), 0.03, 0.12), 0.0, 0.58)
        _place(out, _fade_edges(_butter_stereo(creak[:int(SR * 0.65)], (75, 1600), "band"), 0.04, 0.14), 0.05, 0.42)
        # 0.55 s: heavy steel hydraulic clamp slam
        _place(out, _butter_stereo(clank, 3400.0, "low"), 0.54, 0.96)
        _place(out, _butter_stereo(m0, (160, 4200), "band"), 0.54, 0.65)
        _place(out, _butter_stereo(_pitch_shift(m3, 0.78), (120, 3200), "band"), 0.56, 0.58)
        _place(out, _butter_stereo(lfe[:int(SR * 0.95)], 175.0, "low"), 0.54, 0.85)
        _place(out, _fade_edges(close[:int(SR * 0.75)], 0.006, 0.18), 0.58, 0.48)
        out = _dark_reverb(out, decay_s=0.95, mix=0.22, seed=59, lp_hz=2100.0)
        return _soft_limit(_fade_edges(out, 0.02, 0.25), 1.38)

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


def _call_voxtral_tts(
    api_key: str,
    model: str,
    text_input: str,
    expressiveness: float,
    voice_id: str | None = None,
    ref_audio_b64: str | None = None,
) -> bytes:
    payload: dict = {
        "model": model,
        "input": text_input.replace("AETHER", "Äther"),  # 3.1 misreads the capitals
        "language": "de",
        "response_format": "wav",
        "expressiveness": expressiveness,
    }
    # Never send both voice_id and ref_audio in the same request.
    if ref_audio_b64:
        payload["ref_audio"] = ref_audio_b64
    elif voice_id:
        payload["voice_id"] = voice_id
    else:
        raise ValueError("Voxtral TTS needs either voice_id or ref_audio_b64")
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


def _process_voice_wav(wav_bytes: bytes, flags: set[str], seed: int = 260118) -> bytes:
    """Apply optional combat speech compression, subtle cockpit stress bed, and cutoff burst."""
    if not flags:
        return wav_bytes
    import io
    import numpy as np
    from scipy import signal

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

    if "aether" in flags or "aether_cap" in flags:
        # Clean imperial broadcast authority (0 % static): chest weight + icy consonant edge
        nyq = sr * 0.5
        rms = float(np.sqrt(np.mean(pcm * pcm) + 1e-8))
        target_rms = 0.21
        gain = min(3.0, max(0.7, target_rms / rms))
        pcm = np.tanh(pcm * gain * 1.12) / np.tanh(1.12)
        sos_low = signal.butter(2, [min(0.9, 110.0 / nyq), min(0.95, 250.0 / nyq)], btype="band", output="sos")
        sos_hi = signal.butter(2, [min(0.9, 2400.0 / nyq), min(0.95, 5500.0 / nyq)], btype="band", output="sos")
        pcm = pcm + 0.22 * signal.sosfilt(sos_low, pcm).astype(np.float32) + 0.18 * signal.sosfilt(sos_hi, pcm).astype(np.float32)
        if "aether_cap" in flags:
            # Subtle (-22 dB) 7 ms micro-doubled low-mid bridge gravitas for AETHER Tilgung
            delay_n = max(1, int(0.007 * sr))
            sos_cap = signal.butter(2, [min(0.9, 120.0 / nyq), min(0.95, 1200.0 / nyq)], btype="band", output="sos")
            grav = signal.sosfilt(sos_cap, pcm).astype(np.float32)
            delayed = np.zeros_like(grav)
            delayed[delay_n:] = grav[:-delay_n]
            pcm = pcm + 0.08 * delayed

    if "battle" in flags:
        # Gentle dynamic range boost so urgent shouts punch clearly above battle SFX/music
        rms = float(np.sqrt(np.mean(pcm * pcm) + 1e-8))
        target_rms = 0.22
        gain = min(3.2, max(0.7, target_rms / rms))
        pcm = np.tanh(pcm * gain * 1.18) / np.tanh(1.18)
        # Mild presence lift (1.2-3.8 kHz) for radio intelligibility
        nyq = sr * 0.5
        sos = signal.butter(2, [min(0.9, 1200.0 / nyq), min(0.95, 3800.0 / nyq)], btype="band", output="sos")
        pcm = pcm + 0.16 * signal.sosfilt(sos, pcm).astype(np.float32)

    if "alarm" in flags:
        # Subtle (-24 dB) muffled cockpit/bridge rumble & distant klaxon bed
        n = pcm.shape[0]
        t = np.arange(n, dtype=np.float32) / float(sr)
        nyq = sr * 0.5
        rng = np.random.default_rng(seed)
        rumble = rng.standard_normal(n).astype(np.float32)
        sos_lp = signal.butter(3, min(0.9, 260.0 / nyq), btype="low", output="sos")
        rumble = signal.sosfilt(sos_lp, rumble).astype(np.float32)
        rumble /= (float(np.max(np.abs(rumble))) + 1e-6)
        # Distant twin-tone bridge caution chime (soft pulse every 0.72 s)
        mod = ((t % 0.72) < 0.26).astype(np.float32)
        sos_k = signal.butter(2, min(0.9, 1400.0 / nyq), btype="low", output="sos")
        klaxon = np.sin(2.0 * np.pi * (510.0 + 70.0 * np.sin(2.0 * np.pi * 6.5 * t)) * t) * mod
        klaxon = signal.sosfilt(sos_k, klaxon).astype(np.float32)
        bed = rumble * 0.042 + klaxon * 0.018
        pcm = pcm + bed

    if "cutoff" in flags:
        # Trim trailing silence above -44 dBFS so the break happens mid-breath
        thresh = 10 ** (-44.0 / 20.0)
        idx = np.where(np.abs(pcm) > thresh)[0]
        if len(idx) > 0:
            end = min(len(pcm), int(idx[-1]) + int(0.015 * sr))
            inside = next((int(f[3:]) for f in flags if re.fullmatch(r"cut\d+", f)), 0)
            pcm = pcm[:max(sr // 2, end - inside * sr // 1000)]
        cut = min(len(pcm), int(0.012 * sr))
        if cut > 0:
            pcm[-cut:] *= np.linspace(1.0, 0.22, cut, dtype=np.float32)
        rng = np.random.default_rng(seed)
        burst_n = int(0.24 * sr)
        t = np.arange(burst_n, dtype=np.float32) / float(sr)
        noise = rng.standard_normal(burst_n).astype(np.float32)
        shaped = np.empty_like(noise)
        acc = 0.0
        for i in range(burst_n):
            acc = 0.60 * acc + 0.40 * noise[i]
            shaped[i] = acc
        burst = shaped * 0.58
        whine = 0.16 * np.sin(2.0 * np.pi * (1480.0 * t - 2650.0 * t * t))
        tail_env = np.clip(1.0 - (t / 0.24) ** 3.0, 0.0, 1.0)
        tail_env[-int(0.03 * sr):] *= np.linspace(1.0, 0.0, int(0.03 * sr), dtype=np.float32)
        burst = np.clip((burst + whine) * tail_env, -0.95, 0.95)
        pcm = np.concatenate([pcm, burst])

    peak = float(np.max(np.abs(pcm))) if pcm.size else 1.0
    if peak > 0.94:
        pcm = pcm * (0.94 / peak)
    out_i16 = np.clip(pcm * 32767.0, -32768, 32767).astype(np.int16)
    buf = io.BytesIO()
    with wave.open(buf, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(out_i16.tobytes())
    return buf.getvalue()


def _tool(name: str):
    spec = importlib.util.spec_from_file_location(name.replace("-", "_"), ROOT / "tools" / f"{name}.py")
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    spec.loader.exec_module(module)
    return module


def _audio_seconds(path: Path) -> float:
    pcm = subprocess.run([_ffmpeg_exe(), "-v", "error", "-i", str(path), "-f", "s16le", "-ac", "1", "-ar", "48000", "-"],
                         capture_output=True, check=True).stdout
    return len(pcm) / 96000.0


def run_voxtral(args: argparse.Namespace, api_key: str) -> None:
    """Record several takes per line and keep the one the speech check understands best.

    The game fixes the length of every line, so a take is stretched or padded to the length
    of the file it replaces. Takes that would need more than 15 % extra speed are dropped.
    """
    selected = [c for c in VOXTRAL_CLIPS if not args.only or any(c[0].startswith(p) for p in args.only)]
    print(f"\n=== [VOXTRAL] {args.voxtral_model} ({len(selected)} clips, {args.takes} takes each) ===")
    if args.dry_run:
        for stem, voice, text_input, expr, flags in selected:
            print(f"  {stem:34s} {voice[1]:24s} expr={expr:.1f} flags={flags or '-':14s} {text_input[:48]}")
        return

    qa, stage = _tool("story-media-qa"), _tool("stage-voices")
    bible = stage._load_bible()
    chars, mastering = stage._chars_by_id(bible), bible["mastering"]
    work = ROOT / ".tmp" / "prolog-voices"
    work.mkdir(parents=True, exist_ok=True)

    def record(job: tuple) -> dict | None:
        (stem, (kind, who), text_input, expr, flags), n = job
        char = chars[who] if kind == "char" else {"voxtral_preset": who}
        voice = ({"ref_audio_b64": base64.b64encode((ROOT / char["voxtral_ref"]).read_bytes()).decode("ascii")}
                 if char.get("voxtral_ref") else {"voice_id": char["voxtral_preset"]})
        raw = _call_voxtral_tts(api_key, args.voxtral_model, text_input, expr, **voice)
        raw = _process_voice_wav(raw, {f for f in flags.split(",") if f}, seed=260100 + n)
        wav, mp3, live = work / f"{stem}_{n}.wav", work / f"{stem}_{n}.mp3", SFX_DIR / f"{stem}.mp3"
        wav.write_bytes(raw)
        length = stage._master_voice_to_mp3(wav, mp3, mastering)[0]
        tempo = 1.0
        if live.exists():
            goal = _audio_seconds(live)
            tempo = min(1.15, max(0.92, length / goal))
            if length / tempo > goal + 0.04:
                return None
            fitted = work / f"{stem}_{n}_fit.wav"
            subprocess.run([_ffmpeg_exe(), "-v", "error", "-y", "-i", str(wav), "-af", f"atempo={tempo:.4f},apad=pad_dur=6", str(fitted)], check=True)
            pad = mastering["voice_trail_pad_ms"]
            for _ in range(2):  # the tail is only known after the first pass
                length = stage._master_voice_to_mp3(fitted, mp3, {**mastering, "voice_trail_pad_ms": max(0, pad)})[0]
                pad += (goal - length) * 1000
        heard = qa.asr_check(mp3, re.sub(r"\[[^\]]*\]", "", text_input))
        wrong = heard["missing_words"] + heard["extra_words"] if heard["available"] else ["?"]
        return {"stem": stem, "mp3": mp3, "wrong": wrong, "tempo": tempo, "length": length,
                "clean": qa.analyze_audio(mp3, role="voice", label=stem)["status"] == "PASS"}

    with ThreadPoolExecutor(6) as pool:
        takes = [t for t in pool.map(record, [(c, n) for c in selected for n in range(1, args.takes + 1)]) if t]
    for stem, *_ in selected:
        mine = sorted((t for t in takes if t["stem"] == stem), key=lambda t: (not t["clean"], len(t["wrong"]), abs(t["tempo"] - 1)))
        out = SFX_DIR / f"{stem}.mp3"
        if not mine:
            print(f"  ZU LANG  {stem}: no take fits, the old file stays")
            continue
        best = mine[0]
        if out.exists() and not args.force:
            print(f"  SKIP     {stem} (use --force to overwrite)")
            continue
        shutil.copyfile(best["mp3"], out)
        verdict = ("" if best["clean"] else "LAUTSTÄRKE PRÜFEN ") + ("ok" if not best["wrong"] else "PRÜFEN: " + ", ".join(best["wrong"]))
        print(f"  {stem:34s} take {best['mp3'].stem[-1]}, {len(mine)} usable  {best['length']:5.2f}s  tempo {best['tempo']:.2f}  {verdict}", flush=True)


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
def _extract_frame(video_path: Path, sec: float | str, out_png: Path) -> None:
    """Extract a PNG reference frame from a local MP4 using ffmpeg."""
    out_png.parent.mkdir(parents=True, exist_ok=True)
    if sec == "end":
        cmd = [_ffmpeg_exe(), "-y", "-v", "error", "-sseof", "-0.1", "-i", str(video_path), "-update", "1", "-frames:v", "1", str(out_png)]
    else:
        cmd = [_ffmpeg_exe(), "-y", "-v", "error", "-ss", str(sec), "-i", str(video_path), "-frames:v", "1", str(out_png)]
    subprocess.run(cmd, check=True)


def _strip_audio_mp4(src: Path, dst: Path) -> None:
    """Copy video stream silently (-an, faststart); re-encode gently if > 15 MB."""
    dst.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        [_ffmpeg_exe(), "-y", "-v", "error", "-i", str(src), "-c:v", "copy", "-an", "-movflags", "+faststart", str(dst)],
        check=True,
    )
    if dst.stat().st_size > 14.5 * 1024 * 1024:
        tmp = dst.with_suffix(".tmp.mp4")
        for crf in ("23", "25", "27"):
            subprocess.run(
                [_ffmpeg_exe(), "-y", "-v", "error", "-i", str(src), "-an", "-c:v", "libx264", "-crf", crf, "-preset", "medium", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(tmp)],
                check=True,
            )
            if tmp.stat().st_size <= 14.5 * 1024 * 1024:
                break
        tmp.replace(dst)


def _video_duration(video_path: Path) -> float:
    """Return video duration in seconds by inspecting ffmpeg stderr."""
    r = subprocess.run([_ffmpeg_exe(), "-i", str(video_path)], capture_output=True, text=True)
    m = re.search(r"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)", r.stderr)
    if not m:
        return 0.0
    return int(m.group(1)) * 3600 + int(m.group(2)) * 60 + float(m.group(3))


def _concat_silent_mp4(reel_a: Path, reel_b: Path, dst: Path) -> None:
    """Losslessly concatenate two silent MP4 reels with -an and faststart; re-encode if > 15 MB."""
    import tempfile

    # Gemini Omni 1.2 Flash multi-turn extension returns the FULL cumulative clip (~16 s).
    if _video_duration(reel_b) >= _video_duration(reel_a) + 4.0:
        _strip_audio_mp4(reel_b, dst)
        return

    dst.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile("w", suffix=".txt", delete=False, encoding="utf-8") as tf:
        tf.write(f"file '{reel_a.resolve().as_posix()}'\n")
        tf.write(f"file '{reel_b.resolve().as_posix()}'\n")
        list_path = Path(tf.name)
    try:
        subprocess.run(
            [_ffmpeg_exe(), "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", str(list_path), "-c", "copy", "-an", "-movflags", "+faststart", str(dst)],
            check=True,
        )
        if dst.stat().st_size > 15 * 1024 * 1024:
            tmp = dst.with_suffix(".tmp.mp4")
            subprocess.run(
                [_ffmpeg_exe(), "-y", "-v", "error", "-i", str(dst), "-an", "-c:v", "libx264", "-crf", "22", "-preset", "medium", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(tmp)],
                check=True,
            )
            tmp.replace(dst)
    finally:
        list_path.unlink(missing_ok=True)


def run_videos(args: argparse.Namespace, api_key: str) -> None:
    seq_filter: list[str] = []
    if args.seq:
        for item in args.seq:
            if item == "uebergang":
                seq_filter.extend(["kestrel", "stack", "kennung", "wrackplatz"])
            else:
                seq_filter.append(item)
    chosen = [seq for seq in VIDEO_SEQUENCES if not seq_filter or seq["key"] in seq_filter]
    print(f"\n=== [3/3] VIDEOS: {args.video_model} ({len(chosen)} sequence(s), {args.resolution}) ===")
    missing = 0
    for seq in chosen:
        print(f"\n  {seq['title']}")
        for src_vid, sec, out_png in seq.get("extract_refs", []):
            if not out_png.exists():
                if src_vid.exists():
                    print(f"    extract: {src_vid.relative_to(ROOT)} @ {sec}s -> {out_png.relative_to(ROOT)}")
                    _extract_frame(src_vid, sec, out_png)
                else:
                    print(f"    extract: SKIP (source missing: {src_vid.relative_to(ROOT)})")
        for ref in seq["refs"]:
            label, path = ref[0], ref[1]
            optional = ref[2] if len(ref) > 2 else False
            if path.exists():
                print(f"    ref: {label:<38s} -> {path.relative_to(ROOT)} ({path.stat().st_size / 1024:.1f} KB)")
            elif optional:
                print(f"    ref: {label:<38s} -> PENDING (optional, generated by Film A)")
            else:
                missing += 1
                print(f"    ref: {label:<38s} -> MISSING ({path})")
        reel_b: Path | None = seq.get("reel_b")
        out_path: Path | None = seq.get("out")
        if reel_b:
            print(f"    out: {seq['reel_a'].relative_to(ROOT)}  +  {reel_b.relative_to(ROOT)}")
        else:
            print(f"    out: {seq['reel_a'].relative_to(ROOT)}")
        if out_path:
            print(f"    final: {out_path.relative_to(ROOT)} (silent H.264, <= 15 MB)")
    if missing:
        raise FileNotFoundError(f"{missing} reference image(s) missing.")
    if args.dry_run:
        print("\n  note: multi-turn previous_interaction_id works in EEA/DE (no external video upload).")
        return

    for seq in chosen:
        reel_a: Path = seq["reel_a"]
        reel_b: Path | None = seq.get("reel_b")
        out_path: Path | None = seq.get("out")
        target_done = out_path if out_path else (reel_b if reel_b else reel_a)
        if target_done.exists() and (not reel_b or (reel_a.exists() and reel_b.exists())) and not args.force:
            print(f"  SKIP {seq['key']}: output already exists (pass --force to regenerate).")
            continue

        parts = []
        ff_path: Path | None = seq.get("first_frame")
        if ff_path and ff_path.exists():
            ff_mime = mimetypes.guess_type(str(ff_path))[0] or "image/png"
            parts.append({"type": "image", "data": base64.b64encode(ff_path.read_bytes()).decode("ascii"), "mime_type": ff_mime})
        for ref in seq["refs"]:
            _label, path = ref[0], ref[1]
            if not path.exists():
                continue
            mime = mimetypes.guess_type(str(path))[0] or "image/webp"
            parts.append({"type": "image", "data": base64.b64encode(path.read_bytes()).decode("ascii"), "mime_type": mime})
        parts.append({"type": "text", "text": seq["prompt_a"]})

        reel_a.parent.mkdir(parents=True, exist_ok=True)
        total_turns = 2 if reel_b else 1
        print(f"\n  [{seq['key']}] Turn 1/{total_turns}: rendering 8s {reel_a.name} ({args.resolution})...", flush=True)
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

        if reel_b:
            if not iid:
                raise RuntimeError(f"{reel_a.name}: missing interaction id; cannot extend Turn 2.")
            print(f"  [{seq['key']}] Turn 2/2: extending +8s {reel_b.name} via {iid}...", flush=True)
            t1 = time.time()
            t2_parts = []
            for ref in seq.get("turn2_refs", []):
                _label, path = ref[0], ref[1]
                if path.exists():
                    mime = mimetypes.guess_type(str(path))[0] or "image/webp"
                    t2_parts.append({"type": "image", "data": base64.b64encode(path.read_bytes()).decode("ascii"), "mime_type": mime})
            t2_parts.append({"type": "text", "text": seq["prompt_b"]})
            resp2 = _post_json(
                INTERACTIONS_URL,
                {
                    "model": args.video_model,
                    "previous_interaction_id": iid,
                    "input": t2_parts,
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
            if out_path:
                _concat_silent_mp4(reel_a, reel_b, out_path)
                print(f"    concat silent -> {out_path.relative_to(ROOT)} ({out_path.stat().st_size / (1024 * 1024):.2f} MB)")
        elif out_path:
            _strip_audio_mp4(reel_a, out_path)
            print(f"    silent -> {out_path.relative_to(ROOT)} ({out_path.stat().st_size / (1024 * 1024):.2f} MB)")

        if "post_extract" in seq and seq["post_extract"][0].exists():
            src_v, sec, out_png = seq["post_extract"]
            _extract_frame(src_v, sec, out_png)
            print(f"    extracted ref -> {out_png.relative_to(ROOT)}")


def _load_elevenlabs_key() -> str:
    key = (os.environ.get("ELEVENLABS_API_KEY") or os.environ.get("XI_API_KEY") or "").strip()
    if key:
        return key
    key_file = os.environ.get("ELEVENLABS_KEY_FILE", "").strip()
    if key_file and Path(key_file).exists():
        return Path(key_file).read_text(encoding="utf-8").strip()
    return ""


def _call_elevenlabs_sfx(
    api_key: str,
    model_id: str,
    text: str,
    duration_seconds: float,
    prompt_influence: float,
) -> bytes:
    payload = {
        "text": text,
        "model_id": model_id,
        "duration_seconds": duration_seconds,
        "prompt_influence": prompt_influence,
    }
    body = json.dumps(payload).encode("utf-8")
    for attempt in range(5):
        req = urllib.request.Request(
            ELEVENLABS_SFX_URL,
            data=body,
            headers={
                "Content-Type": "application/json",
                "xi-api-key": api_key,
            },
            method="POST",
        )
        try:
            with urllib.request.urlopen(req, timeout=90) as resp:
                return resp.read()
        except urllib.error.HTTPError as e:
            detail = _sanitize(e.read().decode("utf-8", errors="replace")[:600], api_key)
            if e.code in (429, 500, 502, 503) and attempt < 4:
                wait = min(45.0, 4.0 * (2 ** attempt))
                print(f"  retrying ElevenLabs in {wait:.0f}s (HTTP {e.code}: {detail})", file=sys.stderr, flush=True)
                time.sleep(wait)
                continue
            raise RuntimeError(f"ElevenLabs SFX HTTP {e.code}: {detail}") from None
    raise RuntimeError("ElevenLabs SFX failed after retries")


def run_elevenlabs_sfx(args: argparse.Namespace, api_key: str) -> None:
    selected = [c for c in ELEVENLABS_SFX_CLIPS if not args.only or any(c[0].startswith(p) for p in args.only)]
    print(f"\n=== [ELEVENLABS SFX] {args.elevenlabs_model} ({len(selected)} prologue SFX clips) ===")
    if args.dry_run:
        for fname, dur_s, infl, prompt in selected:
            print(f"  {fname:32s} {dur_s:4.1f}s infl={infl:.2f}  {prompt[:68]}")
        return
    # Rohfassungen landen außerhalb von public/; erst das Mastering schreibt die Spieldateien.
    SFX_RAW_DIR.mkdir(parents=True, exist_ok=True)
    fresh: list[str] = []
    for idx, (fname, dur_s, infl, prompt) in enumerate(selected, 1):
        out = SFX_RAW_DIR / fname
        if out.exists() and not args.force:
            print(f"  [{idx:02d}/{len(selected):02d}] SKIP {out.name} (use --force to overwrite)", flush=True)
            continue
        data = _call_elevenlabs_sfx(api_key, args.elevenlabs_model, prompt, dur_s, infl)
        out.write_bytes(data)
        fresh.append(fname)
        kb = out.stat().st_size / 1024.0
        print(f"  [{idx:02d}/{len(selected):02d}] OK   {out.name:32s} {dur_s:4.1f}s  {kb:6.1f} KB", flush=True)
        if args.pace > 0 and idx < len(selected):
            time.sleep(args.pace)
    if fresh:
        print("  mastering -> public/assets/sfx/", flush=True)
        subprocess.run([sys.executable, str(ROOT / "tools" / "master-prologue-sfx.py"), *fresh], check=True)


def _load_dotenv() -> None:
    env_path = ROOT / ".env"
    if not env_path.exists():
        return
    for line in env_path.read_text(encoding="utf-8", errors="replace").splitlines():
        s = line.strip()
        if not s or s.startswith("#") or "=" not in s:
            continue
        k, v = s.split("=", 1)
        k = k.strip()
        v = v.strip().strip('"').strip("'")
        if k and v:
            os.environ.setdefault(k, v)


def main() -> int:
    _load_dotenv()
    ap = argparse.ArgumentParser(description="Space 2601AE Prologue media pipeline (local SFX + ElevenLabs SFX v3 + TTS voices + Mistral Voxtral + 6×8s Omni videos).")
    ap.add_argument("--all", action="store_true", help="Run SFX + voices + videos")
    ap.add_argument("--sfx", action="store_true", help="Generate 8 local 48 kHz stereo SFX as MP3 (no API key needed)")
    ap.add_argument("--sfx-elevenlabs", action="store_true", help="Generate 9 prologue signature SFX via ElevenLabs SFX v3")
    ap.add_argument("--voices", action="store_true", help="Generate German voiceovers via Gemini 3.8 Flash TTS")
    ap.add_argument("--voxtral", action="store_true", help="Generate all 31 emotional German prologue clips via Mistral Voxtral 3")
    ap.add_argument("--videos", action="store_true", help="Generate 3×16 s (6×8 s) reels via Gemini Omni 1.2 Flash")
    ap.add_argument("--seq", nargs="*", choices=["opening", "jump", "salvage", "kestrel", "stack", "kennung", "wrackplatz", "uebergang"], help="Filter video sequences")
    ap.add_argument("--only", nargs="*", help="Filter voice/SFX clips by prefix")
    ap.add_argument("--resolution", choices=["720p", "1080p", "4k"], default="1080p")
    ap.add_argument("--tts-model", default=DEFAULT_TTS_MODEL)
    ap.add_argument("--voxtral-model", default=DEFAULT_VOXTRAL_MODEL)
    ap.add_argument("--voxtral-voice", default=DEFAULT_VOXTRAL_VOICE)
    ap.add_argument("--elevenlabs-model", default=DEFAULT_ELEVENLABS_SFX_MODEL)
    ap.add_argument("--video-model", default=DEFAULT_VIDEO_MODEL)
    ap.add_argument("--workers", type=int, default=1)
    ap.add_argument("--pace", type=float, default=1.0)
    ap.add_argument("--takes", type=int, default=3, help="Takes per Voxtral line")
    ap.add_argument("--force", action="store_true")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()

    do_sfx = args.all or args.sfx
    do_sfx_el = args.sfx_elevenlabs
    do_voices = args.all or args.voices
    do_voxtral = args.voxtral
    do_videos = args.all or args.videos
    if not (do_sfx or do_sfx_el or do_voices or do_voxtral or do_videos):
        do_sfx = do_voices = do_videos = True

    api_key = os.environ.get("GEMINI_API_KEY") or os.environ.get("GOOGLE_API_KEY") or ""
    mistral_key = _tool("stage-voices")._env_keys()["voxtral"] if do_voxtral else ""
    eleven_key = _load_elevenlabs_key() if do_sfx_el else ""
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
    if not args.dry_run and do_sfx_el and not eleven_key:
        print("ERROR: ELEVENLABS_API_KEY is not set (alternatively point ELEVENLABS_KEY_FILE at a key file).", file=sys.stderr)
        return 2

    if do_sfx:
        run_sfx(args.force, args.dry_run)
    if do_sfx_el:
        run_elevenlabs_sfx(args, eleven_key)
    if do_voices:
        run_voices(args, api_key)
    if do_voxtral:
        run_voxtral(args, mistral_key)
    if do_videos:
        run_videos(args, api_key)

    print("\nDone. src/Story/Prologue/Prologue.fs automatically loads prolog_sfx_*.mp3, prolog_*.mp3, and prolog-0[1-3][ab]-*.mp4.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
