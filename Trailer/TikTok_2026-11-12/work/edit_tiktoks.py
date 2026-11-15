from pathlib import Path
import argparse
import json
import re
import subprocess
import time

ROOT = Path(__file__).resolve().parents[3]
OUT = ROOT / 'Trailer/TikTok_2026-11-12'
WORK = OUT / 'work'
FFMPEG = ROOT / '.utmp/video_deps_legacy/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe'
CARTOON = Path('C:/Users/kin4e/Downloads/Южный_Парк_8_сезон_-_5_серия.mp4')
GAME = ROOT / 'Recordings/Movie_010.mp4'
SPEED = 0.5


def make_plan():
    pauses = []
    pending = None
    log = (WORK / 'audio_pauses.log').read_text(encoding='utf-8', errors='replace')
    for line in log.splitlines():
        start = re.search(r'silence_start: ([\d.]+)', line)
        end = re.search(r'silence_end: ([\d.]+)', line)
        if start:
            pending = float(start.group(1))
        if end and pending is not None:
            finish = float(end.group(1))
            pauses.append(((pending + finish) / 2, finish - pending))
            pending = None
    start, finish, count = 30.0, 1295.0, 12
    cuts = [start]
    for i in range(1, count):
        ideal = start + (finish - start) * i / count
        candidates = [(at, duration) for at, duration in pauses if abs(at - ideal) <= 10 and duration <= 2.5]
        chosen = min(candidates, key=lambda p: abs(p[0] - ideal) - min(p[1], 1.2) * 2)[0] if candidates else ideal
        cuts.append(round(chosen, 3))
    cuts.append(finish)
    plan = []
    for i, (a, b) in enumerate(zip(cuts, cuts[1:]), 1):
        plan.append(dict(part=i, cartoon_start=a, duration=round(b-a, 3),
                         game_start=round(12 + (a-start)*SPEED, 3), game_speed=SPEED,
                         file=f'TikTok_{i:02d}.mp4'))
    (OUT / 'edit_plan.json').write_text(json.dumps(plan, ensure_ascii=False, indent=2), encoding='utf-8')
    return plan


def render(clip, preview=False):
    number = clip['part']
    duration = min(8, clip['duration']) if preview else clip['duration']
    filter_text = (
        '[0:v]setpts=PTS-STARTPTS,fps=30,split=2[show][back];\n'
        '[back]scale=1080:810:force_original_aspect_ratio=increase,crop=1080:810,boxblur=24:2,eq=brightness=-0.12[bg];\n'
        '[show]scale=1080:608:flags=lanczos,setsar=1[fg];\n'
        '[bg][fg]overlay=0:101:shortest=1,setsar=1[top];\n'
        '[1:v]setpts=2*(PTS-STARTPTS),crop=1080:1104:0:408,setsar=1,fps=30[bottom];\n'
        'color=c=0xe3a857:s=1080x6:r=30[divider];\n'
        '[top][divider][bottom]vstack=inputs=3:shortest=1,'
        f"drawtext=fontfile='C\\:/Windows/Fonts/arialbd.ttf':text='ЧАСТЬ {number:02d}':"
        'fontsize=38:fontcolor=white:x=26:y=24:box=1:boxcolor=black@0.65:boxborderw=13,format=yuv420p[v];\n'
        f'[0:a]asetpts=PTS-STARTPTS,highpass=f=60,loudnorm=I=-16:LRA=11:TP=-1.5,'
        f'afade=t=in:st=0:d=0.04,afade=t=out:st={max(0,duration-.06):.3f}:d=0.06,'
        'aresample=48000[a]\n'
    )
    filter_file = WORK / f'filter_{number:02d}.txt'
    filter_file.write_text(filter_text, encoding='utf-8')
    output = WORK / 'layout_preview.mp4' if preview else OUT / clip['file']
    command = [str(FFMPEG), '-hide_banner', '-nostdin', '-y', '-loglevel', 'warning',
               '-ss', str(clip['cartoon_start']), '-t', str(duration), '-i', str(CARTOON),
               '-ss', str(clip['game_start']), '-t', str(duration*SPEED + .2), '-i', str(GAME),
               '-filter_complex_script', str(filter_file), '-map', '[v]', '-map', '[a]',
               '-t', str(duration), '-c:v', 'h264_nvenc', '-preset', 'p5', '-tune', 'hq',
               '-rc', 'vbr', '-cq', '20', '-b:v', '6M', '-maxrate', '10M', '-bufsize', '20M',
               '-profile:v', 'high', '-pix_fmt', 'yuv420p', '-r', '30', '-g', '60',
               '-c:a', 'aac', '-b:a', '160k', '-ac', '2', '-ar', '48000',
               '-movflags', '+faststart', '-metadata', f'title=Авесом-О | Часть {number:02d}',
               '-metadata', 'comment=Gameplay slowed to 0.5x. Cartoon audio and video at original speed.',
               str(output)]
    started = time.time()
    with (WORK / f'render_{number:02d}.log').open('w', encoding='utf-8') as log:
        result = subprocess.run(command, stdout=log, stderr=log)
    if result.returncode:
        raise RuntimeError(f'Part {number} failed: ' + (WORK / f'render_{number:02d}.log').read_text(encoding='utf-8'))
    print(json.dumps(dict(part=number, seconds=round(time.time()-started, 1), size_mb=round(output.stat().st_size/1e6, 1), output=str(output)), ensure_ascii=False), flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--preview', action='store_true')
    parser.add_argument('--parts', type=int, nargs='*')
    args = parser.parse_args()
    plan = make_plan()
    if args.preview:
        render(plan[1], preview=True)
    else:
        for clip in plan:
            if not args.parts or clip['part'] in args.parts:
                render(clip)
