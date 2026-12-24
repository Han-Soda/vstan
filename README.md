# Vstan

A break timer for Windows that turns on TikTok or Reels by itself. The catch: you have to stand up to watch.

**[Download for Windows 11](https://github.com/Han-Soda/vstan/releases/latest)** · [Читать по-русски](README.ru.md)

![A break starts and a video feed turns on by itself next to the warm-up. The person sits down and everything stops, then gets up and it goes on](docs/en/break.gif)

After 35 minutes of work Vstan covers all your screens. On the left your own TikTok or Instagram Reels feed
starts playing, on the right there is a two-minute warm-up. You don't press anything: even the videos change
by themselves. The webcam checks that you are on your feet. Sit down, and both the countdown and the video
stop.

It is still doomscrolling, just standing up.

The name is Russian for "stand up" (*встань*). The app starts in English, and Russian is in the settings.

## What it does

- **TikTok and Reels turn on by themselves.** Choose one of them on the **Video** page and sign in once. After
  that your feed opens with every break, moves on to the next video without a click, gets quieter while the
  voice speaks and closes with the break. The services restrict automation, so read [the details](#video)
  before you sign in. If you leave the video off, the warm-up takes the whole screen.
- **Sitting down stops everything.** The seconds count only while the webcam sees you standing. When you sit
  down, the countdown stops at once and the video a few seconds later. A raised knee, arms up or a shallow
  bend don't stop them.
- **Warm-ups that keep changing.** Four to seven movements picked around a theme, such as "After a long
  sit" or "Mobile hips", from a library of 16 standing movements. The app remembers the last breaks and
  doesn't repeat them, spreads the load and leaves out what you excluded.
- **A voice.** It names the movement and tells you when to change sides. In exercises on a mat or with a
  chair it also counts the seconds and the reps, so you don't have to look at the screen.
- **A gentle 30-day plan for an ordinary stiff lower back.** A few times a week one break becomes a
  5–7 minute session on a mat and with a chair. The number of reps follows your diary.
- **No account, server or ads of its own.** One 10 MB file. The camera picture never leaves the computer.

![Eight of the movements, animated](docs/en/moves.gif)

## Download

Get `Vstan.exe` from the [latest release](https://github.com/Han-Soda/vstan/releases/latest) and run it.
There is nothing to install and no administrator rights are needed.

The browser may hold the file back, because few people have downloaded it so far. Confirm that you want to keep
it. The file is not signed, so Windows may show "Windows protected your PC". Choose **More info → Run anyway**,
or [build it yourself](#building). If Smart App Control is on, Windows 11 may block the file, and your own
build too, without offering a choice
([Microsoft explains it](https://support.microsoft.com/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions)).
The SHA-256 of the file is in the release notes.

You need 64-bit Windows 11 and a webcam. Windows 10 is not enough: its built-in Windows ML can't open the
pose model. The spoken cues use a Windows voice for the language of the app; without one there is a beep. The
video uses WebView2, which is part of Windows 11.

## Setting up

1. Press **Set up the camera**, then **Choose a camera**, and turn it on.
2. Sit as you do at work, with both shoulders in the picture, and press **Remember how I sit**.
3. Stand up and take a step or two back until your hips are visible too. Stand still for a few seconds.
   The app remembers the position and turns the camera off by itself.
4. Press **Save and turn on the timer**.
5. On the **Video** page choose **TikTok** or **Instagram Reels** and sign in. **Check the video** shows what
   it will look like.

The camera takes about twenty seconds, once. If you later move the camera, the chair or the laptop lid, press
**Set up again** on the **Camera** page. The **Movement test** there shows whether the camera can follow you
when your arms are up, a knee is raised or you step back.

In **Settings** you can change the work interval (25 to 60 minutes), the length of the break (2 or 3
minutes) and the language, and have Vstan start with Windows.

Closing the window hides the app in the tray and the timer goes on. **Exit the app** at the bottom left
quits it.

| Today | Settings |
|---|---|
| ![The Today page: the timer, the tasks of the day and the breaks](docs/en/home.png) | ![The settings: language, work interval, length of the break](docs/en/settings.png) |

## How a break works

- The timer counts only the time you are active at the computer. After two minutes without the keyboard or
  mouse it freezes, and a break waits until you are back. Locking the computer or putting it to sleep
  pauses it too.
- A Windows notification warns you 30 seconds ahead. The break opens on every monitor. **Esc** closes it
  at any moment; it just isn't counted, and the next one comes after a full work interval. No system keys
  are blocked. The screen stays on during a break. If nobody has been in the picture for a little over a
  minute, the camera turns off and Windows can switch off or lock the screen as usual.
- **Replace** swaps a movement for marching in place. **It hurts, stop** ends the break and leaves only
  gentle movements for the rest of the day.
- The camera can't check exercises on the floor and with a chair. It confirms that you stood up, then turns
  off, and the voice and a timer take over. After that the camera turns on again for the standing movements.
  The timed part is listed separately in the statistics. Outside the plan there is only one such exercise,
  cat–camel, and only on a day when you feel fine.
- After the break a small window sums it up and offers to exclude for good the movements you replaced. Any
  movement except marching can also be excluded on the **Exercises** page.

### The plan and the diary

The diary asks how your lower back felt when you woke up and how strong the pain was, from 0 to 10. If it is
still empty after a finished break, the small window asks too, up to three times a day. Without an answer the
warm-ups simply stay easier.

The plan starts on the day you first run the app. Its sessions come only on the days marked on the **30-day
plan** page and, after day 30, three times a week. A session comes after at least one ordinary break that day,
and only if the diary is filled in and you feel fine. You can put it off or do it in parts. If you don't need
the plan, choose **Settings → 30-day plan session → Manual only** and it will never appear by itself. The small
window still asks about your back.

## Video

Choose TikTok or Instagram Reels on the **Video** page and sign in on the site's own page. The app doesn't
see your password. TikTok shows no feed without a sign-in, Instagram shows a general one.

The browser runs only during a break and while you sign in or check the video. The videos change by
themselves: the app turns on TikTok's own auto scroll, or presses the site's **Next** button when a video
ends. It does nothing else in your name: no likes, follows or comments. The video gets quieter while the
voice speaks and pauses when you sit down. If you don't stand up at the start of a break, it pauses after
about 25 seconds. During exercises on a mat or with a chair the camera is off, so the video keeps playing.

Neither service has an official way to show a personal feed in another program, and their terms restrict
automation. Vstan changes the videos with a script, so a service may ask you for a confirmation or limit
your account. Whether to sign in with your own account is up to you. If a site changes or the internet is
down, the warm-up simply takes the whole screen. Vstan is not affiliated with TikTok, Instagram or Meta.

## Privacy

- The camera is on only during the setup, the tests and the breaks. Frames are processed in memory, never
  saved and never sent. The microphone is not used.
- Vstan has no server, no analytics and no update check. The only thing that goes online is the browser with
  the video. It is Microsoft WebView2, and it also contacts Microsoft: it checks addresses with Microsoft
  Defender SmartScreen and sends crash reports and diagnostic data, as described in the
  [Microsoft Privacy Statement](https://aka.ms/privacy).
- Everything is stored in `%LOCALAPPDATA%\VstanApp`:

| Name | What is inside |
|---|---|
| `state.dat` | The diary, the timer settings, the name and the ID of the chosen camera, and its calibration, which is a handful of numbers |
| `breaks.dat` | The history of the warm-ups, excluded movements, video and language settings, the address of a Reel you did not finish |
| `web` | The profile of the built-in browser: your sign-in, the history and the cache of the sites. **Video → Delete the sign-in data** removes it. Next to it is `WebView2Loader.dll`, a Microsoft library that starts the browser |

The two `.dat` files and their `.bak` copies are encrypted for your Windows account. To remove the app, turn
off **Start when I sign in to Windows**, exit it, then delete `Vstan.exe` and this folder.

## Health

Vstan reminds you to move. It is not a medical device: it doesn't diagnose, doesn't judge your technique and
doesn't promise to cure anything. The movements are mild, without jumps, twists or stretching by force. If
something hurts, stop. The page **When to get help** lists the signs that need a doctor or an emergency call.

Ask a doctor before starting the 30-day plan if you have a diagnosed back condition or osteoporosis, are
pregnant, or have had an injury or an operation recently.

The choice of exercises and the plan lean on the guidelines of
[NICE](https://www.nice.org.uk/guidance/ng59) and the
[WHO](https://www.who.int/publications/i/item/9789240081789), on the
[WalkBack trial](https://doi.org/10.1016/S0140-6736%2824%2900755-4) about walking and a
[trial of active breaks](https://www.sjweh.fi/show_abstract.php?abstract_id=3949) in office workers, and on
exercise guides from the [NHS](https://www.nhs.uk/conditions/back-pain/),
[NHS inform](https://www.nhsinform.scot/illnesses-and-conditions/muscle-bone-and-joints/neck-and-back-problems-and-conditions/exercises-for-back-pain/),
[Worcestershire Acute Hospitals](https://www.worcsacute.nhs.uk/leaflets/lower-back-pain-a-self-management-guide/),
[Mayo Clinic](https://www.mayoclinic.org/healthy-lifestyle/fitness/in-depth/core-strength/art-20546851) and
[ACE](https://www.acefitness.org/education-and-resources/professional/expert-articles/7077/low-back-exercises-stuart-mcgill-s-big-three/).
None of them has reviewed or endorsed this app.

## Known limits

- A break also opens during a call or a presentation, and whoever sees your screen then sees your video feed
  and the questions about your back. Pause the timer from the tray icon beforehand, or press Esc.
- The position is an estimate and is sometimes wrong. It works best in even light, with one person in the
  picture and the shoulders and hips visible.
- Reading or watching something for longer than two minutes without touching the computer counts as being away.

## Building

You need Windows, a [.NET SDK](https://dotnet.microsoft.com/download) 8 or newer for its C# compiler, and the
[Windows SDK](https://developer.microsoft.com/windows/downloads/windows-sdk/). In PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The result is `bin\Vstan.exe`. There is no project file and nothing is downloaded: the script passes everything
in `src` to the compiler and packs the pose model, the languages and the WebView2 library into the EXE. The same
commit and the same SDK versions give the same file, so you can compare your build with a release.

Only one copy can run at a time, and all copies share one data folder. Exit the Vstan you already use before you
start your build, otherwise only the old window comes to the front.

| Files (in `src` if no folder is given) | What they do |
|---|---|
| `App.cs`, `Data.cs`, `Diary.cs` | Start, tray, timer, storage, the calendar of the plan, settings and diary |
| `Movement.cs`, `Planner.cs`, `Session.cs` | The movements, the choice of a warm-up, the plan, the course of a session |
| `Break.cs`, `BreakGuide.cs`, `After.cs` | The full-screen break and the window after it |
| `Vision.cs`, `Setup.cs` | Camera, pose model, the rules of standing and sitting, calibration |
| `Coach.cs`, `CoachSide.cs` | The drawn figure |
| `Voice.cs` | The spoken cues |
| `Feed.cs`, `Video.cs`, `assets\feed.js` | The video column |
| `Today.cs`, `Moves.cs`, `Guide.cs` | The pages Today, 30-day plan, Exercises and Guide |
| `Ui.cs`, `Art.cs`, `assets\theme.xaml` | Controls, pictures and colours |
| `Lang.cs`, `assets\lang` | Languages |
| `Check.cs`, `*Checks.cs` | Checks, compiled only with `-QA` |

### Checks

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -QA
```

This makes `bin\Check.exe`. The checks use made-up data in a folder of their own, no camera and no sound, and
their windows stay outside of the desktop.

| Command | What it checks |
|---|---|
| `bin\Check.exe bin\qa` | The session engine, 480 days of warm-ups, the length of every spoken phrase, all screens in every language |
| `bin\Check.exe bin\qa film` | The drawn figure through the real pose model |
| `bin\Check.exe bin\qa doll` | Every standing movement by a 3-D figure in different rooms through the real pose model, three to ten minutes |
| `bin\Check.exe bin\qa smoke` | A window on every monitor, Esc, CPU and memory use while the app waits |
| `bin\Check.exe bin\qa feed mock <folder>` | The video column on a mock site, see below |

`bin\Check.exe` without arguments lists every mode.

For the mock site put a copy of `tests\feed\foryou.html` into a folder, with four-second clips that have sound:
`c1.mp4` to `c6.mp4` (720×1280) and `wide.mp4` (1280×720). This makes one of them:

```powershell
ffmpeg -f lavfi -i testsrc2=size=720x1280:rate=30 -f lavfi -i sine -t 4 -pix_fmt yuv420p c1.mp4
```

The sizes are compared in pixels, so this check needs a main display at 100% scaling.

### Adding a language

1. Copy `assets\lang\ru.json` to a file named with the two-letter code of your language, such as `de.json`.
2. Set `_name` to the name of the language. In every pair replace the Russian text on the right with a
   translation of the English text on the left. Keep the marks like `{0}`. The words after `|` in a key only
   explain it.
3. `powershell -ExecutionPolicy Bypass -File tests\lang.ps1` lists missing pairs, lost marks and broken JSON.
   It doesn't notice text that is still in Russian.
4. The languages are packed into the EXE, so build again with `-QA`. Then `bin\Check.exe bin\qa` draws every
   screen into `bin\qa\de`, where you can see if any text doesn't fit. If Windows has a voice for the language, the
   spoken phrases are measured first, and the check stops when one of them takes longer than the time it has.
   Shorten the phrases it names and run it again.

After an ordinary build the language appears in the settings by itself.

## Credits

- Pose model: [MoveNet SinglePose Lightning](https://huggingface.co/Xenova/movenet-singlepose-lightning) by
  Google, converted to ONNX by Xenova, [Apache License 2.0](assets/Apache-2.0.txt). `assets/pose.bin` is the
  original `model.onnx` packed with gzip, SHA-256 of the unpacked file
  `1ad4f8d6c2f776a9967db3993c9ca740bc350104f9d37c151dc183fc29a464ad`.
- [Microsoft WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50) 1.0.4402.50,
  [BSD-3-Clause](webview2/WebView2-LICENSE.txt).

## License

MIT, see [LICENSE](LICENSE).
