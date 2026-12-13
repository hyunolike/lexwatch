"""Explicit offline CLI: no provider configuration is read or invoked."""
import argparse
import json
import os
from pathlib import Path
import socket
import tempfile


def no_network(*args, **kwargs):
    raise RuntimeError("Network is disabled in the retrieval lab")


def publish(payload: bytes, paths: tuple[Path, Path]):
    """Stage both files, then roll back ordinary replacement failures as a pair.

    Per-file replacement is atomic; a process kill between replacements is not a
    filesystem transaction. Retain recovery backups if rollback itself fails.
    """
    paths = tuple(path.resolve() for path in paths)
    if paths[0] == paths[1]:
        raise ValueError("report and web output must be distinct files")
    for path in paths:
        if path.exists() and not path.is_file():
            raise IsADirectoryError(str(path))
    temporary: list[Path] = []
    staged = []
    published = []
    keep_backups = False

    def stage(path, contents):
        with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as f:
            temp = Path(f.name)
            temporary.append(temp)
            f.write(contents)
        return temp

    try:
        for path in paths:
            path.parent.mkdir(parents=True, exist_ok=True)
            backup = stage(path, path.read_bytes()) if path.exists() else None
            staged.append((path, stage(path, payload), backup))
        try:
            for path, temp, backup in staged:
                os.replace(temp, path)
                published.append((path, backup))
        except OSError as error:
            failures = []
            for path, backup in reversed(published):
                try:
                    if backup is None:
                        path.unlink()
                    else:
                        os.replace(backup, path)
                except OSError as recovery:
                    recovery.add_note(f"Recovery backup for {path}: {backup}")
                    failures.append(recovery)
            if failures:
                keep_backups = True
                raise ExceptionGroup("output replacement and recovery failed", [error, *failures])
            raise
    finally:
        backups = {backup for _, _, backup in staged} if keep_backups else set()
        for temp in temporary:
            if temp not in backups:
                temp.unlink(missing_ok=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[3])
    parser.add_argument("--corpus", type=Path)
    parser.add_argument("--cache", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--web-output", type=Path, required=True)
    args = parser.parse_args()
    socket.socket.connect = no_network
    socket.socket.connect_ex = no_network
    socket.create_connection = no_network
    from .evaluate import load_inputs, evaluate
    corpus, cache = load_inputs(args.root, args.corpus, args.cache)
    result = evaluate(corpus, cache)
    payload = (json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n").encode()
    publish(payload, (args.output, args.web_output))
    print(json.dumps({"queries": len(result["cases"]), "libraries": result["provenance"]["libraries"], "summary": result["summary"]}, ensure_ascii=False))


if __name__ == "__main__":
    main()
