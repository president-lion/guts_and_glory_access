# Builds the race cue patches in sounds/ with CalmSynth's command line (CalmSynth's physical
# instrument kits: marimba, bowed string, flute, piano, clarinet). Levels set from renders so each
# peaks near -10 dB at its usual notes. Usage: bash tools/make_cues.sh [render]
CS=${CS:-/e/pypy/calmsynth-engine/target/release/calmsynth.exe}
cd "$(dirname "$0")/../sounds" || exit 1

mk() {
  name=$1; kit=$2; db=$3; bend=$4; mix=$5; rdec=$6; title=$7
  export CALMSYNTH_PATCH=$name.calmsynth
  rm -f $name.calmsynth; $CS new $name.calmsynth > /dev/null 2>&1
  $CS replace WT1 "$kit" > /dev/null 2>&1 || echo "kit failed: $name"
  $CS setting note "bend range" $bend > /dev/null
  $CS setting note "random seed" fixed > /dev/null
  c=$($CS show | grep '"voice sum" audio to "master"' | grep -o 'connection [0-9]*' | grep -o '[0-9]*')
  $CS insert "lush reverb (Surge XT)" --name space between $c > /dev/null 2>&1
  $CS set space mix $mix > /dev/null
  $CS set space decay $rdec > /dev/null
  $CS set "voice sum" "minimixer output dB" $db > /dev/null
  $CS name "$title" > /dev/null
  $CS author president-lion > /dev/null
}

# Checkpoint beacon: a marimba bar from the checkpoint's direction.
mk marimba marimba 12 2 0.16 1.0 "Checkpoint Marimba"
# Track edges: a held cello note on each side where the ground drops away (C3 left, G3 right).
mk cello "bowed string" 8 2 0.22 1.6 "Edge Cello"
# Hazards: the same strings high up, played as a tremolo by the mod.
mk violin "bowed string" 8 12 0.18 1.2 "Hazard Tremolo"
# Ground ending ahead: a breathy flute, lower for a deeper drop.
mk flute flute 16 12 0.25 1.8 "Drop Flute"
# Something in the way: a low tom (the marimba model striking a membrane), faster as it gets closer.
mk drum marimba 7 2 0.12 1.0 "Obstacle Drum"
CALMSYNTH_PATCH=drum.calmsynth $CS setting instrument1 part membrane > /dev/null
CALMSYNTH_PATCH=drum.calmsynth $CS setting instrument1 exciter "felt hammer" > /dev/null
# In the air: a held clarinet bent by the vehicle's pitch, with a fifth when level.
mk clarinet clarinet 7 12 0.2 1.5 "Air Clarinet"

# Modulation depth of the connection a just-inserted modulator made: depth <module> <min> <max>
depth_of() { m=$($CS show $1 | grep -o 'by "mod[0-9]*"' | head -1 | grep -o 'mod[0-9]*'); $CS depth $m $2 $3 > /dev/null; }
amp_env() { # attack decay sustain release
  $CS insert envelope --name amp before "voice sum" "minimixer output amplitude" > /dev/null 2>&1
  depth_of amp 0 1
  $CS set amp attack $1 > /dev/null; $CS set amp decay $2 > /dev/null
  $CS set amp sustain $3 > /dev/null; $CS set amp release $4 > /dev/null
}
base() { # name bend reverb-mix reverb-decay dB title
  export CALMSYNTH_PATCH=$1.calmsynth
  rm -f $1.calmsynth; $CS new $1.calmsynth > /dev/null 2>&1
  $CS setting note "bend range" $2 > /dev/null
  $CS setting note "random seed" fixed > /dev/null
  c=$($CS show | grep '"voice sum" audio to "master"' | grep -o 'connection [0-9]*' | grep -o '[0-9]*')
  $CS insert "lush reverb (Surge XT)" --name space between $c > /dev/null 2>&1
  $CS set space mix $3 > /dev/null; $CS set space decay $4 > /dev/null
  $CS set "voice sum" "minimixer output dB" $5 > /dev/null
  $CS name "$6" > /dev/null; $CS author president-lion > /dev/null
}

# Crossbow bolts in flight: wind. Pink noise through a resonant band pass that follows the key, so
# the mod's pitch bend sweeps the whistle up as a bolt closes in.
base whoosh 12 0.3 1.4 10 "Bolt Whoosh"
$CS replace WT1 "pink noise" > /dev/null 2>&1
c=$($CS show | grep 'audio to "voice sum" audio' | grep -o 'connection [0-9]*' | grep -o '[0-9]*')
$CS insert "band pass" --name wind between $c > /dev/null 2>&1
$CS setting wind "key tracking" 1 > /dev/null; $CS set wind cutoff 900 > /dev/null; $CS set wind Q 2.2 > /dev/null
amp_env 0.12 1 1 0.35

# Turrets: a laser. A detuned saw that drops two octaves in 0.15 s each time a note starts (the mod
# restarts it when the turret fires: "pew"), then hums with a 7 Hz vibrato through a resonant low pass.
base laser 12 0.15 0.9 -8 "Turret Laser"
$CS table harmonics WT1 "if(h <= 40, 1 / h, 0)" > /dev/null
$CS setting WT1 unison 3 > /dev/null; $CS set WT1 detune 0.15 > /dev/null
$CS insert envelope --name pew before WT1 pitch > /dev/null 2>&1
depth_of pew 0 24
$CS set pew attack 0.001 > /dev/null; $CS set pew decay 0.15 > /dev/null; $CS set pew sustain 0 > /dev/null; $CS set pew release 0.05 > /dev/null
$CS insert "LFO (Surge XT)" --name vib before WT1 pitch > /dev/null 2>&1
depth_of vib -0.35 0.35
$CS set vib rate 7 > /dev/null
c=$($CS show | grep '"WT1" audio to "voice sum" audio' | grep -o 'connection [0-9]*' | grep -o '[0-9]*')
$CS insert "low pass" --name beam between $c > /dev/null 2>&1
$CS set beam cutoff 2600 > /dev/null; $CS set beam Q 3 > /dev/null
amp_env 0.004 1 0.75 0.25

# Explosives: a time bomb's beep on A, a square wave (odd harmonics) with a short, clean envelope.
base bomb 2 0.12 0.7 3 "Time Bomb Beep"
$CS table harmonics WT1 "if(h <= 31, if(h % 2 == 1, 1 / h, 0), 0)" > /dev/null
amp_env 0.002 0.09 0.6 0.04

# Health: one note per hit, C5 at full health down to C4 at none (the mod picks the key). CalmSynth's
# FM electric-piano kit, a bell-like tine tone unlike the other cues.
mk hit "classic FM" 0 2 0.2 1.2 "Health Note"

# Spinning saws: a buzz saw whine. A bright saw wave through a resonant low pass with a fast 17 Hz
# warble (the teeth); the mod holds A4 and bends it down to an octave below as the blade swings out
# of your path, so a turning arm swoops up and down.
base buzzsaw 12 0.12 0.8 -11 "Buzz Saw"
$CS table harmonics WT1 "if(h <= 48, 1 / h, 0)" > /dev/null
$CS setting WT1 unison 2 > /dev/null; $CS set WT1 detune 0.08 > /dev/null
$CS insert "LFO (Surge XT)" --name teeth before WT1 pitch > /dev/null 2>&1
depth_of teeth -0.3 0.3
$CS set teeth rate 17 > /dev/null
c=$($CS show | grep '"WT1" audio to "voice sum" audio' | grep -o 'connection [0-9]*' | grep -o '[0-9]*')
$CS insert "low pass" --name bite between $c > /dev/null 2>&1
$CS set bite cutoff 3200 > /dev/null; $CS set bite Q 6 > /dev/null
amp_env 0.01 1 0.85 0.2

[ "$1" = render ] || exit 0
mkdir -p ../../research/patches
r() { CALMSYNTH_PATCH=$1.calmsynth $CS render --out ../../research/patches/$1.wav --notes "$2" 2>&1 | grep -E "^level|loudness" | tr '\n' ' '; echo " <- $1"; }
r marimba "E5:0.3 E5:0.3 A5:0.3"
r cello "C3+G3:3"
r violin "E6:0.1 E6:0.1 E6:0.1 E6:0.1 E6:0.1 E6:0.1"
r flute "A4:2.5"
r drum "A2:0.25 A2:0.25 A2:0.25"
r clarinet "D4+A4:2.5"
r whoosh "A4:2"
r laser "A3:0.4 A3:1.2"
r bomb "A5:0.1 _:0.15 A5:0.1 _:0.15 A5:0.1"
r hit "C5:0.4 A4:0.4 F4:0.4 C4:0.6"
r buzzsaw "A4:1.5 A3:1"
