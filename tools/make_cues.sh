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

[ "$1" = render ] || exit 0
mkdir -p ../../research/patches
r() { CALMSYNTH_PATCH=$1.calmsynth $CS render --out ../../research/patches/$1.wav --notes "$2" 2>&1 | grep -E "^level|loudness" | tr '\n' ' '; echo " <- $1"; }
r marimba "E5:0.3 E5:0.3 A5:0.3"
r cello "C3+G3:3"
r violin "E6:0.1 E6:0.1 E6:0.1 E6:0.1 E6:0.1 E6:0.1"
r flute "A4:2.5"
r drum "A2:0.25 A2:0.25 A2:0.25"
r clarinet "D4+A4:2.5"
