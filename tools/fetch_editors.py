"""Fetch versioned web distributions for the offline application test. Standard library only."""
from hashlib import sha256
from io import BytesIO
from pathlib import Path
from tarfile import open as open_tar
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[1] / ".local"
DEST = ROOT / "editors"
REGISTRY = "https://registry.npmjs.org/"
SOURCES = (
    ("quill.tgz", REGISTRY + "quill/-/quill-2.0.3.tgz",
     "3a8a6cb4383b65e93552ea3da79a796eb0be5d2ca08390f1add0208fb23e6f42",
     ["quill.snow.css", "quill.js"]),
    ("toast.tgz", REGISTRY + "@toast-ui/editor/-/editor-3.2.2.tgz",
     "565da2df39c2e27a954df3a0364c2c98820634246ea77ee44c4350e6ddca5118",
     ["toastui-editor.css", "theme/toastui-editor-dark.css"]),
    ("toastui-editor-all.min.js", "https://uicdn.toast.com/editor/3.2.2/toastui-editor-all.min.js",
     "f50e1b7c0fc4e5d9a1ccd0d8be78cb3a950ccb3bf676fbf1627810c76aeaedd8", []),
    ("photoswipe.tgz", REGISTRY + "photoswipe/-/photoswipe-5.4.4.tgz",
     "4615d56b1f4f8e40f70c9f433a97803e5131d7166285b467ff63d26e42ef397b",
     ["photoswipe.css", "umd/photoswipe.umd.min.js"]),
)


def fetch():
    DEST.mkdir(exist_ok=True, parents=True)
    for name, url, digest, allowed in SOURCES:
        path = ROOT / name
        if path.is_file():
            data = path.read_bytes()
        else:
            with urlopen(url, timeout=90) as stream:
                data = stream.read(5 * 1024 * 1024)
        if sha256(data).hexdigest() != digest:
            raise ValueError(f"Unexpected bytes in {name}")
        if not path.exists():
            path.write_bytes(data)
        if allowed:
            with open_tar(fileobj=BytesIO(data), mode="r:gz") as package:
                for entry in allowed:
                    content = package.extractfile("package/dist/" + entry).read()
                    (DEST / Path(entry).name).write_bytes(content)
        else:
            (DEST / name).write_bytes(data)
        print("Verified", name)


if __name__ == "__main__":
    fetch()
