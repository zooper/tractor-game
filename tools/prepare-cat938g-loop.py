#!/usr/bin/env python3
"""Prepare the locally supplied loader recording for Unity; never fetch a source."""
import array
import hashlib
import math
from pathlib import Path
import subprocess
import sys
import wave

source = Path(sys.argv[1])
expected = 'a6b37f69fbc7c9a04e9e945ca8caf934522a637b297e951c232dcbd0b3bb1066'
if hashlib.sha256(source.read_bytes()).hexdigest() != expected:
    raise SystemExit('Unexpected source hash')
rate = 48000
raw = subprocess.check_output(['ffmpeg', '-v', 'error', '-i', str(source), '-ac', '1', '-ar', str(rate), '-f', 's16le', '-'])
samples = array.array('h'); samples.frombytes(raw)
if not 9.95 * rate < len(samples) < 10.05 * rate:
    raise SystemExit('Expected a 10-second source')
# The moving clip has broad 64–104 Hz modulation. This short plateau holds
# the same engine order near 95 Hz. The tail location aligns the waveforms
# in the two 105 ms crossfade windows (sample correlation about 0.77).
samples = samples[230550:260948]  # 4.8031–5.4364 s of Tomas's approved local clip
fade = round(.105 * rate)
# End the file immediately before the tail segment; the wrap joins originally adjacent samples.
# Blend from that tail to the head with a smooth raised cosine before resuming the raw head.
data = array.array('h')
for i in range(fade):
    alpha = .5 - .5*math.cos(math.pi*i/(fade-1))
    data.append(round(samples[-fade+i]*(1-alpha)+samples[i]*alpha))
data.extend(samples[fade:-fade])
path = Path(__file__).resolve().parents[1]/'unity/Assets/Resources/MachineAudio/cat938g_loader_loop.wav'
with wave.open(str(path),'wb') as out:
    out.setparams((1,2,rate,0,'NONE','not compressed'))
    out.writeframes(data.tobytes())
print(f'{path}: {len(data)/rate:.3f} s; seam step {abs(data[0]-data[-1])}; adjacent source step {abs(samples[-fade]-samples[-fade-1])}')
