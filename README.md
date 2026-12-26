<p align="center"><img src="docs/logo.svg" width="120" alt="Snapdive logo"></p>

# Snapdive

**English** · [Português](README.pt-BR.md)

**An open-source alternative to OpenAI Skydive for Windows.** Talk or type, and it uses your PC for you: opens apps, clicks, writes, plays music, draws on the screen and explains by pointing.

**[Download for Windows](https://github.com/ant-codex/snapdive/releases/latest)** · [Website](https://snapdive.antcodex.pro/) · free, open source, beta

![Snapdive drawing a heart on the screen with the mouse arrow](docs/screen.png)

- **Just a pill at the top.** It opens already listening. Click it to type.
- **It draws like a person.** The mouse arrow traces each line, one at a time, and paints at the end. Ask for a change and it fixes only that drawing.
- **Answers where you are looking.** Messages show up next to the subject, stay clear of what matters and go away by themselves.
- **Long tasks.** It compares pages, keeps notes along the way and saves tables, texts and pictures in `Documents\Snapdive`.
- **It follows along.** Ask it to watch while you use the PC: it teaches step by step, corrects you, or counts your squats on camera.
- **Works with your files.** It finds, reads, edits, moves and organizes files without clicking through Explorer.
- **You see everything happen.** The arrow goes to the icon on the taskbar or in the Start menu and clicks it. To open a site, it goes to the browser and types the address. Nothing pops up out of nowhere.
- **Short commands are instant.** "Next tab", "go to the YouTube tab", "click Sign in", "volume up" and "scroll down" take a fraction of a second, with no model and no cost.
- **Answers appear as they are written.** While the model thinks, a purple arc spins around the arrow.
- **Learns routines.** After a task works, say "save this as the report routine". Then "run the report routine" repeats it without a model.
- **Live captions.** It captions and translates what the PC is playing or what the microphone hears.
- **You choose the brain.** ChatGPT, Claude, Antigravity or OpenRouter, with your own account or key.
- **Ten languages.** English, Portuguese, Spanish, French, German, Italian, Russian, Japanese, Korean and Chinese. It follows Windows, and you can switch in the menu.
- **It asks before anything serious.** Sending, buying, deleting and installing need your yes.

## Install

1. Download `Snapdive.exe` from the [latest release](https://github.com/ant-codex/snapdive/releases/latest).
2. Open it. There is nothing to install.
3. Click **"…"** on the pill and connect your account or key.

You need 64-bit Windows 10 or 11. The app is not signed, so Windows may say it does not recognize it. Each release lists the file's SHA-256, so you can check that your download is the same file. If you would rather not trust a ready-made file, build it yourself, below. To remove it, delete the file. Your settings and keys are in `%USERPROFILE%\.snapdive`.

**This is a beta.** It was built and tested on a single Windows 11 PC. If something breaks, [open an issue](https://github.com/ant-codex/snapdive/issues), without screenshots that show private data or keys.

### From the source code

With the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), download this repository, open PowerShell in its folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\instalar.ps1
```

It builds the app, installs it to `%LOCALAPPDATA%\Programs\Snapdive` and adds a Start menu shortcut. To uninstall, run the same command with `-Remover`.

## Connect

Open Snapdive and click **"…"** on the pill.

<img src="docs/menu.png" width="320" alt="Menu with connection, model, voice, personality and language">

| Connection | What you need | Voice | Who pays |
|---|---|---|---|
| ChatGPT | Sign in with your account, in the browser | no | Your plan's limit |
| Claude | The official [Claude Code](https://code.claude.com/docs/en/overview) program, signed in with your account | no | Your plan's limit |
| Antigravity | Google's official [Antigravity](https://antigravity.google) program, signed in with your account | no | Your plan's limit |
| Claude API | [Anthropic key](https://platform.claude.com/settings/keys) | no | API credits |
| OpenRouter | [OpenRouter key](https://openrouter.ai/settings/keys) | yes | OpenRouter credits |

Voice always uses the OpenRouter key, even when another model does the thinking. Without it, just type.

**Claude and Antigravity accounts:** Snapdive runs the official program already on your PC and never sees your password or login token. [Anthropic's rules](https://code.claude.com/docs/en/legal-and-compliance) tell developers to use API keys and do not allow other apps to route requests through a user's plan, and Google has not confirmed that it allows it. Either one may limit your account. For Claude, use the API key: here is [how to set it up](https://snapdive.antcodex.pro/skydive-with-claude/).

**Which is fastest:** measured in December 2026, Haiku on a Claude account and GPT-6 Luna on OpenRouter start acting in about 1 second. Luna on a ChatGPT account takes 1.6 to 2.7 seconds, and Antigravity about 3. The [speed test](https://snapdive.antcodex.pro/ai-computer-control-speed-test/) has the method, four models compared and the raw data.

## Use

| To | Do this |
|---|---|
| Show or hide | `Ctrl+Alt+Enter` (you can change it) |
| Type | Click the pill |
| Stop everything | Press `Esc` twice, or say "stop" |
| Take over | Move the mouse. It stops right away |
| Move the pill | Drag it |
| Close it | Say "you can rest", or close it on the taskbar |

Try: "play the Iron Man song", "open Notepad and write a shopping list", "show me where to change the wallpaper", "draw a heart on the screen", "compare the price with shipping in these stores and save a table", "teach me to solve this and watch me", "translate this video live".

## Full access

By default Snapdive has normal access. In **More options → Access** you can switch to **Total**: it shows a warning, then Windows asks for your permission. With it on, Snapdive runs as administrator, edits files without asking each time and can run commands. Paying, sending, installing, deleting for good and touching Windows folders still need your yes. Windows asks again each time Snapdive opens, and you can switch back at any time.

## Compared with OpenAI Skydive

| | Snapdive | OpenAI Skydive |
|---|---|---|
| Price | Free app. You use your plan's limit or pay for API use | Included in ChatGPT Pro and Business Premium |
| Code | Open, MIT | An OpenAI product. We found no published source code |
| Systems | Windows 10 and 11 | macOS 26 or later, Windows 10 version 2004 or later |
| Models | ChatGPT, Claude, Antigravity or OpenRouter | ChatGPT |
| Voice | Needs an OpenRouter key | Built in |
| Maturity | New beta, tested on one PC | A product with OpenAI's support |

Skydive is the better choice on a Mac, or for a spoken conversation with no setup. The [full comparison](https://snapdive.antcodex.pro/#compare) lists the sources, checked on December 26, 2026.

## Questions

**Can I use Skydive with Claude?** Not inside Skydive, which runs on ChatGPT. On Windows, Snapdive does a similar job with Claude through an Anthropic API key. Claude Desktop also has its own computer use. [Compare the two and set it up](https://snapdive.antcodex.pro/skydive-with-claude/).

**Is there a free alternative to OpenAI Skydive?** Snapdive is free and open source. The AI model is not: you use a plan you have or paid API credits. Saved routines and short commands use no model.

**Do I need ChatGPT Pro?** No. You can use the models your ChatGPT plan offers, a Claude API key, Antigravity or OpenRouter.

**Does it run on Mac or Linux?** No, only on 64-bit Windows 10 and 11.

## Privacy and cost

- To work, it sends an image of your screen to the service you picked. With voice on, microphone audio goes to OpenRouter. Nothing goes through a server of ours.
- While it follows along, it keeps sending images of your screen. While captions listen to the PC, the PC's sound goes to OpenRouter. Both stop when you ask.
- Password managers (1Password, Bitwarden, KeePass and others) are painted gray before the image leaves your PC, and it can't click or type in them. This covers the programs, not browser extensions or password pages.
- In **More options → Apps** you can limit it to a single app. Everything else is painted gray and off limits.
- Routines and notes stay on your PC, encrypted by your Windows account. You can delete them in **More options**.
- Keys stay in `%USERPROFILE%\.snapdive`, encrypted by your Windows account.
- There is a daily and a monthly spending limit under **More options**. Voice turns off by itself after 3 idle minutes.
- Claude API spending is worked out from the price list. Usage of ChatGPT and plan accounts is not shown.

## Known limits

- It only sees and clicks on the main monitor.
- It can only control programs running as administrator with full access on.
- Spoken replies use the voices installed in Windows. If there is none for your language, replies stay on the screen.
- Counting movements works best with the camera still and one person in view. Leaving and coming back mid-set can add one.
- A routine follows the buttons by name. If the screen changed too much, the model takes over from that step.
- Live captions need the OpenRouter key.
- It makes mistakes. Stay close when it matters.

## Work on the code

C# with WPF and no UI framework. The only dependency is WebView2, used for audio. The code and its comments are in Portuguese. Translations live in [`Idiomas`](Idiomas), one JSON file per language, with the Portuguese text as the key.

```powershell
dotnet build -c Release
```

To make the single file for download, in the `saida` folder:

```powershell
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o saida
```

Tests run against a local simulator of the services and cost nothing. They use the mouse and cover the screen for a few minutes:

```powershell
.\bin\Release\net10.0-windows\Snapdive.exe --autoteste-modelos result.txt --grupo linguas
```

Other groups: `risco`, `escritos`, `folego`, `acompanha`, `legenda`, `presenca`, `conexoes`, `texto`, `balao`, `abrir`, `avista`, `voz`, `escuta`, `trava`, `gasto`, `arquivos`, `acesso`, `contas`, `rapidos`, `rotinas`, `escondidos`, `contagem`.

## License

[MIT](LICENSE). Independent project, not affiliated with OpenAI, Anthropic, Google or OpenRouter.
