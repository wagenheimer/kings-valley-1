"""Make a looping GIF from a capture folder (frameNNNNNN.png at 60 fps) with ffmpeg.

  make_gif.py <frames dir> <start seconds> <duration seconds> <out.gif> [--scale 3] [--crop x,y,w,h] [--fps 30]
            [--width 960]

Native 256x192 captures are enlarged by an integer --scale with nearest-neighbour sampling, so pixels stay sharp.
Full-resolution captures (the editor) use --crop and --width, which scales with a smooth filter instead.
"""
from __future__ import annotations

import argparse
import subprocess
from pathlib import Path

FPS = 60


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('frames', type=Path)
    parser.add_argument('start', type=float)
    parser.add_argument('duration', type=float)
    parser.add_argument('output', type=Path)
    parser.add_argument('--scale', type=int, default=0, help='Integer nearest-neighbour enlargement.')
    parser.add_argument('--width', type=int, default=0, help='Smooth scaling to this width instead.')
    parser.add_argument('--crop', help='x,y,w,h in capture pixels.')
    parser.add_argument('--fps', type=int, default=30)
    args = parser.parse_args()

    first = round(args.start * FPS)
    if not (args.frames / f'frame{first:06}.png').exists():
        raise SystemExit(f'No frame {first} in {args.frames}')
    filters = [f'fps={args.fps}']
    if args.crop:
        x, y, w, h = (int(v) for v in args.crop.split(','))
        filters.append(f'crop={w}:{h}:{x}:{y}')
    if args.scale:
        filters.append(f'scale=iw*{args.scale}:ih*{args.scale}:flags=neighbor')
    elif args.width:
        filters.append(f'scale={args.width}:-2:flags=lanczos')
    chain = ','.join(filters)
    graph = f'{chain},split[a][b];[a]palettegen=max_colors=128:stats_mode=diff[p];[b][p]paletteuse=dither=none'
    args.output.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(['ffmpeg', '-hide_banner', '-loglevel', 'error', '-y', '-framerate', str(FPS),
                    '-start_number', str(first), '-i', str(args.frames / 'frame%06d.png'),
                    '-t', str(args.duration), '-filter_complex', graph, '-loop', '0', str(args.output)], check=True)
    print(f'{args.output}: {args.output.stat().st_size / 1024:.0f} KiB')


if __name__ == '__main__':
    main()
