"""Independently rescore saved centers. No model, network, screenshots or OCR needed."""
from argparse import ArgumentParser
from collections import Counter
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
INDEXES = {
    "pc": ("screenspot/desktop.json", "96f494e0b28eead9187c67794b02bde63350b9cb753acc5fc0384fa77c7182a4"),
    "pro": ("screenspot-pro/pro.json", "5f0aebeff9d4ba4e54d7b8b9a0434caebf41982d3a1a0e3fc40e72894aecab6c"),
    "app": ("editors/frames/apps.json", None),
}


def validate(path):
    data = json.loads(path.read_bytes())
    rows = data["samples"]
    info = data["environment"]
    dataset = info.get("Dataset", "")
    prefix = rows[0]["name"].split("-")[0]
    index, expected_hash = INDEXES[prefix]
    index_path = ROOT / ".local" / index
    if prefix == "app" and (path.parent / "apps-index.json").is_file():
        index_path = path.parent / "apps-index.json"
    raw = index_path.read_bytes()
    if expected_hash and hashlib.sha256(raw).hexdigest() != expected_hash:
        raise ValueError("Unexpected public benchmark revision")
    items = json.loads(raw)
    dev = "dev" in dataset or "dev" in path.stem
    eligible = {f"{prefix}-{i:03}": r for i, r in enumerate(items)
                if r["data_source"] == "windows" and (prefix != "pc" or
                   (r["img_filename"][3] in "012345") == dev)}
    sums = []
    groups = {}
    for stat in data["stats"]:
        name = stat["suite"]
        if name == "Public frame OCR":
            continue
        kind = "text" if name == "Windows text" else "icon"
        required = {i for i, r in eligible.items() if r["data_type"] == kind}
        samples = [s for s in rows if s["suite"] == name]
        if len(samples) != len(required) or {s["name"] for s in samples} != required:
            raise ValueError(f"Missing, duplicate or extra rows in {path} {name}")
        counts = Counter()
        predictions = {}
        for sample in samples:
            point = sample.get("center")
            target = eligible[sample["name"]]
            x, y, w, h = target["bbox"]
            hit = bool(point and x <= point["x"] <= x + w and y <= point["y"] <= y + h)
            if hit != sample["passed"] or bool(point) != sample["observed"].startswith("point "):
                raise ValueError(f"Incorrect decision at {path} {name} {sample['name']}")
            counts["hit" if hit else "wrong" if point else "abstain"] += 1
            predictions[sample["name"]] = point
        groups[name] = predictions
        if counts["hit"] != stat["hits"] or sum(counts.values()) != stat["total"]:
            raise ValueError(f"Incorrect summary at {path} {name}")
        sums.append(f"{name} {counts['hit']}/{len(samples)} wrong {counts['wrong']} abstain {counts['abstain']}")
    if "Hybrid" in groups and "Model" in groups:
        for row in rows:
            if row["suite"] != "Hybrid":
                continue
            origin = "Local" if row["detail"].split(" · ")[0] == "local" else "Model"
            if groups[origin][row["name"]] != row.get("center"):
                raise ValueError(f"Hybrid source mismatch at {path} {row['name']}")
    print(path.name, " | ".join(sums))


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("reports", type=Path, nargs="+", help="One or more v0.2 result JSON files")
    for report in parser.parse_args().reports:
        validate(report)
