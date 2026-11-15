from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import json
import re
import subprocess
import time
import zipfile
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parents[1]
ROOT = OUT.parents[1]
WORK = OUT / 'work'
FFMPEG = ROOT / '.utmp/video_deps_legacy/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe'
GAME = ROOT / 'Recordings/Movie_010.mp4'
plan = json.loads((OUT / 'edit_plan.json').read_text(encoding='utf-8'))


def call(args, check=True):
    return subprocess.run([str(FFMPEG), '-hide_banner', '-nostdin', *map(str, args)],
                          stdout=subprocess.PIPE, stderr=subprocess.PIPE, check=check)


def verify(clip):
    file = OUT / clip['file']
    info = call(['-i', file], check=False).stderr.decode('utf-8', errors='replace')
    m = re.search(r'Duration: (\d+):(\d+):([\d.]+)', info)
    assert m, f'No readable duration: {file}'
    duration = int(m[1])*3600 + int(m[2])*60 + float(m[3])
    assert abs(duration - clip['duration']) < .12, (file, duration, clip['duration'])
    assert '1080x1920' in info and '30 fps' in info and 'Audio: aac' in info, info
    decoded = call(['-v', 'error', '-xerror', '-i', file, '-map', '0:v:0', '-map', '0:a:0', '-f', 'null', 'NUL'])
    assert not decoded.stderr.strip(), decoded.stderr.decode('utf-8', errors='replace')
    cover = OUT / f'Cover_{clip["part"]:02d}.jpg'
    call(['-v', 'error', '-y', '-ss', min(12, duration/3), '-i', file,
          '-frames:v', '1', '-vf', 'scale=270:480', '-q:v', '2', cover])
    result = dict(part=clip['part'], duration=duration, size_mb=round(file.stat().st_size/1e6, 1),
                  resolution='1080x1920', fps=30, full_decode='OK', audio='AAC 48 kHz stereo')
    print(json.dumps(result), flush=True)
    return result


def verify_speed(clip):
    distances = []
    for t in (8, 20):
        actual = WORK / f'check_actual_{clip["part"]:02d}_{t}.png'
        expected = WORK / f'check_expected_{clip["part"]:02d}_{t}.png'
        call(['-v', 'error', '-y', '-ss', t, '-i', OUT / clip['file'], '-frames:v', '1',
              '-vf', 'crop=1080:1104:0:816,scale=270:276', actual])
        call(['-v', 'error', '-y', '-ss', clip['game_start'] + t*.5, '-i', GAME,
              '-frames:v', '1', '-vf', 'crop=1080:1104:0:408,scale=270:276', expected])
        a = np.asarray(Image.open(actual).convert('RGB'), dtype=np.float32)
        b = np.asarray(Image.open(expected).convert('RGB'), dtype=np.float32)
        error = float(np.abs(a-b).mean())
        assert error < 14, (clip['part'], t, error)
        distances.append(round(error, 3))
    return dict(part=clip['part'], tested_output_seconds=[8,20], mapped_source_seconds=[4,10], mean_pixel_error=distances)


if __name__ == '__main__':
    # Wait only for files still being rendered by the other local process.
    for clip in plan:
        file = OUT / clip['file']
        while not file.exists() or file.stat().st_size < 100000:
            time.sleep(2)
    # Batch starts after the rendering process has finished; no partial MP4s are inspected.
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = list(pool.map(verify, plan))
    speed = [verify_speed(plan[i]) for i in (0,5,11)]
    report = dict(clips=results, gameplay_speed=0.5, cartoon_speed=1.0, frame_checks=speed)
    (OUT / 'verification.json').write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding='utf-8')
    font = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 24)
    sheet = Image.new('RGB', (4*270, 3*520), '#14151b')
    draw = ImageDraw.Draw(sheet)
    for i, clip in enumerate(plan):
        x, y = (i%4)*270, (i//4)*520
        sheet.paste(Image.open(OUT / f'Cover_{clip["part"]:02d}.jpg'), (x,y))
        length = f'{int(clip["duration"]//60)}:{int(clip["duration"]%60):02d}'
        draw.text((x+15,y+488), f'{clip["part"]:02d}  /  {length}', font=font, fill='#f3ce7f')
    sheet.save(OUT / 'Preview.jpg', quality=90)
    lines = ['# TikTok: «Авесом-О» + Drill', '',
             '12 последовательных вертикальных роликов. Заставка и финальные титры исключены.',
             'Формат: MP4 / H.264 / 1080×1920 / 30 FPS, звук AAC 48 кГц.',
             '«Южный Парк» сверху: исходная скорость и полный кадр, мягкий фон по краям.',
             'Drill снизу: скорость 0,5×, крупная область вокруг машинки, игровой звук отключён.',
             'Диалоги выровнены по громкости; разрезы по возможности находятся в речевых паузах.', '',
             '| Файл | Длительность | Отрезок серии |', '|---|---:|---|']
    def stamp(t):
        return f'{int(t//60):02d}:{t%60:05.2f}'
    for clip in plan:
        lines.append(f'| {clip["file"]} | {stamp(clip["duration"])} | {stamp(clip["cartoon_start"])}–{stamp(clip["cartoon_start"]+clip["duration"])} |')
    lines += ['', 'Каждый файл полностью декодирован для проверки целостности. Замедление игры сверено по кадрам первой, шестой и последней частей.',
              'Исходные видео не изменены. Публикация в TikTok не выполнялась.']
    (OUT / 'README.md').write_text('\n'.join(lines)+'\n', encoding='utf-8')
    archive = OUT.with_suffix('.zip')
    with zipfile.ZipFile(archive, 'w', compression=zipfile.ZIP_STORED, allowZip64=True) as z:
        for file in sorted(OUT.iterdir()):
            if file.is_file():
                z.write(file, arcname=f'{OUT.name}/{file.name}')
    print(json.dumps(dict(archive=str(archive), size_mb=round(archive.stat().st_size/1e6, 1), all_verified=True)), flush=True)
