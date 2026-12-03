# InXeLaTeXbot.NET

C# port of the Python `InXeLaTeXbot` project.

```plain
InXeLaTeXbot-dotnet/
  InXeLaTeXbot.slnx
  src/                     # console app (Telegram bot)
  test/                    # xUnit tests (ported from test/*.py)
  resources/               # static resources + XML user database and bot settings
  pkl/                     # converted JSON copies of the legacy pickle databases
  tools/                   # pwsh scripts (legacy JSON to XML conversion)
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
`log/` when they are missing, writes `resources/settings.xml` when it does not exist, and
fails with a clear message when `BOT_TOKEN`/`GROUP_ID` are missing or when the static
resource files are not present.

## Data files

- `resources/settings.xml` - bot-wide defaults: `default_engine` (`xelatex` by default),
  `default_dpi`, `show_code_in_caption_by_default` and `max_preamble_length`. These
  values are server-side only; users cannot change them through the bot.
- `resources/users.xml` - one `<user id="...">` element per Telegram user, containing the
  custom preamble, DPI, caption preference and engine override. Values that are absent
  fall back to `settings.xml`.

## Test

```sh
dotnet test InXeLaTeXbot.slnx --filter "Category!=Integration"
```

The tests tagged `Integration` require `xelatex` and Ghostscript, like the original
Python suite.

## Converting the legacy databases

The bot does not read the legacy JSON databases at runtime. To build the unified
`resources/users.xml` from the JSON files under `pkl/`:

```sh
pwsh tools/convert_pkl_to_xml.ps1
```

The script merges `pkl/users.json`, `pkl/options.json` and `pkl/preambles.json` into
`resources/users.xml` and leaves `engine` unset so that `settings.xml` applies. The
resulting file and the `pkl/*.json` inputs are git-ignored because they contain Telegram
user data.
