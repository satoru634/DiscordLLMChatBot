# DiscordLLMChatBot User Guide

[日本語](user_guide.md) | English

DiscordLLMChatBot is a chatbot that talks on Discord using a locally hosted LLM ([Ollama](https://ollama.com/)). The bot runs as a Windows desktop app, and you configure, start, stop, and check the logs of the bot from the app's screens.

> The app starts in Japanese. To display it in English, open "設定" (Settings) at the bottom left of the app and change "言語" (Language) to "English". The screen names and labels in this guide are those of the English display.

## Contents

1. [What you can do](#1-what-you-can-do)
2. [Requirements](#2-requirements)
3. [Preparation](#3-preparation)
4. [Initial setup](#4-initial-setup)
5. [Usage](#5-usage)
6. [Settings](#6-settings)
7. [Logs](#7-logs)
8. [Troubleshooting](#8-troubleshooting)
9. [File locations](#9-file-locations)
10. [Limitations](#10-limitations)

---

## 1. What you can do

| Where | What you can do |
|---|---|
| Discord | Mention the bot in a server channel or send it a DM, and it replies with the LLM's response. With slash commands (`/reset`, `/preset`, `/model`, `/tools`), you can also clear the conversation history, switch the preset (system prompt) of a channel or the model, and check the available tools. |
| App | Start and stop the bot, choose the model, manage presets of system prompts (the bot's role and tone), choose the servers for slash commands and who can use commands and tools in which channels, manage plugins, and view the logs. |

- The bot remembers the recent exchanges per channel and per DM, so you can ask follow-up questions.
- Even when several people talk to the bot in the same channel, it distinguishes who said what.
- With a model that supports tools, the bot uses tools (such as getting the current date and time) when needed ([5.8](#58-responses-that-use-tools)).
- With MCP plugins, you can add tools, slash commands, and presets that the bot can use ([5.9](#59-use-plugins)).

## 2. Requirements

- Windows 10 / 11
- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (unless the app is built as self-contained)
- [Ollama](https://ollama.com/) (running on the same PC or on a PC in the same network)
- A Discord account and a Discord server to which you can add the bot (you need the permission to manage the server)
- (When using plugins) what the plugins require (Python, Node.js, etc. See [5.9](#59-use-plugins))

The response speed of the LLM depends heavily on the performance (especially the GPU) of the PC running Ollama and on the size of the model.

## 3. Preparation

### 3.1 Create a bot on Discord

1. Log in to the [Discord Developer Portal](https://discord.com/developers/applications) and create an application with "New Application".
2. Open "Bot" in the left menu.
3. Press "Reset Token" to issue the bot's token, and copy it.
   - **The token is like a password. Do not show it to others or paste it anywhere public.** If it leaks, issue a new one with "Reset Token" right away.
4. On the same "Bot" page, enable the **Message Content Intent** under "Privileged Gateway Intents" and save.
   - Without it, the bot cannot read the text of messages. Starting the bot from the app results in the error "A disallowed intent was specified."

### 3.2 Invite the bot to a server

1. In the Developer Portal, open "OAuth2" → "URL Generator" in the left menu.
2. Select **bot** under "Scopes".
3. Under "Bot Permissions", select the following three:
   - **View Channels**
   - **Send Messages**
   - **Read Message History**
4. Open the URL shown at the bottom in your browser, choose the server to add the bot to, and authorize it.

If you build the URL yourself, it looks like this (`<application ID>` is the Application ID shown in "General Information" in the Developer Portal):

```
https://discord.com/oauth2/authorize?client_id=<application ID>&scope=bot&permissions=68608
```

> To DM the bot, the user and the bot must share a server (a Discord rule).

> Slash commands ([5.5](#55-use-slash-commands)) work with the invitation above (with **bot** selected under Scopes). If registering commands fails with an error saying the bot is not allowed to register commands, invite the bot again with **applications.commands** also selected under Scopes.

### 3.3 Prepare Ollama

1. Install and start [Ollama](https://ollama.com/).
2. Pull the model you want to use (example):

   ```powershell
   ollama pull gemma3:12b
   ```

3. You can check the pulled models with the following command:

   ```powershell
   ollama list
   ```

If Ollama runs on another PC, configure Ollama on that PC to accept connections from other machines (for example, with the environment variable `OLLAMA_HOST=0.0.0.0`), and allow the port (11434 by default) in the firewall.

## 4. Initial setup

1. Launch the app (`DiscordLLMChatBot.exe`).
2. Open "Settings" at the bottom left. (To switch the display to English, change "Language" to "English" here.)
3. Under **Bot**, paste the token copied in 3.1 into "Discord bot token", and press "Save".
   - When the status becomes "Set", you are done. The saved token is not shown on the screen.
4. Under **Ollama**, check the "Ollama URL". If Ollama runs on the same PC, you can keep the default `http://localhost:11434`.
5. Choose the model to use from the "Model" list.
   - If the list is empty, press "Refresh". If it is still empty, see [8. Troubleshooting](#8-troubleshooting).
6. Change other settings as needed ([6. Settings](#6-settings)). The bot's role and tone (the system prompt) are changed on "Presets" in the left menu ([5.7](#57-manage-presets-system-prompts)).
7. Start the bot on "Home" and talk to it on Discord ([5.1](#51-start-and-stop-the-bot), [5.2](#52-talk-to-the-bot-on-discord)).

At this point, you can talk with the bot by mentions and DMs. Set up slash commands ([5.5](#55-use-slash-commands)) and plugins ([5.9](#59-use-plugins)) when you need them.

Settings are saved automatically when you change them (only the token is saved when you press "Save").

## 5. Usage

You can open the following pages from the left menu of the app.

| Page | What you can do |
|---|---|
| Home | Start and stop the bot, and check its status ([5.1](#51-start-and-stop-the-bot)) |
| Log | Check the records of the bot's activity ([7.1](#71-log-page)) |
| Presets | Manage system prompts (the bot's role and tone) and check their assignments to channels ([5.7](#57-manage-presets-system-prompts)) |
| Tools & Commands | Choose the servers for slash commands, and set who can use commands and tools in which channels ([5.5](#55-use-slash-commands), [5.6](#56-choose-who-can-use-commands-and-tools-and-where)) |
| Plugins | Enable plugins and enter their settings ([5.9](#59-use-plugins)) |
| Settings (bottom left) | Settings such as the token, Ollama, and the model ([6](#6-settings)) |

### 5.1 Start and stop the bot

1. Open "Home" in the left menu.
2. Press "Start". When the status changes from "Connecting" to "Running" and the bot's user name is shown, you can use the bot on Discord.
3. To stop it, press "Stop". If you stop the bot while it is generating a response, that response is not sent.

- If required settings (the token and the model) are missing, you cannot press "Start", and the missing settings are shown on the page.
- If the bot could not start, or an error occurred while connecting, the cause is shown on the page.
- If you enable "Start the bot automatically when the app starts" on the Settings page, the bot also starts when the app starts.
- Closing the app also stops the bot.

### 5.2 Talk to the bot on Discord

| Where | How to talk |
|---|---|
| Server channel | Mention the bot in your message (e.g. `@BotName Let's talk about today's weather`). The bot also responds to a reply to its message if the reply includes the mention. |
| DM | Send a message to the bot directly (no mention needed). |

- While the response is being generated, "typing…" is shown.
- In server channels, the bot responds as a reply to the original message.
- Long responses (over 2000 characters) are split into several messages.
- The bot does not respond to messages without a mention, messages from other bots, or messages that contain only a mention.
- Even if a response contains `@everyone` or the like, no notification is sent.
- The bot does not read images or attachments (it uses only the text).

### 5.3 Conversation history

- The bot remembers the recent exchanges per channel (and per DM) and responds based on them. You can change how many it remembers in the settings ([6. Settings](#6-settings)).
- The history is cleared when you exit the app. Stopping the bot does not clear it.
- Exchanges for which the response failed are not kept in the history.

### 5.4 Error responses

When the bot cannot generate a response, it replies with a short message like the following. The detailed cause is recorded in the app's log.

| Situation | The bot's reply (in English) |
|---|---|
| Cannot connect to Ollama | Could not connect to Ollama. |
| The response took too long (300 seconds) | Response generation timed out. |
| The model was not found, etc. | Failed to generate a response. |

The language of the error messages follows the app's display language ("Language" on the Settings page): Japanese or English.

### 5.5 Use slash commands

Type `/` in the message box on Discord to choose the bot's commands. The commands are registered only to the servers you choose in the app.

**To make them available**

1. Start the bot (make it "Running").
2. Open "Tools & Commands" in the left menu.
3. Under "Servers for slash commands", check the servers where you want to use the commands. The commands are registered to the server right away (the Log page records "Registered N slash command(s) to the server ...").
   - If the commands do not appear in the Discord app, reload Discord (Ctrl + R).
   - The commands are removed from servers you uncheck.

**Commands**

| Command | What it does | Who can use it by default |
|---|---|---|
| `/reset` | Clears the conversation history of the channel (in a thread, of that thread). The result is shown only to the person who ran it. | Everyone |
| `/preset` | Shows or switches the preset (system prompt) used in the channel (in a thread, in that thread). Without a name, it shows the current preset and the list of available presets (shown only to the person who ran it). With a name, it switches the preset of the channel, clears the conversation history, and announces it to everyone in the channel. Names are suggested as you type. | Everyone |
| `/model` | Without a name, it shows the current model and the list of available models (shown only to the person who ran it). With a name, it changes the model and announces the change to everyone in the channel. Names are suggested as you type. | Server administrators only |
| `/tools` | Shows the list and descriptions of the tools that the person who ran it can use in the channel (shown only to that person). If the current model does not support tools, it also says so. | Everyone |

- Changing the model with `/model` also changes the app's setting ("Model" on the Settings page), and the change applies to all channels and DMs.
- To run `/preset` or `/model` without a name, choose "(Show the current preset and the list)" or "(Show the current model and the list)" at the top of the suggestions for `name` and run it (on Discord, choosing a command opens the suggestions, and pressing Enter selects the first one).
- A preset switched with `/preset` is used only in that channel (DMs always use the default preset). A thread uses the preset of its parent channel unless the preset was switched in the thread itself. Choosing the default preset cancels the per-channel switch and returns to the default.
- If a message was being answered when `/reset` was run, that response is still sent, but it is not kept in the conversation history.
- When someone without permission runs a command, "You do not have permission to use this command." is shown (only to that person).
- Slash commands cannot be used in DMs (because they are registered as Discord server commands).
- Command descriptions are in the app's display language at the time of registration. Switching the display language registers them again.
- With plugins, you can also use the plugins' commands ([5.9](#59-use-plugins)). Plugin commands are not registered until you enable them.

### 5.6 Choose who can use commands and tools, and where

Under "Permissions" on the "Tools & Commands" page, you can set where and by whom each command and tool can be used. Choose one from the list on the left (commands, then tools; each with built-in ones first, then plugin ones), and its settings are shown on the right.

| Item | Description |
|---|---|
| Enabled | Disabled commands are removed from Discord (immediately, if the bot is running). The bot stops using disabled tools. |
| Channels | "All channels" or "Selected channels only". In a thread, the settings of the parent channel apply. |
| Roles | "Everyone", "Server administrators only", or "Members with any of the selected roles only". If you select roles, even server administrators cannot use it unless they have one of those roles. |
| Allow in DMs | For tools only. Whether the bot uses the tool in DM conversations (DMs have no roles, so "Roles" does not apply in DMs). |
| Reset to default | Discards your changes and returns to the default settings (the tables in [5.5](#55-use-slash-commands) and [5.8](#58-responses-that-use-tools); plugin ones are disabled). |

- Settings are saved when you change them, and apply from the next time the command or tool is used.
- A tool is passed to the bot only when the person and the channel meet the conditions. Otherwise, the bot does not even know that the tool exists.
- The lists of servers, channels, and roles are shown only while the bot is running. When the bot is not running, and for deleted channels and roles, items are shown as "Unknown (ID: number)". Unchecking them removes them from the settings.

### 5.7 Manage presets (system prompts)

Instructions for the bot such as its role and tone (system prompts) are managed by name as "presets". Open "Presets" in the left menu.

- **Default preset**: Used in all channels and DMs. At first, "標準" (or "Standard", depending on the display language when it was created) is the default. A system prompt set in an earlier version is carried over to it.
- **Per-channel preset**: Use `/preset` on Discord to switch only that channel to another preset ([5.5](#55-use-slash-commands)).

| Operation | Description |
|---|---|
| Add | Adds a "New preset". Enter a name, a description, and a system prompt. |
| Duplicate | Makes a copy of the selected preset. |
| Set as default | Makes the selected preset the default preset. The conversation history of the channels that use the default preset (channels not switched with `/preset`) and of DMs is cleared (if conversations under the previous preset remained, the bot would carry over that tone). |
| Delete | Deletes the selected preset (a confirmation is shown). The default preset cannot be deleted. Channels that used the preset return to the default preset, and their conversation history is cleared. |
| Insert default text | Sets the system prompt to the default text for the display language. |

- A name must be 50 characters or fewer and cannot be the same as another preset's name (case-insensitive). A description must be 100 characters or fewer. While an item is invalid, the reason is shown under the input box, and that item is not saved.
- Changes are saved as you type, and apply from the next message processed. If the system prompt is empty, the bot responds without instructions.
- Under "Channel assignments" at the bottom of the page, you can see the channels switched with `/preset`. Pressing "Unassign" returns that channel to the default preset and clears its conversation history.
- Presets provided by plugins are shown at the end of the list with a "Plugin" badge. You cannot change or delete them or set them as the default, but you can assign them to channels, or "Duplicate" them to edit as your own presets ([5.9](#59-use-plugins)).

### 5.8 Responses that use tools

When you use a model that supports tools, the bot uses tools before responding if it needs them to answer. For example, if you ask "What day of the week is it today?", it answers using the tool that gets the current date and time.

**Built-in tools**

| Tool | What it does | Default settings |
|---|---|---|
| `get_current_time` | Returns the current date and time (the local time of the PC running the bot) and the time zone. | Enabled. All channels, everyone, and also in DMs |

- At the end of a response that used tools, the names of the tools are shown in small text, like `-# Tools used: get_current_time` (you can turn this off with "Show the tools used in responses" on the Settings page).
- You can check whether a model supports tools in the "Model" list on the Settings page (models that support tools are marked "Tools"). With a model that does not support tools, the bot responds as before without using tools.
- The model decides when to use tools. It may answer without using a tool even when one is needed (in that case, the date and the like may be wrong).
- There is a limit to how many times tools can be used in one response ("Tool calls per response" on the Settings page). Running a tool times out after 30 seconds.
- You can check the tools you can use by running `/tools` on Discord ([5.5](#55-use-slash-commands)).
- Each time the bot runs a tool, it is recorded on the Log page as the kind "Tool" ([7.1](#71-log-page)). This is useful for checking, for example, that the bot did not use a tool when it should have.

### 5.9 Use plugins

With MCP (Model Context Protocol) plugins, you can add tools, slash commands, and presets that the bot can use. Plugins run in processes separate from the app.

> **Caution**: Plugins run with the same Windows user permissions as this app. They can read and write files, including the setting file and the saved token. **Enable only plugins you trust.**

To try them out, you can use the samples (dice and notes) in `samples/plugins` of the repository (see `samples/plugins/README.md` for how to install them). To write your own plugins, see the [plugin development guide](plugin_development.md) (in Japanese).

**Install a plugin**

1. Put the plugin's folder (`plugin.json` and its files) in the `plugins` folder in the same folder as the app (`DiscordLLMChatBot.exe`), one folder per plugin. You can open the `plugins` folder with "Open folder" on the "Plugins" page (it is created if it does not exist).
2. Install what the plugin needs (Python, Node.js, etc.) according to the plugin's instructions.
3. Press "Reload" on the "Plugins" page, and the plugin appears in the list. Plugins with errors in `plugin.json` are shown under "Plugins that could not be loaded" with the reason.

**Enable a plugin**

1. Choose the plugin from the list on the "Plugins" page, and check its name, author, and the command it runs.
2. Press "Enable", check the contents again in the confirmation dialog, and choose "Enable".
3. If the bot is running, the plugin starts right away (if the bot is stopped, it starts the next time you start the bot). The list shows its state (such as "Running").
4. **The plugin's tools and commands are all disabled right after you enable the plugin.** On the "Tools & Commands" page, enable the ones you use and set the channels and roles that can use them ([5.6](#56-choose-who-can-use-commands-and-tools-and-where)). A plugin's tools are shown with names like `<plugin id>__<tool name>` (e.g. `example_weather__get_weather`). The list shows those of plugins that have started at least once.

- If you update a plugin and its version, command, or arguments change, its status becomes "Needs review" and it no longer starts. Check its contents and press "Review and enable" (this prevents it from being replaced with something else without your knowledge).
- Pressing "Disable" stops the plugin. The settings you entered are kept.

**Enter settings**

If a plugin has settings (such as an API key), input boxes are shown under "Settings" on the "Plugins" page. You can enter them even before enabling the plugin.

- Values are saved as you enter them. If you clear a value (or press "Reset to default"), the default value is used.
- Secret values (such as API keys) are encrypted and saved when you press "Save". The saved value is not shown on the screen. Press "Delete" to remove it.
- Changes to the settings take effect the next time the plugins start. While the bot is running, press "Restart plugins" to apply them right away.

**Use the plugin's features**

- **Tools**: Enabled tools are used by the bot when needed, like the built-in tools ([5.8](#58-responses-that-use-tools)).
- **Slash commands**: When you enable a command provided by a plugin (e.g. `/weather`), it is registered to the servers for slash commands. When run, the result is returned as a message visible to everyone in the channel.
- **Presets**: Prompts provided by a plugin are shown as presets named "plugin name: prompt name" on the "Presets" page and in the choices of `/preset`. You cannot change or delete them, but you can "Duplicate" them to edit as your own presets.

If a plugin fails to start or exits unexpectedly, it is restarted automatically (up to 3 times). This is recorded on the Log page.

## 6. Settings

These are the items you can change on the Settings page.

| Item | Default | Description |
|---|---|---|
| Theme | Light | The app's appearance (Light / Dark). |
| Language | 日本語 (Japanese) | The app's display language (日本語 / English). The error messages returned by the bot and the text of the logs are also in this language. |
| Discord bot token | Not set | The bot's token. It is saved encrypted ([9. File locations](#9-file-locations)). |
| Start the bot automatically when the app starts | Off | When on, the bot also starts when the app starts. |
| Ollama URL | `http://localhost:11434` | Where to connect to Ollama. Enter a URL starting with `http://` or `https://`. It is not saved while it is invalid. |
| Model | Not selected | The model used for responses. Choose from the list of models in Ollama. Models that support tools are marked "Tools". If you choose a model that does not support tools, a note is shown under the list. |
| Conversation history size | 20 | The number of exchanges to remember (1–100). A message and a response each count as one (20 means 10 round trips). |
| Log retention days | 30 | Log files older than this are deleted when the app starts (1–365). |
| Tool calls per response | 5 | How many times the LLM can use tools in one response (1–20). When the limit is reached, the bot responds with the results so far. |
| Show the tools used in responses | On | When on, the names of the tools used are shown in small text at the end of responses that used tools. |

You can change all items even while the bot is running. Changes other than the token apply from the next response. A change of the token applies the next time you start the bot.

The system prompt is changed on the "Presets" page ([5.7](#57-manage-presets-system-prompts)), the permissions of commands and tools on the "Tools & Commands" page ([5.6](#56-choose-who-can-use-commands-and-tools-and-where)), and plugin settings on the "Plugins" page ([5.9](#59-use-plugins)).

## 7. Logs

### 7.1 Log page

Open "Log" in the left menu to see the records of the bot's activity.

- Choose a date to see that day's logs, newest first. While today's logs are shown, new logs are added automatically.
- Each kind can be told apart by its icon and color.

| Kind | Contents |
|---|---|
| Received | Messages the bot received to respond to (location, author, text). Slash commands (including plugin commands) are recorded like `/model name:gemma3:12b`. |
| Response | Responses the bot sent (model used, text) |
| Error | Failures to generate or send responses, login failures, plugin start failures and unexpected exits, etc. (with error details) |
| System | Starting, stopping, connecting, and disconnecting the bot, deleting old logs, registering slash commands, changing the model with `/model`, switching presets with `/preset`, starting and stopping plugins, etc. |
| Tool | Tools the bot ran (tool name, caller ("Called by LLM" / "Called by command"), location, author, arguments, success or failure, duration). Failed ones are shown with the icon in a warning color, along with the error details |

- Logs of the kind "Tool" keep the arguments passed to the tool (truncated to 500 characters if long). The results of tools are not recorded.

### 7.2 Notes on logs

**The logs keep the messages of Discord users as they are.** If you put the bot on a server that other people use, let them know that their messages are kept as logs.

Log files are deleted automatically when the app starts after the retention period you set. To delete them right away, delete the files from the `logs` folder described in [9. File locations](#9-file-locations).

## 8. Troubleshooting

| Symptom | Cause and solution |
|---|---|
| You cannot press "Start" | The token or the model is not set. Set the missing settings shown on the Home page on the Settings page. |
| "Discord authentication failed." is shown | The token is wrong. Issue a new token in the Developer Portal and save it again on the Settings page. |
| "The bot token format is invalid." is shown | Extra characters may have been included when pasting the token. Copy it again. |
| "A disallowed intent was specified." is shown | The Message Content Intent is not enabled in the Developer Portal (step 4 of [3.1](#31-create-a-bot-on-discord)). |
| "The saved token cannot be decrypted." is shown | This happens when the setting file was copied from another Windows user or another PC. Set the token again. |
| The bot is running but does not respond to mentions | Check in the server settings that the bot has permission to view and send messages in the channel ([3.2](#32-invite-the-bot-to-a-server)). If "Received" is not recorded on the Log page, the message is not reaching the bot. |
| The bot replies "Could not connect to Ollama." | Check that Ollama is running and that the Ollama URL on the Settings page is correct. |
| The model list is empty, or "Could not get the model list" is shown | The app cannot connect to Ollama, or no model has been pulled ([3.3](#33-prepare-ollama)). |
| The bot replies "Failed to generate a response." | The selected model may have been removed from Ollama. Check the error details on the Log page, and choose the model again on the Settings page. |
| Responses are slow or time out | The model may be too large for the PC. Try a smaller model. The first response may take time while the model loads. |
| Slash commands do not appear | On the "Tools & Commands" page, check that the server is checked and that the command is enabled. Commands are not registered unless the bot is running. Right after registration, reload Discord (Ctrl + R) to show them. Also check the Log page for registration errors. |
| "You do not have permission to use this command." is shown | Check the channels and roles that can use the command on the "Tools & Commands" page. By default, only server administrators can use `/model`. |
| The bot does not use tools (e.g. gets the date wrong) | On the Settings page, check that the model is marked "Tools". Models that do not support tools do not use tools. On the "Tools & Commands" page, also check that the tool is enabled and that it can be used in the channel and by the role (in DMs, "Allow in DMs"). You can check the tools available in a channel with `/tools`. Even models that support tools may decide not to use them. |
| A plugin is not shown in the list | Check that the plugin's folder (with `plugin.json` inside) is directly under the `plugins` folder, and press "Reload". If `plugin.json` has errors, the reason is shown under "Plugins that could not be loaded". |
| A plugin does not start (the log says "Could not start the plugin") | The error details in the log record the reason (such as the command not being found) and the plugin's output. Check that what the plugin needs (Python, Node.js, etc.) is installed and that you entered its settings. If its status is "Needs review", press "Review and enable". |
| A plugin's tools or commands are not used | Enable the tool or command on the "Tools & Commands" page (plugin ones are all disabled by default). If they are not shown in the list, start the bot so that the plugin starts once. |
| The status stays "Connecting" and never becomes "Running" | If the network is temporarily disconnected, the bot reconnects automatically. If it lasts long, stop the bot and start it again. |

## 9. File locations

The following files are created in the same folder as the app (`DiscordLLMChatBot.exe`).

| File | Contents |
|---|---|
| `DiscordLLMChatBot_setting.json` | The setting file (including presets and their assignments to channels, the servers for slash commands, the permissions of commands and tools, and plugin settings). The Discord token and secret plugin values are encrypted with Windows DPAPI and can be decrypted only by the same Windows user on the same PC. |
| `logs\yyyy-MM-dd.jsonl` | Logs per day (one JSON entry per line). |
| `plugins\` | The folder for plugins ([5.9](#59-use-plugins)). The enabled plugins and their settings are saved in the setting file (secret values are encrypted). |

If you move the app to another PC, copying the setting file does not carry over the token and the secret plugin values. Set them again on the new PC.

## 10. Limitations

- Responses are sent all at once (there is no feature that shows them gradually while they are generated).
- The conversation history is cleared when you exit the app.
- Images and attachments are not supported.
- For models that output their reasoning (qwen3, deepseek-r1, etc.), the reasoning part is not sent to Discord (only the final answer is sent).
- Slash commands cannot be used in DMs.
- The model decides whether to use tools, so it may not use them even when they are needed.
- Only plugins that run on the same PC (MCP servers that communicate over standard input/output) are supported. Remote MCP servers connected over HTTP are not supported.
- Plugin tools, commands, and presets are not shown in lists and choices until the plugin has started once after the app starts.
- Plugin commands do not show suggestions (autocomplete) while you type. Running tools and plugin commands times out after 30 seconds.
