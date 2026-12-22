"""Temporary files for Runity development checks."""
import os
from pathlib import Path
import tempfile


def temporary_root():
    configured = os.environ.get("RUNITY_TEMP")
    if configured:
        root = Path(configured).expanduser().resolve()
    else:
        package = Path(__file__).resolve().parents[1]
        if package.parent.name != "Assets":
            raise RuntimeError("Set RUNITY_TEMP to a dedicated RunityTemp directory.")
        root = package.parent.parent.parent / "RunityTemp"
    root.mkdir(parents=True, exist_ok=True)
    return root


def temporary_directory():
    return tempfile.TemporaryDirectory(prefix="RunityTest-", dir=temporary_root())
