"""Install the optional local Heart runtime on Windows with Python 3.12."""
from hashlib import file_digest
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import urllib.request
import venv

ROOT = Path(__file__).resolve().parents[1]
BASE = "https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.0/"
FILES = {
    "kokoro-v1.0.onnx": "7d5df8ecf7d4b1878015a32686053fd0eebe2bc377234608764cc0ef3636a6c5",
    "voices-v1.0.bin": "bca610b8308e8d99f32e6fe4197e7ec01679264efed0cac9140fe9c29f1fbf7d",
}


def verify(path, expected):
    with path.open("rb") as stream:
        if file_digest(stream, "sha256").hexdigest() != expected:
            raise SystemExit(f"Checksum mismatch for {path.name}. Check the source before retrying.")


def main():
    if sys.platform != "win32" or sys.version_info[:2] != (3, 12) or sys.maxsize <= 2**32:
        raise SystemExit("Run with Python 3.12 x64 on Windows.")
    folder = ROOT / "models/kokoro"
    folder.mkdir(parents=True, exist_ok=True)
    for name, expected in FILES.items():
        target = folder / name
        if target.exists():
            verify(target, expected)
            continue
        with tempfile.TemporaryDirectory(dir=folder) as temp:
            part = Path(temp) / name
            with urllib.request.urlopen(BASE + name, timeout=90) as response, part.open("xb") as out:
                shutil.copyfileobj(response, out)
            verify(part, expected)
            part.rename(target)
    env = ROOT / "runtime/kokoro-python"
    python = env / "Scripts/python.exe"
    if not python.exists():
        venv.create(env, with_pip=True)
    subprocess.run([str(python), "-I", "-m", "pip", "--isolated", "install", "--only-binary=:all:",
                    "--disable-pip-version-check", "--require-hashes", "-r", str(ROOT / "tools/speech.lock")], check=True)


if __name__ == "__main__":
    main()
