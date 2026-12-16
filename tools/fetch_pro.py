"""Build the deterministic, disjoint Windows icon slice described in docs/ICON_STUDY.md.
Only annotations and 64 public screenshots. Nothing is captured from the desktop.
"""
import argparse
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import json
from pathlib import Path
import re
import time
from urllib.parse import quote
from urllib.request import Request, urlopen

REV = "210e78d3844251110bff86c95835ebd37a6930fa"
REPO = "likaixin/ScreenSpot-Pro"
META = f"https://huggingface.co/api/datasets/{REPO}/revision/{REV}?blobs=true"
BASE = f"https://huggingface.co/datasets/{REPO}/resolve/{REV}/"
INDEX_SHA = "4abd0ac06ddc8c3ccf760a22ec813858037d58d6c05faff51fe5f31b6071ff4e"


def digest(data):
    return sha256(data).hexdigest()


def read(url, limit=3_000_000):
    for attempt in range(5):
        try:
            with urlopen(Request(url, headers={"User-Agent": "SkyGuide-Eval/0.2"}), timeout=60) as r:
                raw = r.read(limit + 1)
            if len(raw) > limit:
                raise ValueError("Oversized input")
            return raw
        except OSError:
            if attempt == 4:
                raise
            time.sleep(2 ** attempt)


def prepare(folder):
    meta = folder / "repository.json"
    if not meta.exists():
        meta.write_bytes(read(META))
    info = json.loads(meta.read_bytes())
    if info["sha"] != REV:
        raise ValueError("Unexpected revision")
    files = {f["rfilename"]: f for f in info["siblings"]}
    names = sorted(n for n in files if re.fullmatch(r"annotations/[a-z_]+_windows\.json", n))

    def fetch_index(n):
        dest = folder / Path(n).name
        if not dest.exists():
            dest.write_bytes(read(BASE + n))
        return dest.read_bytes()

    with ThreadPoolExecutor(3) as pool:
        indexes = list(pool.map(fetch_index, names))
    if len(indexes) != 16 or digest(b"".join(indexes)) != INDEX_SHA:
        raise ValueError("Unexpected ScreenSpot-Pro annotation set")

    rows = []
    for name, index in zip(names, indexes):
        icons = (item for item in json.loads(index) if item["ui_type"] == "icon")
        seen = set()
        for item in sorted(icons, key=lambda r: digest(str(r["id"]).encode())):
            path = item["img_filename"]
            if path in seen:
                continue
            seen.add(path)
            image = files["images/" + path]
            if image["size"] > 8_000_000 or item["platform"] != "windows":
                raise ValueError("Unexpected image or platform")
            x, y, right, bottom = item["bbox"]  # Pro stores xyxy. ScreenSpot-v2 stores xywh.
            w, h = item["img_size"]
            if not 0 <= x < right <= w or not 0 <= y < bottom <= h:
                raise ValueError("Invalid bounding box")
            rows.append(dict(img_filename=f"pro_{len(rows):03d}.png",
                             source_file=path, app=Path(name).stem.removesuffix("_windows"),
                             width=w, height=h, instruction=item["instruction"],
                             instruction_cn=item["instruction_cn"], data_type="icon", data_source="windows",
                             bbox=[x, y, right-x, bottom-y], sha256=image["lfs"]["sha256"]))
            if len(seen) == 4:
                break
    if len(rows) != 64 or len({r["sha256"] for r in rows}) != 64:
        raise ValueError("Unexpected number of independent samples")
    return rows


def main(folder):
    folder.mkdir(exist_ok=True, parents=True)
    rows = prepare(folder)
    raw = json.dumps(rows, ensure_ascii=False, sort_keys=True, separators=(",", ":")).encode()
    if digest(raw) != "5f0aebeff9d4ba4e54d7b8b9a0434caebf41982d3a1a0e3fc40e72894aecab6c":
        raise ValueError("Unexpected image manifest")
    print(f"Pro index SHA-256 {digest(raw)}", flush=True)

    def verify_image(row):
        dest = folder / row["img_filename"]
        data = dest.read_bytes() if dest.exists() else read(BASE + "images/" + quote(row["source_file"]), 8_000_000)
        if digest(data) != row["sha256"] or not data.startswith(b"\x89PNG\r\n\x1a\n"):
            raise ValueError(f"Invalid image {dest.name}")
        if not dest.exists():
            dest.write_bytes(data)

    with ThreadPoolExecutor(3) as pool:
        for count, _ in enumerate(pool.map(verify_image, rows), 1):
            if count % 8 == 0:
                print(f"{count}/{len(rows)} verified", flush=True)
    (folder / "pro.json").write_bytes(raw)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=Path(__file__).resolve().parents[1] / ".local" / "screenspot-pro")
    main(parser.parse_args().out)
