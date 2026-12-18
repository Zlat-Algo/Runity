"""Build a clean UPM Git snapshot from committed package files.

Usage: python Tools~/build_upm.py <empty-directory>
The destination is never cleared or modified if it contains files.
"""

import pathlib
import shutil
import subprocess
import sys


def build_upm(destination):
    root = pathlib.Path(__file__).resolve().parents[1]
    destination = pathlib.Path(destination).resolve()
    if destination == root or root in destination.parents:
        raise SystemExit("Выберите папку вне пакета.")
    if destination.exists() and (not destination.is_dir() or any(destination.iterdir())):
        raise SystemExit("Папка назначения должна быть пустой.")

    def git(*args):
        return subprocess.check_output(["git", "-C", str(root), *args])

    if git("status", "--porcelain", "--", "."):
        raise SystemExit("Сначала сохраните изменения пакета в Git.")
    excluded = {"AGENTS.md", "AUDIT.md", "UX.md", "AGENTS.md.meta", "AUDIT.md.meta", "UX.md.meta"}
    paths = git("-c", "core.quotepath=false", "ls-files", "-z", "--", ".").decode("utf-8").split("\0")
    files = []
    for name in filter(None, paths):
        relative = pathlib.PurePosixPath(name)
        if relative.is_absolute() or ".." in relative.parts:
            raise SystemExit("Недопустимый путь в Git: " + name)
        if relative.parts[0] in {"Tools~", "Tests~", ".gitignore"} or name in excluded:
            continue
        source = root.joinpath(*relative.parts)
        if source.is_symlink() or not source.is_file():
            raise SystemExit("Ожидался обычный файл: " + name)
        files.append((source, destination.joinpath(*relative.parts)))
    destination.mkdir(parents=True, exist_ok=True)
    for source, target in files:
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, target)
    print(f"Подготовлено файлов: {len(files)}. Папка: {destination}")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    build_upm(sys.argv[1])
