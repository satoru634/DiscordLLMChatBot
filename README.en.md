# DiscordLLMChatBot

[日本語](README.md) | English

A Discord chatbot that talks using a locally hosted LLM ([Ollama](https://ollama.com/)). A Windows desktop app (WPF) hosts the bot, and you configure, start, stop, and check the logs of the bot from the app's screens.

```
Discord users ⇄ Discord ⇄ DiscordLLMChatBot (Windows app) ⇄ Ollama
```

## Features

- **Conversation**: Mention the bot in a server channel or send it a DM, and it replies with the LLM's response. The conversation context is kept per channel and per DM.
- **Slash commands**: `/reset` (clear the conversation history), `/preset` (switch the preset), `/model` (change the model), and `/tools` (list the available tools).
- **Presets**: Manage system prompts (the bot's role and tone) by name, and switch them per channel.
- **Tools**: With a model that supports tools, the bot uses tools (such as getting the current date and time) when needed. You can restrict who can use them and in which channels.
- **MCP plugins**: Add tools, slash commands, and presets with plugins based on the [MCP (Model Context Protocol)](https://modelcontextprotocol.io/).
- **GUI**: Start and stop the bot, edit the settings, and view the logs (Japanese / English, light / dark theme). The Discord token is stored encrypted with DPAPI.

## Requirements

- Windows 10 / 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (to build from source)
- [Ollama](https://ollama.com/) (running on the same PC or on a PC in the same network)
- A Discord bot (created in the [Discord Developer Portal](https://discord.com/developers/applications) with the **Message Content Intent** enabled)

## Getting started

### 1. Build and launch

```powershell
# Clone including the submodules (DiscordBotLib, OllamaLib, McpHostLib)
git clone --recurse-submodules https://github.com/satoru634/DiscordLLMChatBot.git
cd DiscordLLMChatBot

# Build and launch
dotnet build DiscordLLMChatBot.sln -c Release
.\DiscordLLMChatBot\bin\Release\net8.0-windows7.0\DiscordLLMChatBot.exe
```

> The submodule URLs use SSH (`git@github.com:...`). If you have not registered an SSH key with GitHub, run `git config --global url."https://github.com/".insteadOf git@github.com:` before cloning.

### 2. Pull a model with Ollama

```powershell
ollama pull gemma3:12b
```

To try responses that use tools, choose a model that supports tools (marked "Tools" in the model list on the settings screen).

### 3. Configure and start the bot

1. The app starts in Japanese. To switch to English, open "設定" (Settings) at the bottom left and change the language.
2. In "Settings", enter the Discord bot token and press "Save", then set the Ollama URL (`http://localhost:11434` by default) and the model.
3. Open "Home" in the left menu and press "Start". When the status becomes "Running", the bot is ready.
4. In Discord, mention the bot (e.g. `@BotName Hello`) or send it a DM.

For how to create the bot and invite it to a server, and how to use slash commands and plugins, see the [user guide](doc/user_guide.en.md).

## Documentation

The user guide and the plugin development guide are available in English. The other documents are currently available in Japanese only.

| Document | Contents |
|---|---|
| [User guide](doc/user_guide.en.md) | Preparation (creating and inviting the bot, Ollama), initial setup, usage, settings, logs, troubleshooting |
| [Plugin development guide](doc/plugin_development.en.md) | How to write MCP plugins (manifest, settings, tools, commands, prompts) |
| [Sample plugins](samples/plugins/README.md) | Python and C# samples and how to install them |
| [Manual test checklist](doc/manual_test_checklist.md) | Items for testing with real Discord and Ollama |

## Notes

- The logs (`logs/` in the folder of the executable) record the messages of Discord users as they are. If you put the bot on a server that other people use, let them know that the logs are kept.
- Plugins run with the same Windows user permissions as the app. Enable only plugins you trust.

## License

[MIT License](LICENSE)
