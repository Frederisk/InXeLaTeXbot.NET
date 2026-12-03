# InXeLaTeXbot.NET

C# port of the Python `InXeLaTeXbot` project.

```plain
InXeLaTeXbot-dotnet/
  InXeLaTeXbot.slnx
  src/                     # console app (Telegram bot)
  test/                    # xUnit tests (ported from test/*.py)
  resources/               # copies of the Python resources + JSON data stores
  pkl/                     # converted JSON copies of the legacy pickle databases
  tools/                   # convert_pkl_to_json.py (pickle -> JSON)
```

## Requirements

- .NET 10 SDK
- `xelatex` (TeX Live) on `PATH`
- `gs` (Ghostscript) on `PATH`

## Run

Set the `BOT_TOKEN` and `GROUP_ID` environment variables, then run:

```sh
dotnet run --project src/InXeLaTeXbot.csproj --configuration Release
```

The bot must be started from the repository root because all resource paths
(`resources/...`, `build/`, `log/`) are relative to the working directory, exactly as in
the Python project.

No manual setup step is required. On startup the bot creates `resources/`, `build/` and
`log/` when they are missing, seeds empty `options.json`, `preambles.json` and
`users.json` databases, and fails with a clear message when `BOT_TOKEN`/`GROUP_ID` are
missing or when the static resource files are not present.

## Test

```sh
dotnet test InXeLaTeXbot.slnx --filter "Category!=Integration"
```

The tests tagged `Integration` require `xelatex` and Ghostscript, like the original
Python suite.

## Migrating the old pickle databases

The legacy `pkl/{default,options,preambles,users}.pkl` files have already been converted
and installed into `resources/` (`options.json`, `preambles.json`, `users.json`).
To re-run the conversion after the pickle files change:

```sh
python InXeLaTeXbot-dotnet/tools/convert_pkl_to_json.py
```

The script writes `pkl/*.json` and refreshes the runtime JSON files in `resources/`.
The runtime databases and converted copies are git-ignored because they contain Telegram
user data; the bot and the test bootstrap create empty `{}` files automatically when they
are missing.
