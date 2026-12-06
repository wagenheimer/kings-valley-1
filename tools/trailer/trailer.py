"""Build a King's Valley trailer in FilmCraft from deterministic native captures.

Captures come from the game with KV1_CAPTURE_DIR at the native 256x192 window (one PNG per 60 fps frame plus
audio.wav, the game's own sound rendered offline in sync). An edit JSON lists shots:

  {"clip": "disk-1-3", "start": 12.5, "duration": 4.0, "kicker": "...", "title": "...", "subtitle": "...",
   "zoom": 5, "center": [128, 96]}
  {"card": true, "duration": 3.0, "kicker": "...", "title": "...", "subtitle": "..."}

Each footage shot exports only its frames, cropped around "center" and enlarged by the integer "zoom" with
nearest-neighbour sampling, so FilmCraft places the pixels unscaled: no smoothing, no synthesized pixels.
Horizontal (1920x1080): the picture sits on the left, titles in the column to its right.
Vertical (1080x1920, --vertical): titles above and below the picture.
The soundtrack is cut from each shot's own capture audio (game music and effects, exactly in sync);
cards may use "audio": {"clip": ..., "start": ...} or stay silent. Master it afterwards with master_audio.py.
Only files under --output are written; an existing project is never overwritten.
"""
from __future__ import annotations

import argparse
import json
import subprocess
import textwrap
import wave
from pathlib import Path

import numpy as np
from PIL import Image

TICKS = 254016000000
FPS = 60
RATE = 48000
SAMPLES_PER_FRAME = RATE // FPS
NATIVE = (256, 192)
GOLD, WHITE, SOFT, BRAND = '#FFE09A', '#FFFFFF', '#E8E2D4', '#D4B866'
# Picture area per orientation: (left, top, width, height) and default integer zoom.
LAYOUT = {False: ((40, 60, 1280, 960), 5), True: ((0, 520, 1080, 960), 5)}
FADE = int(RATE * 0.012)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('edit', type=Path)
    parser.add_argument('--frames', type=Path, required=True, help='Folder holding one subfolder per capture clip.')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--brand', default="KING'S VALLEY  ·  REMAKE")
    parser.add_argument('--name', default="King's Valley - Remake")
    parser.add_argument('--cli', type=Path, default=Path('C:/Program Files/ArtCraft/FilmCraft/filmcraft-cli.exe'))
    parser.add_argument('--vertical', action='store_true')
    parser.add_argument('--export', action='store_true')
    args = parser.parse_args()

    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    project = output / 'trailer.fcproj'
    if project.exists():
        raise RuntimeError(f'Preserve the existing edit: choose another --output directory: {project}')
    shots = json.loads(args.edit.read_text(encoding='utf-8-sig'))['shots']
    (output / 'edit.json').write_text(json.dumps({'shots': shots}, indent=2), encoding='utf-8')

    mix = build_mix(shots, args.frames)
    write_wav(output / 'mix.wav', mix)
    sources = [prepare_shot(i, shot, args.frames, output / 'sources', args.vertical) for i, shot in enumerate(shots)]

    log: list[dict] = []

    def command(identifier: str, params: dict) -> dict:
        invocation = [str(args.cli), '--project', str(project), '--save', 'exec', identifier, json.dumps(params)]
        result = subprocess.run(invocation, capture_output=True, text=True)
        log.append({'id': identifier, 'params': params, 'stdout': result.stdout, 'stderr': result.stderr})
        (output / 'commands.json').write_text(json.dumps(log, indent=2), encoding='utf-8')
        if result.returncode:
            raise RuntimeError(f'{identifier}: {result.stderr or result.stdout}')
        return json.loads(result.stdout)

    width, height = (1080, 1920) if args.vertical else (1920, 1080)
    subprocess.run([str(args.cli), '--save-as', str(project), 'exec', 'file.newSequence',
                    json.dumps({'name': args.name, 'width': width, 'height': height,
                                'fps': FPS, 'video': 6, 'audio': 2})], check=True)

    def ticks(seconds: float) -> int:
        return round(seconds * TICKS)

    def text(content: str, position: list[int], size: int, color: str, track: int, at: float, duration: float,
             box: list[int] | None = None, bold: bool = True, tracking: int = 10, animate: bool = False) -> None:
        params = {'text': content, 'position': position, 'size': size, 'font': 'Segoe UI',
                  'seconds': duration, 'track': track, 'time': ticks(at)}
        if bold:
            params['fontStyle'] = 'Bold'
        if box:
            params['box'] = box
        clip = command('graphics.newText', params)['clip']
        command('graphics.set', {'clip': clip, 'layer': 0, 'props': {
            'fill_color': color, 'shadow': True, 'tracking': tracking, 'size': size,
            'font_style': 'Bold' if bold else 'Regular'}})
        if animate:
            x, y = position
            for moment, scale, offset, opacity in [(0, 112, 30, 0), (.14, 102, -4, 100), (.32, 100, 0, 100),
                                                   (duration - .3, 100, 0, 100), (duration - .04, 100, 0, 0)]:
                command('graphics.set', {'clip': clip, 'layer': 0, 'time': ticks(at + moment), 'keyframe': True,
                                         'props': {'scale': scale, 'position': [x, y + offset], 'opacity': opacity}})

    def wrap(value: str, columns: int) -> str:
        return '\n'.join(line for part in value.split('\n') for line in textwrap.wrap(part, columns))

    (left, top, box_w, box_h), _ = LAYOUT[args.vertical]
    speed = None
    at = 0.0
    for shot, source in zip(shots, sources):
        duration = float(shot['duration'])
        if source:
            item = command('file.importImageSequence', {'path': str(source)})['items'][0]
            if speed is None:
                # The image sequence decoder reads 30000/1001; speed maps each captured frame to one 60 fps frame.
                rate = json.loads(subprocess.check_output([str(args.cli), 'probe', str(source), '--image-sequence'],
                                                          text=True))['video']['frame_rate']
                speed = FPS * rate['den'] / rate['num']
            clip = command('timeline.place', {'item': item, 'track': 'V1', 'seconds': at,
                                              'sourceIn': {'seconds': 0},
                                              'duration': {'seconds': duration * speed}, 'audio': False})['clips'][0]
            command('clip.speedDuration', {'clips': [clip], 'speed': 100 * speed, 'reverse': False,
                                           'ripple': False, 'interpolation': 'frameSampling'})
            command('effects.setParam', {'clip': clip, 'effect': 'motion', 'param': 'scale', 'value': 100})
            command('effects.setParam', {'clip': clip, 'effect': 'motion', 'param': 'position',
                                         'value': [left + box_w / 2, top + box_h / 2]})
        kicker, title, subtitle = shot.get('kicker', ''), shot.get('title', ''), shot.get('subtitle', '')
        if shot.get('card'):
            if args.vertical:
                text(wrap(kicker.upper(), 34), [70, 700], 30, WHITE, 3, at, duration, box=[940, 120], tracking=40)
                text(wrap(title.upper(), 16), [70, 800], 92, GOLD, 2, at, duration, box=[940, 420], animate=True)
                text(wrap(subtitle, 40), [70, 1240], 34, SOFT, 4, at, duration, box=[940, 400], bold=False, tracking=0)
            else:
                text(kicker.upper(), [160, 360], 30, WHITE, 3, at, duration, tracking=40)
                text(wrap(title.upper(), 30), [160, 410], 96, GOLD, 2, at, duration, box=[1600, 280], animate=True)
                text(wrap(subtitle, 80), [160, 720], 34, SOFT, 4, at, duration, box=[1600, 260], bold=False, tracking=0)
        elif args.vertical:
            text(wrap(kicker.upper(), 40), [70, 200], 30, WHITE, 3, at, duration, box=[940, 90], tracking=40)
            text(wrap(title.upper(), 20), [70, 260], 74, GOLD, 2, at, duration, box=[940, 260], animate=True)
            text(wrap(subtitle, 44), [70, 1520], 36, SOFT, 4, at, duration, box=[940, 240], bold=False, tracking=0)
            text(args.brand, [70, 1790], 26, BRAND, 5, at, duration, tracking=30)
        else:
            text(wrap(kicker.upper(), 24), [1380, 300], 24, WHITE, 3, at, duration, box=[500, 80], tracking=30)
            text(wrap(title.upper(), 14), [1380, 360], 56, GOLD, 2, at, duration, box=[500, 300], animate=True)
            text(wrap(subtitle, 30), [1380, 680], 28, SOFT, 4, at, duration, box=[500, 260], bold=False, tracking=0)
            text(args.brand, [1380, 990], 22, BRAND, 5, at, duration, tracking=30)
        at += duration

    music = command('file.import', {'paths': [str(output / 'mix.wav')]})['items'][0]
    command('timeline.place', {'item': music, 'track': 'A1', 'seconds': 0, 'duration': {'seconds': at}, 'video': False})
    subprocess.run([str(args.cli), '--project', str(project), 'render', '--seconds', str(min(6.0, at / 2)),
                    '--out', str(output / 'preview.png')], check=True)
    if args.export:
        command('file.exportMedia', {'path': str(output / 'trailer.mp4'), 'format': 'h264',
                                     'width': width, 'height': height, 'fps': FPS, 'bitrateKbps': 40000,
                                     'bitrateMode': 'vbr1Pass', 'range': 'custom', 'startSeconds': 0,
                                     'endSeconds': at, 'hardwareEncoding': 'auto', 'audio': True,
                                     'quality': 100, 'wait': True})
    print(f'Saved editable FilmCraft project: {project} ({at:.2f} s)')


def prepare_shot(index: int, shot: dict, frames: Path, root: Path, vertical: bool) -> Path | None:
    """Crops and enlarges the shot's native frames by an integer factor; returns the first PNG of the sequence."""
    if shot.get('card'):
        return None
    (_, _, box_w, box_h), default_zoom = LAYOUT[vertical]
    zoom = int(shot.get('zoom', default_zoom))
    crop_w, crop_h = min(NATIVE[0], box_w // zoom), min(NATIVE[1], box_h // zoom)
    cx, cy = shot.get('center', [NATIVE[0] // 2, NATIVE[1] // 2])
    x0 = max(0, min(NATIVE[0] - crop_w, round(cx - crop_w / 2)))
    y0 = max(0, min(NATIVE[1] - crop_h, round(cy - crop_h / 2)))
    first = round(float(shot['start']) * FPS)
    count = round(float(shot['duration']) * FPS)
    folder = root / f'shot{index:02}'
    folder.mkdir(parents=True, exist_ok=True)
    for n in range(count):
        path = frames / shot['clip'] / f'frame{first + n:06}.png'
        if not path.exists():
            raise RuntimeError(f'Shot {index} runs past its capture: {path}')
        with Image.open(path) as image:
            picture = image.convert('RGB').crop((x0, y0, x0 + crop_w, y0 + crop_h))
            picture.resize((crop_w * zoom, crop_h * zoom), Image.Resampling.NEAREST).save(folder / f'frame{n:06}.png')
    return folder / 'frame000000.png'


def read_wav(path: Path) -> np.ndarray:
    with wave.open(str(path), 'rb') as source:
        if source.getframerate() != RATE or source.getnchannels() != 2 or source.getsampwidth() != 2:
            raise RuntimeError(f'Expected 48 kHz 16-bit stereo: {path}')
        return np.frombuffer(source.readframes(source.getnframes()), dtype=np.int16).reshape(-1, 2).astype(np.float32)


def build_mix(shots: list[dict], frames: Path) -> np.ndarray:
    """Concatenates each shot's slice of its capture audio, with short fades at every cut."""
    cache: dict[str, np.ndarray] = {}
    parts = []
    for shot in shots:
        length = round(float(shot['duration']) * FPS) * SAMPLES_PER_FRAME
        source = shot.get('audio') or ({'clip': shot['clip'], 'start': shot['start']} if not shot.get('card') else None)
        part = np.zeros((length, 2), dtype=np.float32)
        if source:
            clip = source['clip']
            if clip not in cache:
                cache[clip] = read_wav(frames / clip / 'audio.wav')
            begin = round(float(source['start']) * FPS) * SAMPLES_PER_FRAME
            piece = cache[clip][begin:begin + length]
            part[:len(piece)] = piece
            ramp = np.linspace(0, 1, FADE, dtype=np.float32)[:, None]
            part[:FADE] *= ramp
            part[-FADE:] *= ramp[::-1]
        parts.append(part)
    return np.concatenate(parts)


def write_wav(path: Path, samples: np.ndarray) -> None:
    with wave.open(str(path), 'wb') as target:
        target.setnchannels(2)
        target.setsampwidth(2)
        target.setframerate(RATE)
        target.writeframes(np.clip(samples, -32768, 32767).astype(np.int16).tobytes())


if __name__ == '__main__':
    main()
