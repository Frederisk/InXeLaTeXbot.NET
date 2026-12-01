"""Convert the legacy Python pickle databases to the JSON files used by the .NET port.

Usage (from anywhere):

    python InXeLaTeXbot-dotnet/tools/convert_pkl_to_json.py

Reads ``<repository>/pkl/{default,options,preambles,users}.pkl`` and writes:

* ``InXeLaTeXbot-dotnet/pkl/*.json``       - converted copies next to the legacy files
* ``InXeLaTeXbot-dotnet/resources/*.json`` - directly usable by the C# application
  (``default.json`` is only written to the ``pkl`` folder; it is an empty seed file)
"""

from __future__ import annotations

import json
import pickle
from pathlib import Path

DATABASES = ("default", "options", "preambles", "users")
RUNTIME_DATABASES = ("options", "preambles", "users")


def main() -> None:
    repository_root = Path(__file__).resolve().parents[2]
    source_directory = repository_root / "pkl"
    project_directory = repository_root / "InXeLaTeXbot-dotnet"
    converted_directory = project_directory / "pkl"
    resource_directory = project_directory / "resources"

    converted_directory.mkdir(parents=True, exist_ok=True)
    resource_directory.mkdir(parents=True, exist_ok=True)

    for name in DATABASES:
        source_file = source_directory / f"{name}.pkl"
        if not source_file.exists():
            raise FileNotFoundError(f"Missing pickle database: {source_file}")

        with source_file.open("rb") as stream:
            data = pickle.load(stream)

        text = json.dumps(data, ensure_ascii=False, indent=2) + "\n"
        (converted_directory / f"{name}.json").write_text(text, encoding="utf-8")

        if name in RUNTIME_DATABASES:
            (resource_directory / f"{name}.json").write_text(text, encoding="utf-8")

        print(f"{name}: {len(data)} entries converted")


if __name__ == "__main__":
    main()
