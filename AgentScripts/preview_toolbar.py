"""Serve a live approximation of the Unity build toolbar on localhost."""

import argparse
import base64
import json
import re
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlsplit

PROJECT = Path(__file__).resolve().parents[1] / "Assets" / "_Project"
PAGE = Path(__file__).with_suffix(".html")


def field(text, name):
    match = re.search(rf"^ +{re.escape(name)}: *(.*)$", text, re.M)
    if not match:
        raise ValueError(f"설정 없음: {name}")
    return match[1].strip()


def vector(text, name):
    return {axis: float(number) for axis, number in re.findall(
        r"([a-z]): (-?[\d.]+)", field(text, name)
    )}


def unity_objects(path):
    return re.split(r"^--- !u!\d+ &-?\d+\n", path.read_text(), flags=re.M)[1:]


def toolbar_style():
    objects = unity_objects(PROJECT / "Scenes" / "MainScene.unity")
    toolbar = next(obj for obj in objects if "\n  m_Name: Toolbar\n" in obj)
    components = [int(id_) for id_ in re.findall(r"component: \{fileID: (\d+)\}", toolbar)]
    # Follow the scene's component references instead of hard-coding Unity file IDs.
    scene = (PROJECT / "Scenes" / "MainScene.unity").read_text()
    by_id = dict(zip(map(int, re.findall(r"^--- !u!\d+ &(-?\d+)\n", scene, re.M)), objects))
    transform = by_id[components[0]]
    background = next(by_id[id_] for id_ in components if "UnityEngine.UI.Image\n" in by_id[id_])
    layout = next(by_id[id_] for id_ in components if "UnityEngine.UI.HorizontalLayoutGroup\n" in by_id[id_])

    guid = re.search(r"guid: (\w+)", field(background, "m_Sprite"))[1]
    sprite = next(path for path in (PROJECT / "Art").rglob("*.png.meta")
                  if re.search(rf"^guid: {guid}$", path.read_text(), re.M))
    border = vector(sprite.read_text(), "spriteBorder")
    slices = " ".join(str(border[axis]) for axis in "wzyx")
    data = base64.b64encode(sprite.with_suffix("").read_bytes()).decode("ascii")
    return {
        "panel": vector(transform, "m_SizeDelta"),
        "gap": float(field(layout, "m_Spacing")),
        "slices": slices,
        "sprite": f"data:image/png;base64,{data}",
    }


def available_days():
    return sorted(int(path.stem.removeprefix("Day_"))
                  for path in (PROJECT / "Data" / "Days").glob("Day_*.asset"))


def preview(day):
    unlocked = set()
    days = available_days()
    for number in days:
        if number > day:
            break
        spec = (PROJECT / "Data" / "Days" / f"Day_{number}.asset").read_text()
        listing = re.search(r"^    UnlockFacilityIds:\s*\n((?:    - [^\n]+\n)*)", spec, re.M)
        if listing:
            unlocked.update(re.findall(r"^    - (.+)$", listing[1], re.M))

    tools = []
    for path in (PROJECT / "Data" / "Facilities").glob("Facility_*.asset"):
        spec = path.read_text()
        if field(spec, "Id") not in unlocked or field(spec, "PlayerBuildable") != "1":
            continue
        name = field(spec, "DisplayName")
        tools.append((int(field(spec, "sortOrder")), {
            "id": field(spec, "Id"),
            "name": json.loads(name) if name.startswith('"') else name,
            "price": int(field(spec, "BuildCost")),
        }))

    prefab = unity_objects(PROJECT / "Prefabs" / "ToolBtn.prefab")
    button = next(obj for obj in prefab if obj.startswith("RectTransform:\n"))
    label = next(obj for obj in prefab if "TMPro.TextMeshProUGUI\n" in obj)
    return {**toolbar_style(), "days": days, "tools": [tool for _, tool in sorted(tools, key=lambda entry: entry[0])],
            "slot": vector(button, "m_SizeDelta"), "fontSize": float(field(label, "m_fontSize"))}


class PreviewHandler(BaseHTTPRequestHandler):
    def do_GET(self):
        url = urlsplit(self.path)
        status = 200
        if url.path == "/":
            response = PAGE.read_bytes()
            content_type = "text/html; charset=utf-8"
        elif url.path == "/toolbar.json":
            content_type = "application/json; charset=utf-8"
            try:
                data = preview(int(parse_qs(url.query).get("day", ["1"])[0]))
            except (OSError, StopIteration, ValueError, TypeError, KeyError) as error:
                status = 422
                data = {"error": str(error) or "툴바 구성 또는 PNG를 찾을 수 없습니다."}
            response = json.dumps(data, ensure_ascii=False).encode()
        else:
            self.send_error(404)
            return
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(response)))
        self.end_headers()
        self.wfile.write(response)

    def log_message(self, *_):
        pass


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--port", type=int, default=8765)
    port = parser.parse_args().port
    with ThreadingHTTPServer(("127.0.0.1", port), PreviewHandler) as server:
        print(f"Mosaic toolbar preview: http://127.0.0.1:{port}/", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
