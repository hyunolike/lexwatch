"""Explicit offline CLI: no provider configuration is read or invoked."""
import argparse
import json
import os
from pathlib import Path
import socket
import tempfile


def no_network(*args, **kwargs):
    raise RuntimeError("Network is disabled in the retrieval lab")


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
    # Finish every validation before replacing any existing result.
    staged = []
    try:
        for path in (args.output, args.web_output):
            path.parent.mkdir(parents=True, exist_ok=True)
            with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as f:
                f.write(payload)
                staged.append((Path(f.name), path))
        for temp, path in staged:
            os.replace(temp, path)
    finally:
        for temp, _ in staged:
            temp.unlink(missing_ok=True)
    print(json.dumps({"queries": len(result["cases"]), "libraries": result["provenance"]["libraries"], "summary": result["summary"]}, ensure_ascii=False))


if __name__ == "__main__":
    main()
