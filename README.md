> **Original Dotster by [Pavel Kavrus (@pavel_kavrus)](https://www.threads.com/@pavel_kavrus).** [Original project on GitHub](https://github.com/varenichpl-debug/dotster).

# Dotster — Volyant edition

A free, local task board for your AI agent. See its reported work, decisions waiting for you, completed tasks and when its updates go quiet.

This is an independent, noncommercial **Windows adaptation by Volyant**, based on the original project's Windows sources at [fb8fd933de2b0ecd43a12ecdf33b1d105ed3b565](https://github.com/varenichpl-debug/dotster/commit/fb8fd933de2b0ecd43a12ecdf33b1d105ed3b565). Pavel created the original application, concept and app icon. This edition adds an English interface, clearer onboarding, Volyant branding, automatic local avatar synchronization where the agent can provide its real profile image, a visible quiet flag and safer update behavior. It is not the upstream project or an official OpenAI application.

![Dotster by Volyant showing real task cards](docs/dotster-real-tasks.png)

*Live-state render from real task cards. Self-reported status, not independent activity tracking.*

## Install on Windows

1. Download the source ZIP or clone this repository. Extract the **entire** ZIP into an ordinary folder first; do not run files from inside the archive.
2. Close an older Dotster window if one is open. Double-click **Setup.cmd**. It compiles the source with the built-in .NET Framework 4.x C# compiler, runs its CLI self-test, and installs into your local user profile. Wait for PASS and Installation complete.
3. Dotster opens automatically. Later, open **Open Dotster.cmd** or the installed Dotster.exe. No admin access, downloads, browser extension, external service, or Dotster account is required.

The package is for Windows 10/11 with the required .NET Framework component. Do not disable antivirus, execution restrictions or organization security settings. If Setup fails, read its error and the build log it identifies; consult your administrator if the needed component or command is blocked.

## Connect ChatGPT Dot to this computer

**Opening Dotster, installing ChatGPT, or chatting from a PC does not grant ChatGPT permission to operate that PC.** A cloud browser or cloud workspace is not your local Windows computer.

In the supported ChatGPT desktop app, open the Dot's profile from the chat header → **Customize → Devices** (or **Devices** directly, if shown). Under **This computer**, choose **Connect**, or for a device marked No access, choose **⋯ → Allow access** and confirm. If the client offers a Connect computer card, you can use that instead. Your Dot should check its available computers and verify that the intended Windows computer is actually connected/authorized before running local commands.

See [Computers and apps in ChatGPT Dots](https://learn.chatgpt.com/docs/dots/computers-and-apps). Controls and local execution can differ by client, account, and permissions. If access is unavailable, the agent must say so; it cannot genuinely update your local board from its cloud computer.

4. In Dotster, click **Copy setup** and send those instructions to your agent in the chat. The agent should create a stable Connection test card, update it to complete, then verify the matching card locally. You should see it in Done.
5. Give your agent an actual task. The task cards appear as it reports them.

Ask ChatGPT for help using **[CHATGPT_GUIDE.md](CHATGPT_GUIDE.md)** if you get stuck or want an explanation of how this works. It describes the entire workflow and troubleshooting from the assistant's perspective.

## What the board shows

- **Working:** agents report task details and known progress.
- **Waiting / review:** tasks needing a decision, blocked or queued.
- **Quiet flag:** a running task turns red after 10 minutes without an update.
- **Done:** finished tasks move to the history strip.
- **Avatar:** the agent can synchronize its actual PNG through the local CLI; the open panel updates automatically. If retrieving the profile image or transferring it locally is unavailable, the agent must leave the existing avatar alone and say so.
- **Demo:** sample cards stay in memory and do not change the real task state.

**Dotster is self-reported.** It does not inspect chats, monitor processes or independently verify whether a task is running. Installation does not grant ChatGPT computer access. A compatible agent with permission to execute commands supplies the updates.

## Automatic agent avatar

After the connection test, the setup instructions ask the agent to obtain its actual current ChatGPT profile image, use an authorized route to transfer those exact PNG bytes to a temporary file on the intended PC, then run the CLI avatar command. Dotster validates the file, stores it locally and refreshes the open window. No manual download or image picker is needed **when the assistant has the profile image, local access and an approved transfer method**. The app itself does not connect to ChatGPT, scrape a profile, or use API keys. Repeat on request when a profile image changes; this is not continuous cloud polling.

If the actual profile image is unavailable, the assistant must not make up an image or use another profile's avatar. You can optionally use Ctrl+V or Avatar → Choose image yourself.

## Local commands

    $cli = "$env:LOCALAPPDATA\Programs\Dotster\DotsterCLI.exe"
    & $cli --cli help
    & $cli --cli task example "Example task" running --detail "Current step" --progress 20
    & $cli --cli task example "Example task" complete --detail "Done"
    & $cli --cli avatar "C:\path\to\temporary-avatar.png"

Ask for approval if a command is blocked. Do not copy chats, secrets, or private logs into the board.

## Privacy and updates

No network access, cloud registration, telemetry, account or API keys are implemented by this local app. Its ordinary files live under %LOCALAPPDATA%\Dotster; programs with access to that folder can read them. Don't publish private task screenshots or include state files and personal avatars in a repository.

Close the app before rerunning Setup.cmd. The installer checks the compiled CLI, backs up the previous executable pair, restores it if updating fails and does not reset existing task data. To uninstall, close Dotster and remove %LOCALAPPDATA%\Programs\Dotster; the data stays separate in %LOCALAPPDATA%\Dotster. Remove that folder only if you explicitly intend to discard tasks and your avatar.

## Testing and use terms

The Windows candidate was compiled, installed and checked in a real Windows environment using the native .NET Framework compiler, CLI self-tests and actual interface inspection. In that authorized Dot setup, the real profile PNG transferred to the local PC with matching bytes; CLI sync, real display and native file-watcher refresh were also verified. This is beta software and does not guarantee local access, profile retrieval or transfer capability for every ChatGPT client or account.

The original author's Windows instructions permit free use, modification of one's copy and free sharing, and ask that modified builds be tested on Windows before distribution. This adaptation is prepared for free, noncommercial distribution and retains upstream attribution. See [NOTICE.md](NOTICE.md) for the original wording and reference. No new standard open-source license is asserted over upstream material.

