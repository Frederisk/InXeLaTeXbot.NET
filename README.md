# InXeLaTeXbot.NET

C# port of the Python `InXeLaTeXbot` project.

```plain
InXeLaTeXbot-dotnet/
  InXeLaTeXbot.slnx
  src/                     # console app (Telegram bot)
  test/                    # xUnit tests (ported from test/*.py)
  resources/               # static resources + XML user database and bot settings
  tools/                   # pwsh scripts (legacy JSON to XML conversion)
```

## Requirements

- .NET 10 SDK
- `xelatex` (TeX Live) on `PATH`; `lualatex` and `pdflatex` are optional alternatives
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

- `resources/settings.xml` - bot-wide defaults: `default_engine` (`xelatex`, `lualatex`
  or `pdflatex`; `xelatex` by default), `default_dpi`,
  `show_code_in_caption_by_default`, `max_preamble_length`,
  `inline_query_debounce_ms` and `max_concurrent_compilations`. These values are
  server-side only; users cannot change them through the bot.
- `resources/users.xml` - one `<user id="...">` element per Telegram user, containing the
  custom preamble, DPI, caption preference and engine override. Values that are absent
  fall back to `settings.xml`. Users can switch engines with
  `/setengine <xelatex|lualatex|pdflatex>` or reset the override with
  `/setengine default`.

## Request handling

- Inline queries are debounced per user (`inline_query_debounce_ms`, 400 ms by default)
  and only the newest query is compiled. A pending or running compilation for the same
  user is cancelled when a newer query arrives.
- Direct messages are queued per user and processed in order.
- At most `max_concurrent_compilations` TeX processes run at once; `0` means one per CPU
  core.

## Test

```sh
dotnet test InXeLaTeXbot.slnx --filter "Category!=Integration"
```

The tests tagged `Integration` require `xelatex` and Ghostscript, like the original
Python suite.

## Converting the legacy databases

The bot only reads `resources/users.xml`. To convert an existing JSON export that contains
`users.json`, `options.json` and `preambles.json`:

```sh
pwsh tools/convert_legacy_json_to_xml.ps1 -InputDirectory <path-to-json-directory>
```

The script merges the three files into `resources/users.xml` and leaves `engine` unset so
that `settings.xml` applies. The output contains Telegram user data and is git-ignored.
