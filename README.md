<p align="center"><img src="docs/logo.svg" width="120" alt="Snapdive logo"></p>

# Snapdive

**English** · [Português](README.pt-BR.md)

Talk or type, and it uses your Windows PC for you: opens apps, clicks, writes, plays music, draws on the screen and explains by pointing.

![Snapdive drawing a heart on the screen with the mouse arrow](docs/screen.png)

- **Just a pill at the top.** It opens already listening. Click it to type.
- **It draws like a person.** The mouse arrow traces each line, one at a time, and paints at the end. Ask for a change and it fixes only that drawing.
- **Answers where you are looking.** Messages show up next to the subject, stay clear of what matters and go away by themselves.
- **Long tasks.** It compares pages, keeps notes along the way and saves tables, texts and pictures in `Documents\Snapdive`.
- **It follows along.** Ask it to watch while you use the PC: it teaches step by step and corrects you.
- **Live captions.** It captions and translates what the PC is playing or what the microphone hears.
- **You choose the brain.** ChatGPT, Claude, OpenRouter or NVIDIA Nemotron, with your own account or key.
- **Ten languages.** English, Portuguese, Spanish, French, German, Italian, Russian, Japanese, Korean and Chinese. It follows Windows, and you can switch in the menu.
- **It asks before anything serious.** Sending, buying, deleting and installing need your yes.

## Install

You need 64-bit Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Download this repository, open PowerShell in its folder and run:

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
| Claude | [Anthropic key](https://platform.claude.com/settings/keys) | no | API credits |
| OpenRouter | [OpenRouter key](https://openrouter.ai/settings/keys) | yes | OpenRouter credits |
| NVIDIA Nemotron | [NVIDIA key](https://build.nvidia.com/settings/api-keys) | no | Free to try |

Voice always uses the OpenRouter key, even when another model does the thinking. Without it, just type.

**Claude:** Anthropic doesn't let other apps use a Pro or Max plan login, so it is key only.

**NVIDIA:** free access logs what it receives, and that includes the image of your screen. Don't use it with anything private.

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

## Privacy and cost

- To work, it sends an image of your screen to the service you picked. With voice on, microphone audio goes to OpenRouter. Nothing goes through a server of ours.
- While it follows along, it keeps sending images of your screen. While captions listen to the PC, the PC's sound goes to OpenRouter. Both stop when you ask.
- Keys stay in `%USERPROFILE%\.snapdive`, encrypted by your Windows account.
- There is a daily and a monthly spending limit under **More options**. Voice turns off by itself after 3 idle minutes.
- Claude spending is worked out from the price list. ChatGPT and NVIDIA usage is not shown.

## Known limits

- It only sees and clicks on the main monitor.
- It can't control programs running as administrator.
- Spoken replies use the voices installed in Windows. If there is none for your language, replies stay on the screen.
- Counting movements on camera (such as squats) is experimental: in our test it counted 3 out of 4.
- Live captions need the OpenRouter key.
- It makes mistakes. Stay close when it matters.

## Work on the code

C# with WPF and no UI framework. The only dependency is WebView2, used for audio. The code and its comments are in Portuguese. Translations live in [`Idiomas`](Idiomas), one JSON file per language, with the Portuguese text as the key.

```powershell
dotnet build -c Release
```

Tests run against a local simulator of the four services and cost nothing. They use the mouse and cover the screen for a few minutes:

```powershell
.\bin\Release\net10.0-windows\Snapdive.exe --autoteste-modelos result.txt --grupo linguas
```

Other groups: `risco`, `escritos`, `folego`, `acompanha`, `legenda`, `presenca`, `conexoes`, `texto`, `balao`, `abrir`, `voz`, `escuta`, `trava`, `gasto`.

## License

[MIT](LICENSE). Independent project, not affiliated with OpenAI, Anthropic, OpenRouter or NVIDIA.
