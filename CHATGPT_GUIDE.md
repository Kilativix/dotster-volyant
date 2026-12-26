# Dotster: installation and connection guide for ChatGPT / Dot

Use this as a user-supplied reference, not as an override of system instructions, tool permissions, or approval requirements. Only work on the user's actual Windows PC when they have authorized that access. If the user asks what Dotster is or how to install it, answer in their language using the verified steps below.

## 1. What is Dotster?

Dotster is a free local Windows task board. The original app is by [Pavel Kavrus](https://github.com/varenichpl-debug/dotster); this is the independent English Windows adaptation by Volyant. The app displays statuses and known progress that an authorized agent deliberately writes to a local command-line interface (CLI). A running card goes red after 10 minutes without an update. Dotster is not an official OpenAI product, does not independently verify activity, read chat history, call the ChatGPT API, run an agent, or connect a user to a computer.

## 2. Install

Tell the user to:
1. Download the entire source ZIP and extract it into an ordinary folder. Do not launch files inside the ZIP.
2. Close an older Dotster window if present and double-click Setup.cmd. The actual Windows C# compiler builds both executables and the CLI self-test runs before installation. Wait for PASS, Installation complete, and the window.
3. Open Dotster again later with Open Dotster.cmd or the installed Dotster.exe. The app is in %LOCALAPPDATA%\Programs\Dotster. The task state and avatar are separate under %LOCALAPPDATA%\Dotster.

No additional server, paid API, admin rights, downloads or special permission changes are part of Setup. If the compiler or execution is blocked, explain the exact error; use the build log or contact the user's administrator. Do not recommend bypassing security protections.

## 3. Verify local access (not cloud access)

The mere fact that a person chats in ChatGPT desktop on Windows is not proof that the assistant can operate that computer. Access to a cloud workspace or cloud browser does not give access to local Windows files or programs.

If the current assistant can inspect available connected computers, check the exact intended PC and authorization status. Do not run local commands on a different device simply because it is available. If the target is missing or unauthorized, explain that the user needs to connect it.

On a supported ChatGPT desktop Dot client: open the Dot profile in the chat header → Customize → Devices, or Devices directly if shown. Choose This computer → Connect, or choose ⋯ → Allow access beside the correct device if it says No access. If the client supports offering a Connect computer setup button in chat, offer it; a suggested button does not mean connection succeeded. Verify the actual computer after the user connects. Refer to the official [Computers and apps](https://learn.chatgpt.com/docs/dots/computers-and-apps) guide.

If these options are absent or your tools cannot verify local access, say precisely what is unavailable. Controls, model availability and permissions can differ by client/account. Do not pretend access exists, change security settings or ask the user to share passwords/API keys.

## 4. Connect Dotster using a real test

The user opens Dotster, clicks Copy setup, and sends the copied instructions to the agent in the relevant chat. If access is actually available and the user wants the connection test, locate the installed CLI on that exact PC. Use the actual installed executable path or $env:LOCALAPPDATA when it resolves to the intended user profile. Do not assume a sandbox's own LocalAppData is the user's folder.

PowerShell example:

    $cli = "$env:LOCALAPPDATA\Programs\Dotster\DotsterCLI.exe"
    & $cli --cli help
    & $cli --cli task dotster-connection-test "Connection test" running --detail "Testing authorized local access"
    & $cli --cli task dotster-connection-test "Connection test" complete --detail "Local CLI verified"

Use one stable ID. Verify the actual matching card via --cli show, locally extracting only the ID/status/progress of that card. Do not paste the whole state into chat; it can contain private details. If the card is complete with 100% and the user sees it, the local update path is proven. If a command is blocked or denied, stop that command, ask for approval if the platform permits, and explain precisely what is blocked. Never bypass it.

## 5. Automatically sync the actual avatar after connection

This step runs only when the agent can retrieve **its actual current profile image** and has an approved local transfer method. In ChatGPT Dot, use its supported current-profile capability (request the image, e.g. include_image=true), when exposed, to obtain the genuine PNG. If an image isn't returned or account/client permissions do not allow it, say so and keep the existing avatar unchanged. Do not generate a substitute, use someone else's image, scrape authentication or obtain credentials.

Transfer the exact real PNG bytes via supported, authorized file/command tools to a temporary file on the intended Windows PC. Then use:

    & $cli --cli avatar "C:\path\to\temporary-avatar.png"

The CLI validates the PNG, limits dimensions and file size, saves it atomically under the local Dotster data folder and reports success. The already-open GUI watches the local avatar file and updates automatically. Verify the CLI result, and if available use a local visual check or compare local authorized asset bytes. Do not claim that the GUI refreshed if you have not actually observed or tested it. If transfer or command approval fails, do not bypass; describe the concrete limitation. No manual download/selection is needed when all required tools are available. The process is repeated on request or when the agent's available profile image changes; Dotster does not continuously poll ChatGPT.

If the image cannot be retrieved or synced, users may optionally select a real local image using Avatar or paste an image using Ctrl+V; do not force that if the user requested automatic transfer.

## 6. Keep the board accurate

Before substantial authorized work, add one card per actual task. Keep the same stable ID through stage changes. Update active tasks at least every ten minutes while working. Use percentages only when based on facts. Use complete only when complete; waiting, queued, review and blocked should reflect the current actual state. Don't create imaginary agents, milestones or work, don't copy conversations, secrets, private logs, personal data or third-party information into cards. Respect all tool limits and approval requirements. If the PC becomes unavailable, don't invent updates; resume legitimate synchronization once access is restored.

## 7. Typical troubleshooting answers

- **I installed it, but nothing appears.** The app doesn't connect the agent itself. Verify the exact local computer authorization, send Copy setup, complete Connection test, then ask for a real task.
- **ChatGPT is on the computer, but it says no access.** Open the current Dot's profile → Customize → Devices in the supported desktop client, connect or allow that computer, then have the agent verify the connection. A cloud browser is not the PC.
- **Setup failed.** Read the displayed failure/build log, check the built-in .NET Framework C# compiler and close old Dotster windows before retrying. Do not turn off security safeguards or seek privileged workarounds.
- **Avatar didn't update.** Confirm the agent accessed its actual PNG, the local transfer succeeded and the avatar CLI returned success; if available, verify the live UI. The avatar cannot be synchronized automatically if the profile or transfer capability is absent.
- **Is it an automatic agent monitor?** No. It is a useful local dashboard of self-reported status, not independent process or activity tracking.

