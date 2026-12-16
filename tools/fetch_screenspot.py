"""Fetch the Windows portion of OS-Copilot/ScreenSpot-v2 using Python's standard library.

The repository does not redistribute the screenshots. No download occurs in the app or
in the default tests. This script checks the annotation file, ZIP central directory,
member names, sizes and CRCs. It uses HTTP byte ranges to avoid fetching the 1.33 GB ZIP.
"""

import argparse
import binascii
import concurrent.futures
import hashlib
import io
import json
from pathlib import Path
import re
import time
from urllib.request import Request, urlopen
import zipfile


REVISION = "5efbb1f1b5463a575f2eb7bc30fe29e49c15f93c"
BASE = f"https://huggingface.co/datasets/OS-Copilot/ScreenSpot-v2/resolve/{REVISION}/"
INDEX_HASH = "96f494e0b28eead9187c67794b02bde63350b9cb753acc5fc0384fa77c7182a4"
ARCHIVE = BASE + "screenspotv2_image.zip"
LENGTH = 1_331_012_233
TAIL = 131_072
TAIL_HASH = "79902f6d3713db208fc3e7cbc4c637f1311f81696888ad023ef2b43ea54edbaf"


def fetch(url, start=0, end=None):
    size = 76_936 if end is None else end - start
    headers = {"User-Agent": "SkyGuide-Eval/0.1", "Accept-Encoding": "identity"}
    if end is not None:
        headers["Range"] = f"bytes={start}-{end-1}"
    for attempt in range(4):
        try:
            with urlopen(Request(url, headers=headers), timeout=45) as response:
                if end is not None:
                    required = f"bytes {start}-{end - 1}/{LENGTH}"
                    if response.status != 206 or response.getheader("Content-Range") != required:
                        raise OSError("The server did not honor the requested byte range")
                data = response.read(size + 1)
                if len(data) != size:
                    raise OSError("Unexpected response size")
                return data
        except OSError:
            if attempt == 3:
                raise
            time.sleep(2 ** attempt)


def checked(path, url, digest, *byte_range):
    data = path.read_bytes() if path.is_file() else fetch(url, *byte_range)
    if hashlib.sha256(data).hexdigest() != digest:
        raise ValueError(f"Hash mismatch in {path.name}")
    if not path.is_file():
        path.write_bytes(data)
    return data


class PartialArchive(io.RawIOBase):
    """Read-only, seekable view of the central directory and one contiguous group."""

    def __init__(self, tail, start=0, block=b""):
        self.position = 0
        self.tail = tail
        self.start = start
        self.block = block

    def seekable(self):
        return True

    def tell(self):
        return self.position

    def seek(self, offset, whence=0):
        self.position = (0, self.position, LENGTH)[whence] + offset
        return self.position

    def read(self, size=-1):
        start = self.position
        end = LENGTH if size < 0 else min(start + size, LENGTH)
        self.position = end
        if start >= LENGTH - TAIL:
            return self.tail[start - LENGTH + TAIL:end - LENGTH + TAIL]
        if self.start <= start <= end <= self.start + len(self.block):
            return self.block[start - self.start:end - self.start]
        raise OSError("Read outside the verified ZIP directory or selected block")


def main(folder):
    folder.mkdir(exist_ok=True, parents=True)
    index = checked(folder / "desktop.json", BASE + "screenspot_desktop_v2.json", INDEX_HASH)
    tail = checked(folder / "end.data", ARCHIVE, TAIL_HASH, LENGTH - TAIL, LENGTH)
    names = {s["img_filename"] for s in json.loads(index) if s["data_source"] == "windows"}
    if len(names) != 131 or any(not re.fullmatch(r"pc_[a-f0-9-]{36}\.png", n) for n in names):
        raise ValueError("Unexpected Windows image list")

    with zipfile.ZipFile(PartialArchive(tail)) as z:
        items = sorted((z.getinfo("screenspotv2_image/" + n) for n in names), key=lambda x: x.header_offset)

    groups = []
    for item in items:
        if max(item.compress_size, item.file_size) > 2_000_000:
            raise ValueError("Unexpected image size")
        destination = folder / Path(item.filename).name
        if destination.is_file():
            data = destination.read_bytes()
            if len(data) == item.file_size and binascii.crc32(data) == item.CRC:
                continue
            raise ValueError(f"Existing file has an unexpected checksum: {destination.name}")
        start = item.header_offset
        end = start + item.compress_size + 4096
        if groups and start - groups[-1][1] < 450_000 and end - groups[-1][0] < 4_000_000:
            groups[-1][1] = end
            groups[-1][2].append(item.filename)
        else:
            groups.append([start, end, [item.filename]])

    def extract(group):
        start, end, files = group
        block = fetch(ARCHIVE, start, end)
        with zipfile.ZipFile(PartialArchive(tail, start, block)) as z:
            for name in files:
                png = z.read(name)  # Python validates the member CRC here.
                if not png.startswith(b"\x89PNG\r\n\x1a\n"):
                    raise ValueError("Unexpected image format")
                (folder / Path(name).name).write_bytes(png)
        return len(files)

    print(f"Fetching {len(groups)} ranges from the pinned ScreenSpot-v2 archive", flush=True)
    total = len(items) - sum(len(g[2]) for g in groups)
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as workers:
        jobs = [workers.submit(extract, group) for group in groups]
        for job in concurrent.futures.as_completed(jobs):
            total += job.result()
            print(f"{total}/{len(items)} Windows screenshots verified", flush=True)
    print(f"Ready. {total} unique Windows screenshots for 159 instructions.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=Path(__file__).resolve().parents[1] / ".local" / "screenspot")
    main(parser.parse_args().out)
