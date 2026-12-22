"""Build a clean UPM Git snapshot from committed package files.

Usage: python Tools~/build_upm.py <empty-directory>
The destination is never cleared or modified if it contains files.
"""

import pathlib
import re
import shutil
import subprocess
import sys
from urllib.parse import unquote, urlsplit


def validate_readme(root, tracked, included):
    """Проверяет ссылки README до создания снимка, включая ссылки на main."""
    text = (root / "README.md").read_text(encoding="utf-8-sig")
    links = re.findall(r'!?\[[^\]\n]*\]\(\s*(<[^>]+>|[^\s)]+)', text)
    links += re.findall(r'^\s*\[[^\]\n]+\]:\s*(<[^>]+>|\S+)', text, re.MULTILINE)
    prefix = "https://github.com/Zlat-Algo/Runity/blob/main/"
    errors = []
    for link in links:
        link = link.strip("<>")
        if link.startswith(prefix):
            target = unquote(urlsplit(link[len(prefix):]).path)
            allowed = tracked
        else:
            url = urlsplit(link)
            if url.scheme or url.netloc or not url.path:
                continue
            target = unquote(url.path)
            allowed = included
        path = pathlib.PurePosixPath(target)
        if path.is_absolute() or ".." in path.parts or not (
            path.as_posix() in allowed or any(p.startswith(path.as_posix().rstrip("/") + "/") for p in allowed)
        ):
            errors.append(link)
    if errors:
        raise SystemExit("Неработающие ссылки README: " + ", ".join(errors))


def build_upm(destination, allow_dirty=False):
    root = pathlib.Path(__file__).resolve().parents[1]
    destination = pathlib.Path(destination).resolve()
    if destination == root or root in destination.parents:
        raise SystemExit("Выберите папку вне пакета.")
    if destination.exists() and (not destination.is_dir() or any(destination.iterdir())):
        raise SystemExit("Папка назначения должна быть пустой.")

    def git(*args):
        return subprocess.check_output(["git", "-C", str(root), *args])

    if not allow_dirty and git("status", "--porcelain", "--", "."):
        raise SystemExit("Сначала сохраните изменения пакета в Git.")
    excluded = {"AGENTS.md", "AUDIT.md", "UX.md", "AGENTS.md.meta", "AUDIT.md.meta", "UX.md.meta"}
    paths = git("-c", "core.quotepath=false", "ls-files", "-z", *(["--cached", "--others", "--exclude-standard"] if allow_dirty else []), "--", ".").decode("utf-8").split("\0")
    files = []
    tracked = set(filter(None, paths))
    included = set()
    for name in filter(None, paths):
        relative = pathlib.PurePosixPath(name)
        if relative.is_absolute() or ".." in relative.parts:
            raise SystemExit("Недопустимый путь в Git: " + name)
        if relative.parts[0] in {"Tools~", "Tests~", ".github", ".gitignore"} or name in excluded:
            continue
        source = root.joinpath(*relative.parts)
        if source.is_symlink() or not source.is_file():
            raise SystemExit("Ожидался обычный файл: " + name)
        files.append((source, destination.joinpath(*relative.parts)))
        included.add(name)
    validate_readme(root, tracked, included)
    destination.mkdir(parents=True, exist_ok=True)
    for source, target in files:
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, target)
    print(f"Подготовлено файлов: {len(files)}. Папка: {destination}")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    build_upm(sys.argv[1])
