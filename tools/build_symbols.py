"""Rebuild the small vector subsets checked into SkyGuide. Optional, standard library only.
Lucide is used by the recognizer. Tabler is used only for a separate toolbar stress test.
Never extracts package trees or runs package code.
"""

import base64
import hashlib
import json
import re
from pathlib import Path
import tarfile
from urllib.request import urlopen
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
SOURCES = {
    "lucide": ("https://registry.npmjs.org/lucide-static/-/lucide-static-0.468.0.tgz",
               "JvpWui2umxRyEVMoETfMzb+qKqibV/sdoqJbKmW1JLdkuhXluJKoO6NqCbvCK/vAbUuH5bTEFD4T6uECsrNcnA=="),
    "tabler": ("https://registry.npmjs.org/@tabler/icons/-/icons-3.31.0.tgz",
               "dblAdeKY3+GA1U+Q9eziZ0ooVlZMHsE8dqP0RkwvRtEsAULoKOYaCUOcJ4oW1DjWegdxk++UAt2SlQVnmeHv+g=="),
}
SYMBOLS = """Add plus plus
Account user-round user
Settings settings settings
Download download download
Upload upload upload
Refresh refresh-cw refresh
Back arrow-left arrow-left
Forward arrow-right arrow-right
Home house home
Menu menu menu-2
More ellipsis dots
Search search search
Favorite star star
Like heart heart
Share share-2 share
History history history
FullScreen maximize maximize
Play play player-play
Pause pause player-pause
Previous skip-back player-skip-back
Next skip-forward player-skip-forward
Shuffle shuffle arrows-shuffle
Repeat repeat repeat
Mute volume-x volume-off
Volume volume-2 volume
Undo undo-2 arrow-back-up
Redo redo-2 arrow-forward-up
Print printer printer
Save save device-floppy
Copy copy copy
Cut scissors cut
Paste clipboard clipboard
Crop crop crop
RotateLeft rotate-ccw rotate
RotateRight rotate-cw rotate-clockwise
ZoomIn zoom-in zoom-in
ZoomOut zoom-out zoom-out
Filter filter filter
Help circle-help help
Folder folder folder
Mail mail mail
Calendar calendar-days calendar
Camera camera camera
Pin pin pin
Microphone mic microphone
Layers layers stack-2
Brush paintbrush brush
Pencil pencil pencil
Eraser eraser eraser
Move move arrows-move
Ruler ruler ruler-2
Lasso lasso lasso
Type type letter-t
Pen pen-tool vector-bezier
Palette palette palette
Lock lock lock
Grid layout-grid layout-grid
Image image photo
Attach paperclip paperclip
AlignLeft align-left align-left
NewFile file-plus file-plus
Highlight highlighter highlight
Bell bell bell
Keyboard keyboard keyboard
Desktop monitor device-desktop
Wifi wifi wifi
Bluetooth bluetooth bluetooth
Clock clock clock
Weather cloud-rain cloud-rain
Battery battery battery
Calculator calculator calculator
Language languages language"""
VARIANTS = """Account user
Account circle-user-round
Refresh refresh-ccw
Back chevron-left
Forward chevron-right
More ellipsis-vertical
Share share
FullScreen maximize-2
FullScreen expand
Undo undo
Redo redo
Favorite bookmark
Like thumbs-up
Search search-check
Calendar calendar
Mute volume-off
Repeat repeat-2
Brush brush
Weather cloud-sun
Weather cloud
Battery battery-full
Layers layers-2
Grid grid-3x3
Lock lock-keyhole
Lasso lasso-select
Language globe
Copy files
Bold bold
Italic italic
Underline underline
Strike strikethrough
Link link
Link link-2
BulletList list
NumberList list-ordered
CheckList list-checks
Code code
Code code-xml
Quote quote
Table table
Video video
Superscript superscript
Subscript subscript
AlignCenter align-center
AlignRight align-right
Heading heading
Heading heading-1
Indent indent-increase
Outdent indent-decrease
Brush paintbrush-vertical
Pen spline
Volume volume-1
Folder folder-open
Help badge-help
Settings settings-2
Download arrow-down-to-line
Upload arrow-up-from-line"""


def convert(shape):
    tag = shape.tag.split("}")[-1]
    if shape.get("stroke") == "none" and shape.get("fill") == "none":
        return ""
    if "transform" in shape.attrib:
        raise ValueError(tag)
    attr = shape.attrib
    if tag == "path":
        # A relative moveto at the start of an SVG element is relative to (0, 0).
        # Combining elements into one WPF path must not inherit the previous endpoint.
        d = attr["d"].strip()
        if d.startswith("m"):
            number = r"([-+]?(?:\d*\.\d+|\d+))"
            match = re.match(r"m\s*" + number + r"[\s,]*" + number, d)
            if not match:
                raise ValueError(d)
            rest = d[match.end():].lstrip(" ,")
            # Additional pairs following m are relative lineto instructions.
            line = "l" if rest and not rest[0].isalpha() else ""
            return f"M{match[1]} {match[2]}{line}{rest}"
        return d
    if tag == "line":
        return "M{x1} {y1} L{x2} {y2}".format(**attr)
    if tag in ("polygon", "polyline"):
        return "M " + attr["points"] + (" Z" if tag == "polygon" else "")
    if tag == "circle":
        x, y, r = (float(attr[k]) for k in ("cx", "cy", "r"))
        return f"M{x-r} {y} A{r} {r} 0 1 0 {x+r} {y} A{r} {r} 0 1 0 {x-r} {y} Z"
    if tag == "rect":
        x, y, w, h, r = (float(attr.get(k, 0)) for k in ("x", "y", "width", "height", "rx"))
        if not r:
            return f"M{x} {y} h{w} v{h} h-{w} Z"
        return (f"M{x+r} {y} H{x+w-r} Q{x+w} {y} {x+w} {y+r} V{y+h-r} Q{x+w} {y+h} {x+w-r} {y+h} "
                f"H{x+r} Q{x} {y+h} {x} {y+h-r} V{y+r} Q{x} {y} {x+r} {y} Z")
    raise ValueError("Unexpected SVG primitive: " + tag)


def build(source):
    url, expected = SOURCES[source]
    cache = ROOT / ".local" / (source + ".tgz")
    cache.parent.mkdir(exist_ok=True)
    if not cache.exists():
        with urlopen(url, timeout=120) as response:
            cache.write_bytes(response.read(16 * 1024 * 1024))
    if hashlib.sha512(cache.read_bytes()).digest() != base64.b64decode(expected):
        raise ValueError("Unexpected archive")
    production = source == "lucide"
    pairs = [(kind, a if production else b) for kind, a, b in (line.split() for line in SYMBOLS.splitlines())]
    if production:
        pairs.extend(tuple(line.split()) for line in VARIANTS.splitlines())
    dest = ROOT / ("src/SkyGuide.Desktop/Assets/Lucide.json" if production else "tests/SkyGuide.Eval/Tabler.json")
    prefix = "package/icons/" + ("" if production else "outline/")
    with tarfile.open(cache) as package:
        entries = []
        for kind, name in pairs:
            svg = ET.fromstring(package.extractfile(prefix + name + ".svg").read())
            if svg.get("viewBox") != "0 0 24 24" or svg.get("stroke-width") != "2":
                raise ValueError("Unexpected source symbol: " + name)
            path = " ".join(filter(None, (convert(elem) for elem in svg)))
            entries.append({"kind": kind, "name": name, "path": path})
        raw = "[\n" + ",\n".join("  " + json.dumps(r) for r in entries) + "\n]\n"
        dest.write_text(raw, encoding="utf-8", newline="\n")
        license_path = ROOT / "licenses" / (source.title() + ".txt")
        license_path.write_bytes(package.extractfile("package/LICENSE").read())
        print(f"{source}: {len(entries)} shapes")


if __name__ == "__main__":
    for library in SOURCES:
        build(library)
