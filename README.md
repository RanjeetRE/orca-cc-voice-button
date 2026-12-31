# CC Voice Button

![CC Voice Button](images/banner.png)

**A button for Claude Code's `/voice` feature, in [Orca](https://onorca.dev)'s message box.**

It does not reinvent anything: Claude Code's own `/voice` does the listening and writing. Orca chats cannot run
`/voice`, so this plugin gives it a button there. Your words appear in the box while you talk. Hold to
talk and let go to send, or click and press Enter yourself.

*Not made, endorsed or supported by Anthropic or by Orca.*

![The mic in Orca's message box](images/in-orca.png)

## Use

| You do | What happens |
|---|---|
| Hold the mic, or **Space** in the message box, talk, let go | Sends your words, as you said them |
| Click the mic, talk, click again | The words stay in the box, tidied up by Claude |
| Press **Enter** while it listens | Sends your words, as you said them |
| Right-click the mic | Cancels and takes the words back |
| Switch to another window and keep talking | The words keep coming into Orca's message box |

## You need

- Windows 11 (Windows 10 should work, but has not been tried), and Orca 1.4.300 or newer
- [Claude Code](https://code.claude.com), signed in with a claude.ai account (`/voice` needs one)
- Speech in one of the [languages `/voice` supports](https://code.claude.com/docs/en/voice-dictation)

## Install

In Orca: **Settings → Plugins**, or `orca plugin install RanjeetRE/orca-cc-voice-button`.

The first time, a Claude Code window asks whether you trust an empty folder
(`%LOCALAPPDATA%\cc-voice-button\listener`). Answer it once; the window hides itself again.

## How it works

1. A hidden Claude Code runs next to Orca, with no tools and no MCP servers. It is your own, unchanged Claude Code
   with your own sign-in.
2. The mic starts its dictation. The plugin reads the words from that window and types them into Orca's message box.
   While you work in another window it sets the text of the box through Windows' accessibility interface instead, without
   touching your keyboard or clipboard.
3. A hook blocks every sentence inside the hidden Claude Code, so it never answers and uses none of your Claude messages.

Orca does not let plugins add buttons to the message box yet
([stablyai/orca#48817](https://github.com/stablyai/orca/pull/48817)), so the mic is a small window that sits in the first free spot of the button row. It lies on Orca's window only, so other
windows cover it. It stays put while Orca's buttons blink, leaves when they are gone for longer than a quarter of a second,
and fades a little while it is not sure or not ready.

## Privacy and trust

- **Your voice** goes to Anthropic for transcription, as with `/voice` in a terminal. Nothing goes anywhere else.
- **Your words are not kept on your PC.** The hidden Claude Code runs without session history, and
  `cc-voice-button.log` holds times and lengths only.
- **Keys:** it checks whether Space is held while Orca is in front, and catches Space and Enter only while it is
  listening and the keyboard is in the message box. It does not record keys.
- **Your screen:** while Orca is in front it looks at the pixels of one Orca button, the one next to the mic, to see
  whether that is still there. They stay in memory for a moment and are never saved or sent.
- **No ready-made program is shipped.** On first start the plugin builds `app/*.cs` on your PC with the C# compiler that is
  part of Windows. An antivirus may still ask about it, because it types text into another window.

## Limits

- Windows only.
- `/voice` itself stops after 10 minutes, or after 1 minute without words.
- If the message box holds a file, a mention or several lines, your words wait until you are back in the box. They wait in
  memory only, so closing Orca meanwhile loses them.
- It reads Claude Code's screen and finds Orca's message box by its shape, so an update of either can break it until this
  plugin is updated.
- Windows' accessibility features are switched on in Orca while it runs, which can cost a little speed.

## Remove

Remove the plugin in Orca, then delete `%LOCALAPPDATA%\cc-voice-button`.

## Changes

- **1.0.9** Hold the mic or Space, talk, and let go: the message is sent, without waiting for Enter. What you send by letting
  go or with Enter is what you said, not Claude's tidied version. Click on and off to look at the words first.
- **1.0.8** The button no longer shows for a moment over another window when you leave Orca, and no longer hangs in the air
  when you go to a chat or bot that is still loading.
- **1.0.7** Fixes a memory leak: the button kept a little memory with every look at Orca's window, which added up to
  hundreds of MB in a day. It now stays flat.
- **1.0.6** Words no longer disappear when you pause or talk for minutes. They keep coming while another window is in front,
  and the last ones are kept when you send the message while talking.

## Development

`build.cmd` compiles `dev.exe`. `test\run.cmd` checks the typing rules, the place of the mic and the memory on simulated message
boxes; nothing appears on screen.

---

Not made, endorsed or supported by Anthropic or by Orca. Claude and Claude Code are trademarks of Anthropic.
MIT licensed.
