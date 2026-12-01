# InXeLaTeXbot (.NET port)

C# port of the Python `InXeLaTeXbot` project, kept in the same folder layout.

```
InXeLaTeXbot-dotnet/
  InXeLaTeXbot.slnx
  src/                     # console app (Telegram bot)
  test/                    # xUnit tests (ported from test/*.py)
  resources/               # copies of the Python resources + JSON data stores
  pkl/                     # converted JSON copies of the legacy pickle databases
  tools/                   # convert_pkl_to_json.py (pickle -> JSON)
  setup.ps1, launch.ps1    # counterparts of the Python scripts
  NOTES.md                 # decisions, known issues, remaining doubts
```

## Requirements

- .NET 10 SDK
- `xelatex` (TeX Live) on `PATH`
- `gs` (Ghostscript) on `PATH`

## Run

```
dotnet run --project src/InXeLaTeXbot.csproj --configuration Release
```

`launch.ps1` must be executed from `InXeLaTeXbot-dotnet` because all resource paths
(`resources/...`, `build/`, `log/`) are relative to the working directory, exactly as in
the Python project.

## Test

```
dotnet test InXeLaTeXbot.slnx --filter "Category!=Integration"
```

The tests tagged `Integration` require `xelatex` and Ghostscript, like the original
Python suite.

## Migrating the old pickle databases

The legacy `pkl/{default,options,preambles,users}.pkl` files have already been converted
and installed into `resources/` (`options.json`, `preambles.json`, `users.json`).
To re-run the conversion after the pickle files change:

```
python InXeLaTeXbot-dotnet/tools/convert_pkl_to_json.py
```

The script writes `pkl/*.json` and refreshes the runtime JSON files in `resources/`.
The runtime databases and converted copies are git-ignored because they contain Telegram
user data; `setup.ps1` and the test bootstrap recreate empty `{}` files when needed.
