"""API keys for the media tools: environment first, then the untracked .env in the project root."""
import os
from pathlib import Path

ENV_FILE = Path(__file__).resolve().parent.parent / ".env"


def key(*names: str) -> str:
    """The first of these variables that is set, or an empty string."""
    values = {}
    if ENV_FILE.exists():
        for line in ENV_FILE.read_text(encoding="utf-8-sig", errors="replace").splitlines():
            name, found, value = line.partition("=")
            if found and not name.lstrip().startswith("#"):
                values[name.strip()] = value.strip().strip("\"'")
    for source in (os.environ, values):
        for name in names:
            if (source.get(name) or "").strip():
                return source[name].strip()
    return ""
