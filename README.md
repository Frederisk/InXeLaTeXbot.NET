# InXeLaTeXbot.NET

C# port of the Python `InXeLaTeXbot` Telegram bot. It renders TeX expressions to PNG and
PDF with XeLaTeX, LuaLaTeX or pdfLaTeX, and supports both inline queries and direct
messages.

## Features

- Inline queries and direct messages, with a PNG preview and a cropped PDF
- Per-user custom preambles, validated with the selected engine
- Per-user engine, DPI and caption preferences
- Inline requests are debounced; a newer edit cancels older pending or running compiles
- Bounded concurrency so a small VPS is not overloaded by TeX processes
- XML storage for user data and settings with atomic writes
- Telegram rate-limit handling (HTTP 429 and transient 5xx responses)

## Project layout

```plain
InXeLaTeXbot.slnx
src/                     # console app (Telegram bot)
  Configuration/         # startup settings and runtime bootstrap
  Data/                  # user data storage and option managers
  Infrastructure/        # logging, process execution, queues, XML helpers
  Resources/             # localized string resources
  Telegram/              # bot host, update handling and Telegram replies
  TeX/                   # TeX engines, conversion and preamble validation
tests/                   # xUnit tests (mirrors the src folders)
resources/               # static resources, settings.xml, users.xml
tools/                   # pwsh scripts (legacy JSON to XML conversion)
```

## Requirements

- .NET 10 SDK
- `xelatex` (TeX Live) on `PATH`; `lualatex` and `pdflatex` are optional alternatives
- `gs` (Ghostscript) on `PATH`

Users can only select an engine that is installed on the host. A custom preamble must
also be compatible with the selected engine.

## Run

Set the environment variables and start the bot from the repository root:

```sh
$env:BOT_TOKEN = "123456:ABC-DEF..."
$env:GROUP_ID = "-1001234567890"
dotnet run --project src/InXeLaTeXbot.csproj --configuration Release
```

- `BOT_TOKEN` - Telegram bot token.
- `GROUP_ID` - chat id used as the "devnull" chat for inline query images. The bot uploads
  generated images there to obtain a `file_id`; the bot must be able to send photos to
  that chat.

All resource paths (`resources/...`, `build/`, `log/`) are relative to the working
directory, so the bot must be started from the repository root.

No manual setup step is required. On startup the bot creates `resources/`, `build/` and
`log/` when they are missing, writes `resources/settings.xml` when it does not exist, and
fails with a clear message when `BOT_TOKEN`/`GROUP_ID` are missing or when the static
resource files are not present.

## Configuration

`resources/settings.xml` contains server-side defaults. Users cannot modify these values
through the bot.

| Element | Default | Meaning |
| --- | --- | --- |
| `default_engine` | `xelatex` | `xelatex`, `lualatex` or `pdflatex` |
| `default_dpi` | `300` | Raster resolution for generated PNG files |
| `show_code_in_caption_by_default` | `false` | Include the raw expression as the image caption |
| `max_preamble_length` | `4000` | Maximum accepted custom preamble length |
| `inline_query_debounce_ms` | `400` | Quiet period before the newest inline query is rendered |
| `max_concurrent_compilations` | `0` | Concurrent render work; `0` means one per CPU core |

## User data

`resources/users.xml` stores one element per Telegram user:

```xml
<users>
  <user id="123456789">
    <preamble>\documentclass{article}</preamble>
    <dpi>600</dpi>
    <show_code_in_caption>true</show_code_in_caption>
    <engine>lualatex</engine>
  </user>
</users>
```

Values that are absent fall back to `settings.xml`. Writes go through a temporary file
and an atomic move; an unreadable file is backed up as `users.xml.corrupt-<timestamp>`.

## Commands

- `/start` - greeting and a sample image
- `/help` - list the available commands
- `/abort` - cancel an ongoing preamble registration
- `/setcustompreamble` - register a custom preamble
- `/getmypreamble` - show the current preamble
- `/getdefaultpreamble` - show the default preamble
- `/setcodeincaptionon` / `/setcodeincaptionoff` - include or omit the expression caption
- `/setdpi <100-1000>` - set the PNG resolution
- `/setengine <xelatex|lualatex|pdflatex>` - select the TeX engine
- `/setengine default` - clear the per-user engine override

Commands may be sent as `/command` or `/command@BotName`; commands addressed to another
bot are ignored. Unknown slash commands are not rendered as expressions.

## Request handling

- Inline queries are debounced per user (`inline_query_debounce_ms`, 400 ms by default)
  and only the newest query is compiled. A pending or running compilation for the same
  user is cancelled when a newer query arrives.
- Direct messages are queued per user and processed in order.
- At most `max_concurrent_compilations` render tasks run at once; `0` means one per CPU
  core.

## Architecture

- `TeXBot` - polling, lifecycle, update routing and inline query entry point
- `MessageCommandHandler` - slash commands, text routing and pending preamble state
- `BroadcastService` - administrative broadcasts
- `InlineQueryResponseDispatcher` / `MessageQueryResponseDispatcher` - Telegram replies
- `UserRequestQueue` - per-user serialization with latest-only inline behavior
- `TeXConverter`, `PreambleManager`, `TeXEngine` - rendering and validation
- `UserDataStore`, `SettingsProvider`, `XmlFile` - persistent state
- `TelegramRetry`, `LoggingServer` - retries and logging

## Logs

Logs are written to `log/inlatexbot.log` and rotated daily. The logging queue is bounded;
under extreme load messages may be dropped rather than blocking request processing.

## Test

```sh
dotnet test InXeLaTeXbot.slnx --filter "Category!=Integration"
```

Tests tagged `Integration` call the real TeX engines and Ghostscript. A test is skipped when a
required command is not on `PATH`, and it uses the small fixtures under `resources/test/`, so a
fresh checkout does not need version-specific output files to pass.

## Converting legacy JSON databases

The bot only reads `resources/users.xml`. To convert an existing JSON export that contains
`users.json`, `options.json` and `preambles.json`:

```sh
pwsh tools/convert_legacy_json_to_xml.ps1 -InputDirectory <path-to-json-directory>
```

The script merges the three files into `resources/users.xml` and leaves `engine` unset so
that `settings.xml` applies. The output contains Telegram user data and is git-ignored.
Use `-OutputPath` to write the result somewhere else.

