# DiscordLLMChatBot Plugin Development Guide

[日本語](plugin_development.md) | English

This guide is for people who write plugins for DiscordLLMChatBot. For the steps on the user side (installing, enabling, and entering settings), see "5.9 Use plugins" in the [user guide](user_guide.en.md#59-use-plugins).

> The screen names and labels in this guide are those of the app's English display. The app starts in Japanese; to switch to English, change "言語" (Language) on "設定" (Settings) to "English".

## Contents

1. [How plugins work](#1-how-plugins-work)
2. [Your first plugin](#2-your-first-plugin)
3. [Manifest (plugin.json)](#3-manifest-pluginjson)
4. [Receiving settings](#4-receiving-settings)
5. [Tools](#5-tools)
6. [Slash commands](#6-slash-commands)
7. [Prompts (presets)](#7-prompts-presets)
8. [Starting, stopping, and unexpected exits](#8-starting-stopping-and-unexpected-exits)
9. [Sample plugins](#9-sample-plugins)
10. [Testing your plugin](#10-testing-your-plugin)
11. [Notes on publishing](#11-notes-on-publishing)
12. [Unsupported MCP features](#12-unsupported-mcp-features)

---

## 1. How plugins work

A plugin is an **MCP ([Model Context Protocol](https://modelcontextprotocol.io/)) server that communicates over standard input/output**. The app (DiscordLLMChatBot) acts as an MCP client: it starts the plugin as a separate process and communicates with it using JSON-RPC over standard input/output.

```
Discord ──▶ DiscordLLMChatBot ──▶ Ollama (LLM)
                │  ▲
   stdin/stdout │  │ MCP (JSON-RPC)
                ▼  │
           Plugin (separate process)
```

What a plugin exposes through MCP is used by the app as follows.

| Exposed through MCP | How the app uses it |
|---|---|
| Tools (`tools`) | Become tools that the LLM calls while generating a response ([5](#5-tools)). Those specified in the manifest also become slash commands ([6](#6-slash-commands)) |
| Prompts (`prompts`) | Those without arguments become read-only presets (system prompts) ([7](#7-prompts-presets)) |

- You can write plugins in any language that has an MCP SDK (Python, TypeScript/JavaScript, C#, Java, Kotlin, Go, Rust, etc.). Existing MCP servers (those that run over standard input/output) can also be used as they are by adding a manifest.
- Plugin processes run with the same Windows user permissions as the app. For this reason, the app starts only the plugins that the user has reviewed and enabled ([11](#11-notes-on-publishing)).
- Even if a plugin exits unexpectedly, the app keeps running (and restarts the plugin automatically. See [8](#8-starting-stopping-and-unexpected-exits)).

## 2. Your first plugin

A plugin is one folder inside the `plugins` folder. The minimum is a manifest `plugin.json` and the plugin itself.

```
DiscordLLMChatBot.exe
plugins\
  my.hello\
    plugin.json      ← manifest
    server.py        ← the plugin itself (MCP server)
```

Here is an example written in Python (the MCP SDK `mcp` 2.x).

```python
# server.py
from mcp.server import MCPServer

mcp = MCPServer("my.hello")


@mcp.tool()
def greet(name: str) -> str:
    """Takes a name and returns a greeting."""
    return f"Hello, {name}!"


if __name__ == "__main__":
    mcp.run()  # communicate over standard input/output
```

```jsonc
// plugin.json
{
  "id": "my.hello",
  "name": "Hello",
  "version": "1.0.0",
  "author": "Your name",
  "command": "python",
  "args": ["server.py"]
}
```

Steps to run it:

1. Install the SDK with `pip install mcp` (you can also create a virtual environment in the plugin's folder, as in [9.1](#91-dice-python)).
2. Put the folder in `plugins`, and press "Reload" → "Enable" on the app's "Plugins" page.
3. When you start the bot, the plugin starts. `my_hello__greet` appears on the "Tools & Commands" page; enable it (plugin tools are disabled by default).
4. If you use a model that supports tools (marked "Tools" on the Settings page), the LLM uses the tool for messages like "Say hello to Hanako".

## 3. Manifest (plugin.json)

### 3.1 Properties

| Property | Required | Type | Contents |
|---|---|---|---|
| `id` | ✓ | string | The plugin's identifier. 1–64 lowercase letters, digits, `.`, and `-`, starting and ending with a lowercase letter or digit (e.g. `example.weather`). Must be unique among plugins |
| `name` | ✓ | string | Display name (used on the screens and in preset names) |
| `version` | ✓ | string | Version |
| `author` | ✓ | string | Author |
| `description` | | string | Description (shown on the "Plugins" page) |
| `command` | ✓ | string | The command to start (e.g. `python`, `node`, `weather.exe`, `.venv\\Scripts\\python.exe`) |
| `args` | | array of strings | Arguments of the command (e.g. `["server.py"]`). No arguments if omitted |
| `settings` | | array | Settings that the user enters ([4](#4-receiving-settings)) |
| `slashCommands` | | array | Tools to turn into slash commands ([6](#6-slash-commands)) |

- The format is UTF-8 JSON (a BOM is allowed). You can write comments (`//`, `/* */`) and trailing commas.
- Properties not in the table are ignored. Property names are case-sensitive.
- `name`, `version`, `author`, and `command` must be at least one character after trimming leading and trailing whitespace.
- An `id` is also treated as a conflict if it matches another plugin's after replacing `.` and `-` with `_` (`a.b` and `a-b` cannot be used together). In case of a conflict, the plugin that comes later in folder-name order cannot be loaded.

### 3.2 Items of `settings`

| Property | Required | Contents |
|---|---|---|
| `key` | ✓ | Becomes the name of an environment variable. Only letters, digits, and `_`, starting with a letter or `_`. Must be unique within the plugin (compared case-insensitively) |
| `label` | ✓ | The name shown on the "Plugins" page |
| `type` | ✓ | One of `string`, `number`, `boolean`, `choice`, and `secret` |
| `default` | | Default value. A string for `string`, a number for `number`, a boolean for `boolean`, and one of `choices` for `choice`. Cannot be specified for `secret` |
| `description` | | Description (shown under the input box) |
| `choices` | Required only for `choice` | The choices (one or more distinct strings) |

### 3.3 Items of `slashCommands`

| Property | Required | Contents |
|---|---|---|
| `tool` | ✓ | The name of the tool the command runs (the name exposed through MCP) |
| `name` | ✓ | Command name. 1–32 lowercase letters, digits, `-`, and `_`. Must be unique within the plugin |
| `description` | ✓ | Description of the command (1–100 characters). Shown in Discord's command list |

### 3.4 How `command` is found

- The app looks for the command before starting the plugin. If it is not found, the plugin is not started, and the reason "The command "…" was not found" is recorded in the log.
  - A name with a path (e.g. `bin\\server.exe`, `.venv\\Scripts\\python.exe`) is looked up at that path. A relative path is relative to the plugin's folder.
  - A name without a path (e.g. `python`, `node`, `weather.exe`) is looked up in the plugin's folder, then in the `PATH` environment variable.
  - If the extension is omitted, the extensions in the `PATHEXT` environment variable (`.exe`, `.cmd`, etc.) are tried.
- The command is run through `cmd.exe /c` (a behavior of the MCP C# SDK). So `.cmd` and `.bat` files (such as `npx`) can also be started.
- If you use an executable in the plugin's folder, bundle it in the folder. Runtimes such as Python and Node.js must be installed separately by users (mention this in your description).

### 3.5 Changes that require review

If `version`, `command`, or `args` changes after the user enabled the plugin, the plugin becomes "Needs review" and does not start until the user reviews it again (this prevents it from being replaced with something else without the user's knowledge).

- When you update the plugin's files (such as `server.py`), bump the `version`. This tells users that the plugin was updated and that they need to review it again.
- Changing only `name`, `description`, `settings`, or `slashCommands` does not require review.

## 4. Receiving settings

The items defined in `settings` are entered by the user on the "Plugins" page and passed as **environment variables** when the plugin starts (the name is the `key`).

| Type | Input on the screen | Value of the environment variable |
|---|---|---|
| `string` | Text | The entered string |
| `number` | Text (checked to be a number) | A numeric string (`.` as the decimal point; e.g. `10`, `1.5`) |
| `boolean` | Toggle | `true` or `false` |
| `choice` | Choices | The string of the chosen choice |
| `secret` | Masked input (the saved value is not shown) | The decrypted value (saved encrypted with DPAPI in the setting file) |

- For items without a saved value, the default value (`default`) is passed. For items without a default value either, no environment variable is passed. **Decide in your plugin how to handle a missing environment variable** (for example, if a required API key is missing, return a failure such as "Please set the API key" when a tool is run).
- If a `secret` value cannot be decrypted (for example, the setting file was copied to another PC), that environment variable is not passed either.
- The environment variables are those of the app, with the setting values added (a setting value overrides a variable of the same name).
- Changes to the settings take effect when the plugin is restarted (values never change while it is running). Reading them once at startup is enough.
- Do not write secret values (such as API keys) to the log (standard error) or to tool results.

```python
import os

api_key = os.environ.get("WEATHER_API_KEY")  # None if not entered
max_dice = int(float(os.environ.get("MAX_DICE", "10")))
show_each = os.environ.get("SHOW_EACH", "true") == "true"
```

## 5. Tools

### 5.1 Name and description

- The tool name passed to the LLM is `<plugin id>__<tool name>` (`.` and `-` in the id are replaced with `_`. For example, the tool `roll_dice` of the id `example.dice` becomes `example_dice__roll_dice`). This name is also used for the permission settings on the "Tools & Commands" page and in the logs.
- Use letters, digits, `_`, and `-` in tool names (some LLMs cannot use other characters).
- **The description (`description`) is what the LLM uses to decide whether to use the tool.** Write concretely what the tool does and when to use it (e.g. "Rolls dice and returns the results and their total. Use it when asked to roll dice or when a random number is needed."). It is passed to the LLM as written, regardless of the app's display language.
- The argument types (`inputSchema`) are also passed to the LLM as they are. Add a description to each argument as well.

### 5.2 Results

- The contents of a result (`content`) are converted to text as follows before being passed to the LLM (multiple items are joined with line breaks).
  - Text: as it is
  - Embedded resources with text: their contents
  - Resource links: their URI
  - Images, audio, etc.: a phrase such as "(image omitted)" (they cannot be passed to the LLM)
- If the contents are empty and there is a structured result (`structuredContent`), its JSON on a single line is passed.
- **Results are truncated to 8000 characters.** Keep them short and limited to the necessary information so that the LLM can read them easily.
- If the tool fails, set `isError` of the result to `true` and write the reason in the text. The app treats it as a failure and passes the text to the LLM (the LLM continues its response taking the reason into account). For slash commands, the bot replies "Failed: text".
  - In the Python SDK, raising `ToolError` produces an `isError` result (the text is prefixed with `Error executing tool <name>: `).
  - In the C# SDK, return a `CallToolResult` with `IsError` set to `true`, or throw `McpException` (its message becomes the text). Throwing any other exception also results in a failure, but the text becomes a fixed English phrase (so as not to leak the details of the exception).

### 5.3 How tools are run

- **Each run is cut off after 30 seconds** (on timeout, an MCP cancellation notification is sent). Make sure long-running work finishes within 30 seconds.
- The same tool, or tools of the same plugin, may be called concurrently (for example, when messages arrive at the same time in different channels). If you read and write files or the like, use mutual exclusion.
- There is a limit on how many times the LLM can call tools in one response (5 by default; changeable on the Settings page).
- Plugin tools are not used until the user enables them on the "Tools & Commands" page. The user also decides the channels, roles, and DMs where they can be used. Tools have no way to know who called them or in which channel.
- Each run is recorded in the app's log (kind "Tool") with the tool name, arguments, success or failure, and duration.

## 6. Slash commands

Tools specified in `slashCommands` of the manifest are also registered as Discord slash commands. Without going through the LLM, the command runs the tool with the command's arguments and returns the result (as a message visible to everyone in the channel).

### 6.1 Conditions for becoming a command

Each property of the tool's argument types (`properties` of `inputSchema`) becomes an option of the command.

| JSON Schema | Command option |
|---|---|
| `"type": "string"` | String |
| `"type": "integer"` | Integer |
| `"type": "number"` | Number |
| `"type": "boolean"` | Boolean |
| A string, integer, or number with `enum` | Choices (the name and value are the enum values as strings) |

- An array of types that includes `null`, such as `["string", "null"]`, is treated as the single non-`null` type.
- The option's description is the property's `description` (truncated if longer than 100 characters), or the property's name if there is none.
- Properties in `required` become required options. Omitted options are not passed to the tool (decide default values on the tool side).

A tool that matches any of the following does not become a command (it can still be used as a tool by the LLM). The reason is recorded in the app's log when the plugin starts.

- It has a property of a type other than those in the table above (object, array, etc.), or a property without `type` (including types expressed only with `anyOf` or `oneOf`)
- A property name is not 1–32 lowercase letters, digits, `-`, and `_`
- It has 26 or more arguments, 26 or more choices, or a choice that is not 1–100 characters

> **SDK note**: In the Python SDK, writing an argument like `int | None = None` makes its type `anyOf`, so the tool cannot become a command. Express optional arguments with a default value, like `count: int = 1`. In the C# SDK, use an `int` with a default value instead of `int?`.

### 6.2 Name conflicts

If a command name conflicts with a built-in command (`/reset`, `/preset`, `/model`, `/tools`) or with a command of a plugin loaded earlier (in folder-name order), it is not registered (this is recorded in the app's log). Choose names that are unlikely to conflict with other plugins (`weather-now` rather than `weather`, for example).

### 6.3 How commands are run

- A command is registered only if the user enables it on the "Tools & Commands" page and chooses the servers to register to.
- When run, the bot first returns a "thinking" indicator (a deferred response), then runs the tool and replaces the indicator with the result. The timeout (30 seconds) and the truncation of the result (8000 characters; split into several messages if over 2000 characters) are the same as for LLM tools.
- If the result is empty, the bot replies "(The result was empty.)". Autocomplete (suggestions while typing) is not supported.

## 7. Prompts (presets)

Prompts without arguments become read-only presets (system prompts) in the app. Users can assign them to channels with `/preset` or on the "Presets" page.

- The preset's name is `<plugin name>: <prompt name>`, and its description is the prompt's description (up to 100 characters). Presets whose names are longer than 100 characters, or whose names conflict with other presets, are not added.
- The text is fetched with `prompts/get` (without arguments) each time the plugin starts (up to 30 seconds each). The text of each message, joined with blank lines, becomes the preset's text (non-text contents are not used).
- Prompts with arguments do not become presets.

For presets that should make use of tools, describing how to use the tools in the text helps the LLM use them (e.g. "When deciding whether an action succeeds, roll dice with the tool roll_dice").

## 8. Starting, stopping, and unexpected exits

| Item | Contents |
|---|---|
| When it starts | When the bot starts (in parallel, without waiting for the bot to start). While the bot is running, when the user enables or disables a plugin, or presses "Restart plugins" |
| When it stops | When the bot stops (including when the bot stops due to an unrecoverable disconnection) |
| Working folder | The plugin's folder |
| Start deadline | From starting the process through MCP initialization (`initialize`) and fetching the lists of tools and prompts, within 30 seconds |
| Unexpected exit | The process exits without being told to stop (regardless of the exit code) |
| Restarting | After a start failure or an unexpected exit, the plugin is restarted after 2 seconds. Up to 3 times per bot start. If it still cannot start, it is unavailable until the bot is stopped |
| How it is stopped | The MCP connection is closed, and the app waits up to 5 seconds for the process to exit. If it does not, the process (including its child processes) is forcibly terminated |

- **Standard output is used for MCP communication.** Writing to standard output with `print`, `Console.WriteLine`, etc. breaks the communication. Write logs to standard error (each language's SDK can be configured to log to standard error; see [9](#9-sample-plugins)).
- As details of a start failure or an unexpected exit, the reason, the exit code, and **the last 10 lines of standard error** are recorded in the app's log. Writing messages that explain the cause to standard error makes it easier for users to investigate.
- The app reads standard error as UTF-8. If you output non-ASCII text, set the encoding of standard error to UTF-8 (in Python, `sys.stderr.reconfigure(encoding="utf-8")`; in C#, `Console.OutputEncoding = Encoding.UTF8`).
- The lists of tools and prompts are fetched only once, when the plugin starts. To change them, restart the plugin (list change notifications are not supported).
- If you save state (such as files), save it in a place your plugin decides, such as the plugin's folder. To avoid corruption even if the plugin is forcibly terminated at any time, write to a temporary file and then replace the original, for example.

## 9. Sample plugins

Sample plugins are in `samples/plugins/` of the repository. You can use them as templates for your own plugins. Their display names, descriptions, and messages are written in Japanese.

| Folder | Language / SDK | Contents |
|---|---|---|
| `example.dice` | Python (`MCPServer` of `mcp` 2.x) | Tools (with and without arguments, failure with `ToolError`), settings (`number`, `choice`, `boolean`), slash commands, a prompt |
| `example.notes` | C# (`ModelContextProtocol` 2.3.1) | Tools (saving to a file with mutual exclusion, failure with `IsError`), settings (`string`, `number`, `boolean`), slash commands, a prompt |

### 9.1 Dice (Python)

Adds the tools `roll_dice` (roll dice) and `flip_coin` (flip a coin), the commands `/dice` and `/coin`, and the preset "サイコロ: game_master" (a game master for tabletop RPGs). ("サイコロ" is the plugin's display name, meaning "Dice".)

How to install it (Python 3.10 or later is required):

1. Copy the `samples\plugins\example.dice` folder to the app's `plugins` folder.
2. In the copied folder, create a virtual environment and install the SDK.

   ```powershell
   cd plugins\example.dice
   python -m venv .venv
   .venv\Scripts\python.exe -m pip install -r requirements.txt
   ```

3. Enable it on the "Plugins" page. The manifest's `command` is the Python of the virtual environment in the plugin's folder (`.venv\Scripts\python.exe`).

Key points:

- The function's docstring becomes the tool's description, and the argument types and the descriptions in `Annotated[int, Field(description=...)]` become the `inputSchema`.
- Optional arguments are expressed with default values (so that the tools can become slash commands; see [6.1](#61-conditions-for-becoming-a-command)).
- The settings are read from environment variables at startup.

### 9.2 Notes (C#)

Adds the tools `add_note` (add), `list_notes` (list), and `delete_note` (delete), the commands `/note-add`, `/note-list`, and `/note-delete`, and the preset "メモ帳: secretary" (a secretary who manages notes). ("メモ帳" is the plugin's display name, meaning "Notes".) The notes are saved in `notes.json` in the plugin's folder.

How to install it (the .NET 8 SDK is required):

```powershell
dotnet publish samples\plugins\example.notes -c Release -o <app folder>\plugins\example.notes
```

`plugin.json` is also copied to the output folder, so you can enable it on the "Plugins" page as it is. The manifest's `command` is `ExampleNotes.exe` in the output folder.

Key points:

- Methods marked with `[McpServerTool]` in classes marked with `[McpServerToolType]` become tools. `[Description]` becomes the description of the tool and its arguments.
- Tool classes are created through DI, so they can receive settings and services in their constructors.
- All logs go to standard error with `LogToStandardErrorThreshold` (by default, they go to standard output and break the communication).
- Environment variables can also be read through the host configuration (`IConfiguration`).

## 10. Testing your plugin

1. **Test it on its own**: Start the plugin with an MCP client such as the [MCP Inspector](https://github.com/modelcontextprotocol/inspector), and check the lists of tools and prompts and the results of running them.
2. **Test it with the app**: Put the plugin in `plugins`, enable it on the "Plugins" page, and start the bot.
   - Check that the Log page records "Started the plugin "…" (n tools, n prompts)." If it failed to start, check the error details (the reason and the last 10 lines of standard error).
   - Enable the tools and commands on the "Tools & Commands" page, and try them on Discord. For tools that did not become commands, the reason is recorded in the log.
   - Each time a tool runs, the log records an entry of the kind "Tool" (arguments, success or failure, duration).
3. When you fix the plugin, you can apply the change right away with "Restart plugins" (while the bot is running). If you changed the `version`, "Review and enable" is required.

## 11. Notes on publishing

- Plugins run with the same Windows user permissions as the app and can access the user's files (including the app's setting file and the saved token). So that users can trust your plugin, describe what it does (the files it accesses and the external services it communicates with).
- Do not read or modify the app's setting file or logs.
- Receive secret values (such as API keys) with settings of type `secret`, and do not write them to logs or tool results.
- Describe the required runtimes (Python, Node.js, etc.) and how to install them.
- Bump the `version` when you update the plugin ([3.5](#35-changes-that-require-review)).

## 12. Unsupported MCP features

Of MCP, the app uses only tools (`tools/list`, `tools/call`) and prompts (`prompts/list`, `prompts/get`). The following features are not supported.

- Resources (`resources/*`)
- Client features such as sampling (calling the LLM from the plugin), roots, and elicitation (asking the user)
- List change notifications (`notifications/tools/list_changed`, `notifications/prompts/list_changed`)
- Prompts with arguments (they do not become presets)
- Remote MCP servers connected over HTTP (only those that communicate over standard input/output are supported)
