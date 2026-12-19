"""Assemble the offline deck with either the UI preview or a presentation WebGL build."""
import argparse
import base64
import os
from pathlib import Path
import re
import subprocess
import tempfile

from workshop_pack import craft_bundle


def read(name):
    return Path(name).read_text(encoding='utf-8')


def encode(name):
    return base64.b64encode(Path(name).read_bytes()).decode('ascii')


def compose(tmp):
    code = '\n'.join([
        '/*LIVE_ASSETS*/', '(()=>{',
        'const traces=' + read('model.json'),
        'const assets=' + read('sprites.json'),
        read('panels.js'), read('live.js'), read('terminal.js'), craft_bundle(),
        read('lesson.js'), 'const sortTraces=' + read('sorts.json'), read('comparison.js'), read('engine.js'), '})()',
    ])
    subprocess.run(['node', '--check'], input=code, text=True, check=True)
    html = read('talk.html').replace('UISTYLE', read('panels.css'))
    html = html.replace('</style>', read('live.css') + read('terminal.css') + read('robot/slides.css') + read('introduction.css') + read('search.css') + '</style>')
    def inline_image(match):
        path = match.group(1)
        mime = 'jpeg' if path.endswith('.jpg') else Path(path).suffix[1:]
        return f'src="data:image/{mime};base64,{encode(path)}"'
    robot = re.sub(r'src="(robot/[\w-]+\.(?:png|jpg|gif))"', inline_image, read('robot/slides.html'))
    html = html.replace('<!-- ROBOT_SLIDES -->', robot).replace('<!-- INTRODUCTION -->', read('introduction.html'))
    html = html.replace('HEAPART', read('heap.html')).replace('UISCRIPT', code)
    html = html.replace('{{MOSAIC_LOGO}}', 'data:image/png;base64,' + encode('identity.png'))
    ofl = read('../Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt')
    license_text = (read('ISO-GLOW-LICENSE.txt') + '\nNoto Sans KR (c) 2014-2021 Adobe '
                    + "(http://www.adobe.com/), with Reserved Font Name 'Source'.\n"
                    + ofl[ofl.index('This Font Software'):])
    chars = set(re.sub('[a-zA-Z0-9+/=]{200,}', '', html))
    glyphs = tmp / 'glyphs.txt'
    glyphs.write_text(''.join(sorted(chars)) + '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz')
    for weight, name in [('400', 'Regular'), ('700', 'Bold')]:
        font = 'NotoSansKR-' + name + '.ttf'
        subprocess.run(['pyftsubset', '../Assets/_Project/Art/Fonts/' + font,
                        '--text-file=' + str(glyphs), '--output-file=' + str(tmp / font),
                        '--name-IDs=*', '--name-languages=*'], check=True)
        html = html.replace('FONT' + weight, 'data:font/ttf;base64,' + encode(tmp / font))
    return html.replace('</body>', '<template id="license">' + license_text + '</template></body>')


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('output', type=Path)
    parser.add_argument('--build', type=Path, help='Build directory from presentation-webgl')
    args = parser.parse_args()
    output = args.output.resolve()
    build = args.build.resolve() if args.build else None
    os.chdir(Path(__file__).resolve().parent)
    with tempfile.TemporaryDirectory() as directory:
        tmp = Path(directory)
        html = compose(tmp)
        output.parent.mkdir(parents=True, exist_ok=True)
        if build:
            deck = tmp / 'deck.html'
            deck.write_text(html)
            subprocess.run(['node', 'pack.cjs', build, deck, output], check=True)
        else:
            output.write_text(html)
