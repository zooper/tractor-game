#!/usr/bin/env python3
"""Trim credited field recordings into local Unity WAV assets. Requires FFmpeg."""
import array
import math
from pathlib import Path
import subprocess
import sys
import urllib.request
import wave

ROOT = Path(__file__).resolve().parents[1]
DEST = ROOT / 'unity/Assets/Resources/MachineAudio'
CACHE = Path(next((arg for arg in sys.argv[1:] if not arg.startswith('--')), '/tmp/backlot-record'))
# Unity asset, Freesound ID/uploader ID, source offset/length, high/low-pass in Hz, target RMS.
CLIPS = [
    ('loader_idle', 'ursus-c342', 8.1, 6.3, 27, 1550, .115),
    ('loader_work', 'ursus-c342', 20.2, 5.5, 29, 2650, .133),
    ('exc_idle', '425625_4421503', 7, 5.1, 36, 2800, .115),
    ('exc_work', '606943_2175308', 3, 6.0, 38, 3600, .126),
    ('salt_idle', '637517_612689', 5, 5.6, 32, 2800, .117),
    ('salt_work', '406885_612689', 14, 4.2, 37, 3400, .124),
    ('blower_idle', '184410_921548', 2.5, 3.7, 49, 2900, .102),
    ('blower_work', '184410_921548', 2.5, 3.7, 55, 4200, .132),
    ('lorry_idle', '128160_1372389', 8, 5.4, 30, 2700, .115),
    ('lorry_work', '450808_612689', 15, 6.2, 33, 3400, .131),
    ('harv_idle', '565598_8956746', 6, 5.0, 36, 3200, .116),
    ('harv_work', '565598_8956746', 17, 5.1, 37, 3900, .130),
    ('fwd_idle', '453995_612689', 4, 5.3, 34, 2400, .116),
    ('fwd_work', '453995_612689', 12, 5.5, 36, 3300, .128),
    ('hydraulics', '610061_12932169', 7, 4.3, 165, 3500, .086),
    ('snow', '475925_1693743', 13, 5.7, 125, 4200, .093),
    ('scrape', '268056_2795042', 8, 6.8, 150, 4600, .080),
    ('gravel', '556002_9250976', 7, 5.9, 145, 5200, .095),
    ('auger', '184410_921548', 2.8, 3.55, 270, 4100, .091),
    ('saw', '431741_3821443', 9, 4.1, 95, 4600, .117),
]
SR = 32000
CACHE.mkdir(parents=True, exist_ok=True)
DEST.mkdir(parents=True, exist_ok=True)
for name, identifier, start, length, hi, lo, target in CLIPS:
    if '--loader-only' in sys.argv and not name.startswith('loader_'):
        continue
    id = identifier.split('_')[0]
    src = CACHE / (id + '.ogg')
    if not src.exists():
        if id == 'ursus-c342':
            url = 'https://upload.wikimedia.org/wikipedia/commons/f/ff/WWS_TractorUrsusC342engine.ogg'
        else:
            url = f'https://cdn.freesound.org/previews/{int(id)//1000}/{identifier}-hq.ogg'
        with urllib.request.urlopen(url, timeout=25) as response:
            src.write_bytes(response.read())
    data = subprocess.check_output(['ffmpeg','-v','error','-ss',str(start),'-i',str(src),'-t',str(length),
       '-af',f'highpass=f={hi},lowpass=f={lo}', '-ar',str(SR),'-ac','1','-f','f32le','-'])
    samples = array.array('f', data)
    n = int(SR * .22)
    if len(samples) < n * 3:
        raise ValueError(f'Insufficient audio for {name}')
    # Overlap the tail with the start and put the loop seam next to contiguous source audio.
    for i in range(n):
        w = .5 - .5 * math.cos(math.pi * i / (n-1))
        samples[i] = samples[i] * w + samples[len(samples)-n+i] * (1-w)
    del samples[-n:]
    rms = math.sqrt(sum(s*s for s in samples)/len(samples))
    gain = min(10, target / max(rms, .0001), .85/max(abs(s) for s in samples))
    out = array.array('h', (round(s * gain * 32767) for s in samples))
    with wave.open(str(DEST/(name+'.wav')), 'wb') as w:
        w.setparams((1,2,SR,0,'NONE','not compressed'))
        w.writeframes(out.tobytes())
    print(f'{name}: {len(out)/SR:.2f}s, RMS {rms*gain:.3f}')
