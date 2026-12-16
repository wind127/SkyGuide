"""Opt-in downloads for the local icon experiments. Python 3.10+, no dependencies.
Verifies GGUF weights and the pinned llama.cpp CPU archive. Does not run the archive.
"""
import argparse
import concurrent.futures
import hashlib
import os
from pathlib import Path
import threading
import time
from urllib.request import Request, urlopen

MODELS = {
    "owl": (
        "mradermacher/GUI-Owl-1.5-2B-Instruct-GGUF",
        "a0592aa615540e507a918bc6281fdbfc1b441361",
        [
            ("GUI-Owl-1.5-2B-Instruct.Q4_K_M.gguf", 1107410432,
             "5fd2c77781a14a91128928b5bd313252aab076b44682396af4bb2c99667f5ef5"),
            ("GUI-Owl-1.5-2B-Instruct.mmproj-Q8_0.gguf", 445053216,
             "16748786911f630d0c14869ac28999f77715053a62b2a00d2327021bd6d2afb7"),
        ],
    ),
    "qwen": (
        "Qwen/Qwen3-VL-2B-Instruct-GGUF",
        "52d6c8ffea26cc873ac5ad116f8631268d7eb503",
        [
            ("Qwen3VL-2B-Instruct-Q4_K_M.gguf", 1107409952,
             "089d75c52f4b7ffc56ba998ffc50aae89fcafc755f9e7208aacca281dca6c2ae"),
            ("mmproj-Qwen3VL-2B-Instruct-Q8_0.gguf", 445053216,
             "f9a68fabba69c3b81e153367b2c7521030b0fa8bb0de400c9599c8e6725f9c82"),
        ],
    ),
}
CHUNK = 8 * 1024 * 1024
RUNTIME = "llama-b13361-bin-win-cpu-x64.zip"
RUNTIME_HASH = "1f5697de2e5a40aedc7ac3397603e1ff48babf8ee0e9fdabbb48155e68ba30dd"


def checksum(path):
    h = hashlib.sha256()
    with path.open("rb") as f:
        for block in iter(lambda: f.read(1048576), b""):
            h.update(block)
    return h.hexdigest()


def download(folder, repo, revision, name, size, digest):
    target = folder / name
    if target.exists():
        if target.stat().st_size != size or checksum(target) != digest:
            raise ValueError(f"Existing file did not pass verification: {name}")
        print("Verified", name)
        return
    temp = target.with_suffix(".gguf.partial")
    progress = target.with_suffix(".progress.partial")
    if not temp.exists():
        with temp.open("xb") as f:
            f.truncate(size)
        progress.write_text("", encoding="ascii")
    if temp.stat().st_size != size:
        raise ValueError(f"Unexpected partial file size: {temp}")
    done = set(progress.read_text(encoding="ascii").split()) if progress.exists() else set()
    url = f"https://huggingface.co/{repo}/resolve/{revision}/{name}"
    lock = threading.Lock()

    def get(start):
        if str(start) in done:
            return
        end = min(start + CHUNK, size) - 1
        headers = {"User-Agent": "SkyGuide-Eval/0.2", "Accept-Encoding": "identity",
                   "Range": f"bytes={start}-{end}"}
        for retry in range(7):
            try:
                with urlopen(Request(url, headers=headers), timeout=90) as response:
                    if response.status != 206 or response.getheader("Content-Range") != f"bytes {start}-{end}/{size}":
                        raise OSError("Unexpected Content-Range")
                    data = response.read(end - start + 2)
                    if len(data) != end - start + 1:
                        raise OSError("Truncated response")
                break
            except OSError as error:
                print(f"Range {start} retry {retry + 1} ({type(error).__name__})", flush=True)
                if retry == 6:
                    raise RuntimeError(f"Unable to download range at {start}. Rerun to resume.") from None
                time.sleep(min(20, 2 ** retry))
        with lock, temp.open("r+b") as f, progress.open("a", encoding="ascii") as log:
            f.seek(start)
            f.write(data)
            f.flush()
            log.write(f"{start}\n")
            done.add(str(start))
            if len(done) % 8 == 0:
                print(f"{name}: {len(done)}/{(size + CHUNK - 1) // CHUNK} ranges", flush=True)

    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as pool:
        list(pool.map(get, range(0, size, CHUNK)))
    if checksum(temp) != digest:
        raise ValueError(f"SHA-256 mismatch for {name}. Start again in an empty folder.")
    os.rename(temp, target)
    progress.unlink(missing_ok=True)
    print(f"Verified {name} · {digest}", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model", choices=MODELS, default="owl")
    parser.add_argument("--vulkan", action="store_true", help="Use the pinned Vulkan build for the GPU comparison")
    parser.add_argument("--out", type=Path, default=Path(__file__).resolve().parents[1] / ".local" / "grounders")
    args = parser.parse_args()
    repo, revision, files = MODELS[args.model]
    args.out.mkdir(exist_ok=True, parents=True)
    filename, size, digest = ("llama-b13361-bin-win-vulkan-x64.zip", 30597316,
                              "987b5fc2058fdbefac6cd17eeafb3cc64304ecb3a9a829ea9f1f3b88ed7467e4") if args.vulkan else (
                                  RUNTIME, 27350584, RUNTIME_HASH)
    runtime = args.out / filename
    if not runtime.exists():
        url = "https://github.com/ggml-org/llama.cpp/releases/download/b13361/" + filename
        with urlopen(Request(url, headers={"User-Agent": "SkyGuide-Eval/0.2"}), timeout=180) as response:
            raw = response.read(size + 1)
        if len(raw) != size or hashlib.sha256(raw).hexdigest() != digest:
            raise ValueError("Unexpected llama.cpp archive")
        with runtime.open("xb") as f:
            f.write(raw)
    if checksum(runtime) != digest:
        raise ValueError("Runtime archive failed SHA-256 verification")
    print(f"Verified {filename}", flush=True)
    for metadata in files:
        download(args.out, repo, revision, *metadata)


if __name__ == "__main__":
    main()
