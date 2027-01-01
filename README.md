# SuperHotKey

A small Windows tray app for keyboard shortcuts, written from scratch to replace multiple separate programs/apps/scripts like AutoHotkey, f.lux, multi-monitor manager and many more that I was using to customize my pc. All shortcuts live in one text file, `keys.ini`.

**New here?** Read on to install it, then see the [user guide](USER_GUIDE.md). There's also a one-page [feature list](FEATURES.md).

## What it does

- **CapsLock becomes an extra key:** arrow keys under your fingers, and dozens of shortcuts that don't clash with your apps. Tapped on its own, it's Esc.
- **Windows:** snap them to halves, thirds and quarters (upright monitors too), save and restore whole [layouts](#window-layouts), and have an app [always open in the same place](#app-rules-where-an-app-opens).
- **Two monitors:** swap windows, jump the pointer across, dim the screen you're not using, and let the pointer cross [level between monitors](#monitors-brightness-warmth-wallpaper) of different sizes.
- **Brightness and warmth** for each monitor, with a day/night schedule, and a wallpaper slideshow.
- **Text:** change case, paste as plain text or with changes, search the selection, collect [quick notes](#quick-notes), and type [snippets](#snippets).
- **[Scenes](#scenes):** one shortcut for a whole set-up, such as Work, Evening or Film.
- **[Eye breaks](#eye-breaks)** every 20 minutes, and optional [daily stats](#daily-stats).
- **[Privacy](#privacy-what-is-recorded):** the sequence of the keys you press is never recorded, and all counting of keys is off by default. SuperHotKey doesn't connect to the internet.

No installer, and nothing extra to install: it's one small program, built with the compiler that comes with Windows.

## Getting started

**You need** Windows 11, or Windows 10 version 1903 or later (they include .NET Framework 4.8). It's developed and tested on Windows 11.

There's no ready-made download: you build the program yourself, which is one double-click.

1. On GitHub, choose **Code** > **Download ZIP**, and unpack it to a folder you can write to, such as `C:\Tools\SuperHotKey` (not *Program Files*: the settings are kept beside the program). Or clone it with git.
2. Double-click `build.bat` in that folder. It makes `SuperHotKey.exe` in a few seconds; a line with *warning* in it is normal. Windows may ask first whether to run a file from the internet: it's a short text file, so you can look inside it with Notepad.
3. Start `SuperHotKey.exe`. A blue **S** appears by the clock (perhaps behind the small **^** arrow).
4. Right-click the **S** and tick **Start with Windows** if you want it to start by itself.

**What changes at once.** Each can be changed in `keys.ini` (tray icon > *Open settings*; then *Reload settings*):

| Change | To undo it |
|---|---|
| CapsLock no longer locks capitals: held it's the **Caps** key, tapped it's Esc | `capslock = free` in `[settings]` (the CapsLock shortcuts stop working then) |
| `` ` `` works as the left mouse button; `` CapsLock+` `` types it | put a `;` before the four `mouse_key` and `type` lines for it |
| NumLock always stays on, ScrollLock always off | `numlock = free`, `scrolllock = free` |
| `Win+B` and `Win+T` open the browser and Windows Terminal | put a `;` before those lines |
| Every 20 minutes the screens go dark for 20 seconds | untick **Eye breaks** in the tray menu |

**Updating:** exit SuperHotKey from the tray icon and keep a copy of your `keys.ini`, as the download contains one too. Unpack the new version over the old one, put your `keys.ini` back, run `build.bat` and start SuperHotKey. Your layouts, notes and stats aren't part of the download, so they stay.

**Removing it:** untick **Start with Windows**, choose **Exit**, and delete the folder.

## The tray icon

- **Left-click** it for the list of every shortcut.
- **Right-click** it for: Show shortcuts, your reference lists (e.g. Fn keys Shortcuts), Pause, Keep awake, Start with Windows, Eye breaks, Take an eye break now, Displays, Wallpaper, Open settings, Reload settings, Exit.
- It turns **grey** while paused, and gets an **amber dot** while keep-awake is on.
- **Start with Windows** puts a `SuperHotKey.lnk` shortcut in your Startup folder, so SuperHotKey starts when you log on, with your normal rights. If you move the exe, untick and tick it again to update the shortcut.

## Shortcuts (as shipped)

| Shortcut | Does |
|---|---|
| Hold `` ` `` | Holds the left mouse button (double-tap = double-click) |
| Hold `` Shift+` `` | Holds the right mouse button |
| `` CapsLock+` `` / `` CapsLock+Shift+` `` | Types `` ` `` / `~` |
| `CapsLock+Z` | Turn all screens off while the PC stays awake and keeps working; a key or the mouse turns them on |
| `Win+Shift+F12` | Sleep |
| `Win+F5` / `Win+F6` | Volume down / up |
| `Alt+Q` | Types ₹ |
| `Win+ScrollLock` or `Win+NumLock` | Pause / resume everything else (Win+NumLock is for keyboards without a ScrollLock key) |
| `Ctrl+CapsLock` | Case menu for the selected text: UPPERCASE, lowercase, Title Case, Sentence case, Fix Linebreaks, Reverse |
| Tap `CapsLock` | Esc |
| `CapsLock+H/J/K/L` | ← ↓ ↑ → (hold Shift or Ctrl too to select or jump by word) |
| `CapsLock+V` | Paste as plain text |
| `CapsLock+G` | Google the selected text |
| `CapsLock+N` / `CapsLock+Shift+N` | Add the selected text to your notes, with the date and time / open the notes |
| `CapsLock+T` | Always on top: on/off for the active window |
| `CapsLock+M` | Move the active window to the next monitor (a snapped window keeps its position there) |
| `CapsLock+Shift+M` | Always open this app here: writes its [app rule](#app-rules-where-an-app-opens). Again within 10 seconds: undo |
| `CapsLock+1` / `2` | Snap the active window to the left / right half (upright monitor: top / bottom half) |
| `CapsLock+3` / `4` / `5` | Left / middle / right third (upright: top / middle / bottom) |
| `CapsLock+6` / `7` | Left / right two thirds (upright: top / bottom) |
| `CapsLock+8` / `9` | Centred at 60% / whole screen |
| `CapsLock+0` | Back to its size and place before snapping |
| `CapsLock+Shift+1` to `4` | Quarters: top left, top right, bottom left, bottom right (upright: four strips, top to bottom) |
| `CapsLock+Shift+F1` / `F2` / `F3` | Save where all open windows are, as layout 1, 2 or 3 |
| `CapsLock+F1` / `F2` / `F3` | Put the open windows back as saved in layout 1, 2 or 3. Again within 30 seconds: open the apps that are missing |
| `CapsLock+F5` / `F6` / `F7` / `F8` | Scenes: Work, Evening, Film, Back to normal (see [Scenes](#scenes)) |
| `CapsLock+A` | Keep awake: on/off |
| `CapsLock+A+H` / `+1` / `+2` | Keep awake for 30 min / 1 h / 2 h (hold CapsLock and A, then tap H, 1 or 2) |
| `CapsLock+Shift+V` | Paste the clipboard with any mix of changes: tick options (click, or press the underlined letter; the menu stays open), then **Paste** (P). Options: trimmed, one line, remove hard returns, remove blank lines; one case (UPPER, lower, Title, Sentence); bullet or numbered list. They're applied in that order, the top line previews the result, and your ticks are remembered |
| `CapsLock+C` | Copy the colour under the pointer (`#RRGGBB`) |
| `CapsLock+/` | Show Windows' own shortcuts |
| `CapsLock+U` | [Daily stats](#daily-stats): how far the pointer travelled, keys pressed, eye breaks taken (off as shipped) |
| `CapsLock+Shift+U` | How often each key was pressed (with `daily_stats = keys`) |
| `CapsLock+Tab` | Next window of the same app |
| `CapsLock+W` | Pick from the windows on the monitor under the pointer |
| `CapsLock+S` / `CapsLock+Shift+S` | Swap this window with the other monitor's front window / swap the two screens |
| `CapsLock+D` | Minimise everything on this monitor (again: bring it back) |
| `CapsLock+R` | Bring off-screen windows back |
| `CapsLock+Space` | Move the pointer to the other monitor |
| `CapsLock+X` | Keep the pointer on this monitor (again: free it) |
| `CapsLock+P` | Screenshot of the monitor under the pointer: copied, and saved to Pictures\Screenshots |
| `CapsLock+=` / `CapsLock+-` | Brightness up / down on the monitor under the pointer (`Shift` too: both monitors) |
| `CapsLock+B` | Brightness and warmth panel: sliders per monitor, "Save as day / night", and the day/night schedule |
| `CapsLock+O` | Put the monitor the pointer isn't on to sleep. If a monitor is asleep, Caps+O wakes it instead (wherever the pointer is); if it ignores the wake command, both screens go dark for ~3 s while Windows wakes it |
| `CapsLock+I` | Dim the monitor you're not using (follows the pointer), unless a game or video is full screen there; again to stop |
| `CapsLock+Shift+W` | New wallpaper on each monitor that has a wallpaper folder |
| `CapsLock+F` | Show the keyboard's Fn key shortcuts at the mouse pointer (also in the tray's right-click menu) |
| `Win+B` | Browser (Chrome as shipped): bring it to the front (press again for its next window), or start it. If it's already in front with one window, a message says so |
| `Win+T` | Windows Terminal, the same way |
| type `;date` | Replaced by today's date (`21-12-2026`) |

NumLock always stays on. CapsLock and ScrollLock always stay off. They still work in the shortcuts above.

`Win+B` and `Win+T` replace Windows' own uses of those keys (focus the system tray, cycle the taskbar). `Win+C` is free for a program of your choice; see the commented-out line in `keys.ini`.

## Changing shortcuts: no code needed

1. Right-click the tray icon, then choose **Open settings**. `keys.ini` opens in Notepad.
2. Add or change a line in `[keys]`:
   ```ini
   Win+N   = run   notepad.exe   ; Notepad
   ```
   The shortcut goes on the left of `=`, then an action and its arguments. Text after ` ;` is what the tray list shows.
3. Save, then right-click the tray icon and choose **Reload settings**. Any line SuperHotKey can't understand is reported with its line number; the other lines still work.

### Shortcut names

Modifiers: `Ctrl`, `Shift`, `Alt`, `Win`, and `Caps` (CapsLock held down). Join them with `+`: `Win+Shift+F12`, `Caps+H`.

Keys: `A`–`Z`, `0`–`9`, `F1`–`F24`, `` ` `` (or `Backtick`), `-` `=` `[` `]` `\` `;` `'` `,` `.` `/` (or `Minus`, `Equals`, `LBracket`, `RBracket`, `Backslash`, `Semicolon`, `Quote`, `Comma`, `Period`, `Slash`), `Esc`, `Enter`, `Tab`, `Space`, `Backspace`, `Delete`, `Insert`, `Home`, `End`, `PgUp`, `PgDn`, `Left`, `Right`, `Up`, `Down`, `CapsLock`, `NumLock`, `ScrollLock`, `PrintScreen`, `Pause`, `AppsKey`, `Numpad0`–`Numpad9`, `NumpadAdd`, `NumpadSub`, `NumpadMult`, `NumpadDiv`, `NumpadDot`, `Volume_Up`, `Volume_Down`, `Volume_Mute`, `Media_Play_Pause`, `Media_Next`, `Media_Prev`, `Media_Stop`, `Browser_Back`, `Browser_Forward`, `Browser_Refresh`, `Browser_Home`. For any other key, use its virtual-key code in hex: `vkE8`.

A shortcut without `Ctrl`, `Alt` or `Win` takes the key over completely. For example, `` ` `` no longer types; `` Ctrl+` `` still reaches your apps, because it isn't listed.

### Actions

| Action | Arguments | Example |
|---|---|---|
| `send` | a key or combination | `send Volume_Down`, `send Ctrl+Shift+Esc` |
| `remap` | a key; held as long as the shortcut is held, and Shift/Ctrl pass through | `remap Left` |
| `type` | text; `{date:FORMAT}`, `{enter}`, `{tab}` are replaced | `type ₹`, `type {date:dd MMM yyyy}` |
| `run` | a program, file, folder or URL (quote paths with spaces), then arguments | `run "C:\Tools\app.exe" --flag`, `run https://example.com` |
| `app` | process name, then the program to start | `app notepad "notepad.exe"` |
| `mouse_key` | `left` or `right` | `mouse_key left` |
| `case_menu` | none | |
| `paste_plain` | none | |
| `google` | optional URL with `{q}` for the text | `google https://www.bing.com/search?q={q}` |
| `note` | nothing (`Quick notes.txt` in Documents), a file name in Documents or a full path; with `open` in front, opens that file | `note`, `note Ideas`, `note open Ideas` |
| `sleep`, `screens_off`, `pause`, `reload`, `topmost`, `next_monitor`, `app_rule` | none | |
| `snap` | `half 1`–`2`, `third 1`–`3`, `two_thirds 1`–`2`, `quarter 1`–`4`, `centre`, `full`, `back`, or your own place as left, top, width and height in percent of the screen (`12.5` is fine). Counted from the left on a wide monitor, from the top on an upright one | `snap half 1`, `snap 10 0 80 100` |
| `layout` | the name of a layout to put back, `save` and a name to save one, or `open` and a name to also open the apps that are missing | `layout 1`, `layout save work`, `layout open work` |
| `scene` | the name of a `[scene: NAME]` section | `scene Work` |
| `stats` | nothing, or `keys` for the count of each key | `stats keys` |
| `show_list` | the name of a `[list: NAME]` section | `show_list Fn keys Shortcuts` |
| `keep_awake` | nothing (on/off), minutes, or `off` | `keep_awake 30` |
| `paste_menu`, `window_hopper`, `monitor_windows`, `rescue_windows`, `minimize_monitor`, `jump_pointer`, `lock_pointer` | none | |
| `color_picker` | optional `hex` (default) or `rgb` | `color_picker rgb` |
| `swap_windows` | nothing, or `all` | `swap_windows all` |
| `screenshot_monitor` | optional folder to save to | `screenshot_monitor "D:\Shots"` |
| `brightness` | `+` or `-` (by `brightness_step`), `+N`, `-N` or a percentage; then optionally `all` or `monitor N`. Or `auto`: back to the day/night schedule | `brightness +`, `brightness 50% all`, `brightness 40% monitor 2` |
| `dim_other` | nothing (on/off), `on` or `off` | `dim_other off` |
| `display_panel`, `monitor_power`, `next_wallpaper` | none | |
| `eye_break` | nothing (a break now), `toggle` (eye breaks on/off), `pause` (optionally with minutes) or `resume` | `eye_break pause 90` |

**Chords:** modifiers plus two keys held together, e.g. `Caps+A+H`: hold CapsLock and A, then press H. When A has chords, `Caps+A` on its own runs when you let go of A without pressing a second key. Press the first key (A) before the second; if H lands first, it does its own thing (here: Left arrow).

**App-only shortcuts:** put lines in a `[keys: PROCESS_NAME]` section (e.g. `[keys: notepad]`). They work only while that app is in front, and win over the same shortcut in `[keys]`.

**Always-on-top frame:** windows pinned with `topmost` get a coloured frame; set `topmost_border = #RRGGBB` or `off` in `[settings]`.

The process name for `app` is the program's file name without `.exe`, as Task Manager's Details tab shows it (e.g. `notepad`, `WindowsTerminal`).

`{date:FORMAT}` uses .NET date formats: `dd-MM-yyyy` → 21-12-2026, `dd MMM yyyy` → 21 Dec 2026, `HH:mm` → 09:05.

### Snippets

In `[snippets]`, each line is a trigger in quotes, then the text to type in its place:

```ini
";date"  = {date:dd-MM-yyyy}
";addr"  = 12 Example Road{enter}Example Town
```

The trigger fires as soon as its last character is typed (no space needed), so start triggers with a character you don't otherwise type that way, such as `;`. Snippets don't fire while Ctrl, Alt or Win is held. If you click somewhere else mid-trigger and then finish it, the wrong characters may be deleted; just type it again.

### Scenes

A `[scene: NAME]` section holds several actions, one per line, that run from top to bottom with one shortcut (`scene NAME`):

```ini
[keys]
Caps+F5 = scene Work

[scene: Work]
layout open 1            ; open what's missing and arrange the windows
dim_other off
brightness 60% monitor 1
brightness 40% monitor 2
```

- Use the forms that set something (`dim_other off`, `keep_awake 180`, `eye_break pause 180`), not the ones that switch it, so that running a scene twice does no harm.
- **Brightness set by a scene stays**, through the parts of the day/night schedule and `full_screen` too, until you change it yourself, another scene does, or `brightness auto` goes back to the schedule. Warmth goes on by the schedule.
- `eye_break pause` doesn't change `keys.ini`: breaks come back after the minutes given, with `eye_break resume`, by clicking *Eye breaks* in the tray menu, or after a restart.
- All actions work in a scene except `mouse_key`, `remap`, `reload` and `scene`. If one fails, the others still run, and the message at the end says what happened.

### Quick notes

`note` adds the selected text to the end of a text file, under the date and time. `note open` opens it in your usual program for text files.

- The file is `Quick notes.txt` in Documents; `note Ideas` uses `Ideas.txt` there, and a full path works too. So several shortcuts can fill several files.
- What's in the file already is never changed. The clipboard is left as it was, and the text doesn't go into the log.
- In a terminal, programs that handle the mouse themselves (such as Claude Code) copy text as you select it, and the terminal has no selection. `note` and `google` then use the text copied in that window in the last minute.
- If the notes are open in an editor while you add one, reload them there before you type and save, or the editor may save its older copy over the new note.

### Reference lists

A `[list: NAME]` section holds any list you want at hand, such as a keyboard's Fn keys. Bind it with `show_list NAME` and it pops up at the mouse pointer, laid out like the tray list; it also appears in the tray icon's right-click menu. Everything after `=` is shown as written (a ` ;` there is not a comment).

```ini
[list: Fn keys Shortcuts]
; a line without "=" starts a new group
Locks and special keys
Fn + I        = ScrollLock
Fn + Delete   = Insert
```

### Monitors: brightness, warmth, wallpaper

- **Brightness** uses DDC/CI, the monitor's own control channel (most monitors support it; it may need switching on in the monitor's own menu). Changes take about a tenth of a second per monitor.
- **Warmth:** SuperHotKey tints each monitor's colours (6500K = neutral, 3400K = warm evening light, 1900K = candle). **Quit other screen-tint apps** (and leave Windows' Night light off) while using it, or they'll undo each other.
- **Day/night schedule:** each monitor gets a `[display: Monitor N]` section with `day = 65% 6500K` and `night = 45% 3400K`; SuperHotKey fades between them (`fade_minutes`). Easiest: press Caps+B, set the sliders, click *Save as day* or *Save as night*, and tick the schedule *On* with your times. Or `schedule = sun LATITUDE LONGITUDE` in `[display]` to follow sunrise and sunset (worked out on the PC; no internet). A manual change (hotkey or slider) stays until the next part of the schedule (day, evening fade, night, morning fade).
- **Full-screen games and videos:** with `full_screen = 100%` in `[display]` (or Caps+B > *Full-screen games and videos*), a monitor showing something full screen has neutral colours and that brightness meanwhile; the other monitor goes on as always. It takes about two seconds to notice, and everything goes back afterwards. Brightness is only touched if SuperHotKey had set it. A brightness or warmth change made meanwhile lasts until full screen ends. `off` (the default) treats full screen like anything else.
- **Dimming the other monitor:** Caps+B > *Dim the other monitor* sets how much darker Caps+I makes it, from 0% (no change) to 100% (black) in steps of 5%. It comes on top of the monitor's own brightness, so it's always relative to what that is now. The other monitor shows the effect while you move the slider, and the value is kept in `dim`, which takes any whole percentage.
- **New monitor:** monitors are Monitor 1, Monitor 2, ... from left to right, and settings are kept under those names, so a new one in the same place takes over the old one's settings. Turning a monitor off from the tray doesn't renumber the others.
- **Smooth pointer crossing** (tray icon > *Displays*, or `smooth_crossing = on` in `[pointer]`): between monitors that stand side by side, the pointer enters the other one level with where it left, worked out from the monitors' real sizes, and it can cross along the whole edge. Windows goes by pixels instead, so the pointer jumps up or down, and part of the edge can lead nowhere. *Line up the monitors for the pointer* asks once how high they stand (until then, their middles count as level). Between monitors above each other, Windows does it as always. The pointer isn't touched while it's held on a monitor (`CapsLock+X`, games), when a program, pen or touch moves it, or over an administrator's window.
- **Sticky edge** (tray icon > *Displays*, or `sticky_edge = on` in `[pointer]`): the pointer stops at the edge between two monitors side by side, so you don't overshoot a scrollbar or a close button there. Push about 150 pixels further to cross, or hold Ctrl to cross at once; a number instead of `on` sets how far (`sticky_edge = 80` is lighter). After a pause of 0.4 seconds the push starts again. Works with or without smooth crossing, and has the same exceptions.
- **If Windows stops reporting the mouse** to SuperHotKey, which it does without saying so, smooth crossing, the sticky edge and the pointer distance stop working. SuperHotKey notices this after about 3 seconds of moving the mouse and connects again; `SuperHotKey.log` says so.
- **Keep windows off the taskbar** (tray icon > *Displays*, or `taskbar_space = on` in `[display]`; off by default): Windows sometimes stops keeping room for a taskbar that's in plain view, for example after the monitors come on again with a taskbar from another program (such as ExplorerPatcher). Maximised and snapped windows then cover it. With this on, that's noticed within about 6 seconds, the room is given back, and maximised windows are moved off the taskbar. Nothing is done for a taskbar that hides by itself. Each repair is noted in `SuperHotKey.log`; if something keeps undoing it (5 times in 10 minutes), it stops until the settings are reloaded.
- **Wallpaper slideshow:** tray icon > *Wallpaper*: choose a folder for each monitor (e.g. landscape pictures for one, portrait ones for a monitor on its side) and how often to change. Pictures are shuffled and don't repeat until a folder has been gone through. Set Windows' own Background to *Picture*, not *Slideshow*.
- **Displays menu** (tray icon > *Displays*): make the other monitor the main display, or turn a monitor off in Windows as if unplugged (and back on, in the same place; until then its place is kept in `display-layout.ini`, so this survives a restart). Each change asks *Keep these display settings?* and goes back by itself after 15 seconds.

```ini
[display]
schedule        = 07:00 21:00     ; or: off,  or: sun 51.51 -0.13
fade_minutes    = 30
dim             = 50%             ; how much darker Caps+I makes the other monitor: 0% = no change, 100% = black
full_screen     = off             ; or a brightness for full-screen games and videos, e.g. 100%
brightness_step = 10
taskbar_space   = off             ; on: repair it when windows cover the taskbar

[display: Monitor 1]
day   = 65% 6500K
night = 45% 3400K

[pointer]
smooth_crossing = on              ; the pointer crosses level between monitors side by side
sticky_edge     = on              ; it stops at the edge first: on, off, or pixels to push
Monitor 2       = 35 mm           ; its middle is this much higher than Monitor 1's (-35 mm: lower)

[wallpaper]
every       = 30                  ; minutes, 0 = off
Monitor 1 = D:\Pictures\Wide
Monitor 2 = D:\Pictures\Tall
```

### App rules: where an app opens

A line in `[app_rules]` puts an app's windows in the same place each time they open:

```ini
[app_rules]
notepad = monitor 2 full        ; maximised on Monitor 2
mspaint = monitor 1 half 1      ; left half of Monitor 1
```

- **Easiest:** put the app's window where you want it and press `CapsLock+Shift+M`. The line is written for you: a snap position if the window is in one, `full` if it's maximised, else its place in percent. Pressing it again within 10 seconds undoes that; for a window that's in its rule's place already, it removes the rule. A comment on a changed line goes, as it described the old place.
- **Name:** the app's process name, as in Task Manager > *Details* (`.exe` may be left out).
- **Place:** a monitor (`monitor 2`), a snap position (the same words as for `snap`), or both. With only a monitor the window keeps its size; with only a position it stays on the monitor it opens on.
- **When:** each time one of the app's windows opens. Windows that are already open (also when SuperHotKey starts, or the settings are reloaded) stay where they are, and a window can be moved freely afterwards. Closing an app to the tray and opening it again counts as opening.
- **Left alone:** dialogs and splash screens. And if the app is already open: small pop-ups (such as a sign-in window), windows that stay on top, and tabs dragged out into their own window.
- `CapsLock+0` puts a window back where the app had opened it.
- If that monitor is off, the window stays where it opens. Windows of programs that run as administrator can't be moved, unless SuperHotKey does too.
- Each placed window is noted in `SuperHotKey.log`.

### Window layouts

`layout save 1` remembers every open window: its monitor, size and position, whether it's maximised or minimised, and which one is in front. `layout 1` puts them back.

- **Open windows are moved; nothing is started by itself.** The message names the apps that aren't open: press the same shortcut again within 30 seconds to open them. Windows that weren't in the layout stay where they are.
- **Opening apps:** each app that has no window is started once, and its window goes to its saved place when it appears. If the layout has two windows of an app, the second is placed only if the app opens it by itself. Documents and web pages aren't reopened, but a browser's profile is kept. An app that's open on another virtual desktop isn't started again. `[app_rules]` wait while a layout places an app.
- **Apps that can't be opened:** those in layouts saved by an older version (save the layout again), Store apps that Windows shows in a frame of its own (such as Calculator), and programs run with arguments of their own (such as a Python script). If an update moves a program, the message says it wasn't found: save the layout again.
- **Which window is which:** the same window if it's still open; after a restart, a window of the same app with the same title, else the app's next window.
- If the resolution or the taskbar has changed, positions are kept in proportion. Windows of a monitor that's off stay where they are.
- `CapsLock+0` puts a single window back where it was before.
- Something that's full screen is neither saved nor moved. Windows of programs that run as administrator can't be moved.
- Saving again under the same name replaces the layout. They are kept in `window-layouts.ini` next to the program, with how each app is started, and fingerprints of the window titles, not the titles.

### Eye breaks

Every 20 minutes every screen goes dark for 20 seconds, with a countdown and a reminder to look into the distance.

- A notice at the top of each screen warns 10 seconds before, with **Start now**.
- Time away counts as rest: 5 minutes without input, a locked PC, sleep or turning the screens off (`screens_off`) start the count over when you're back.
- During a break, keys you press don't reach your apps; Esc and Alt+F4 don't end it. With `allow_skip = on` (as shipped) you get a **Skip** button and **Postpone 5 min** on the notice.
- Tray menu: **Eye breaks** (on/off, shows when the next one is due) and **Take an eye break now**. The action `eye_break` (or `eye_break toggle`) can be put on any shortcut.
- **A break doesn't show properly?** If another window covers a break or its warning, or it appears in the wrong place, `SuperHotKey.log` says so and names the window's program. To see it as well, set `save_pictures = on`: a picture of each monitor is then saved in the `diagnostics` folder beside the program, with whatever is on the screens at that moment. It's **off by default**. Only the newest 20 pictures are kept, and turning it off doesn't delete them.

```ini
[eye_breaks]
enabled    = on
every      = 20        ; minutes between breaks
length     = 20        ; seconds each break lasts
warn       = 10        ; seconds of warning (0 = none)
allow_skip = on
save_pictures = off    ; on: pictures of the screens if a break doesn't show properly
message    = Look at something about 20 feet (6 m) away.
```

### Daily stats

With `daily_stats = on` under `[settings]`, `CapsLock+U` shows today, the last 7 days and the total: how far the pointer travelled, how many keys were pressed, and the eye breaks taken and skipped. With `daily_stats = keys`, it also counts each key by itself, and `CapsLock+Shift+U` shows the 40 most pressed: today, and since counting began, with the total of all keys at the top. **All of this is off by default**: nothing is counted until you turn it on.

- **Only totals are kept**, one line per day, in `daily-stats.csv` beside `SuperHotKey.exe`. Nothing leaves the PC. To start again from zero, exit SuperHotKey and delete the file.
- **With `keys`**, `key-counts.csv` has one line per key: its presses today and in total, most pressed first. **The sequence and the time of key presses are never recorded.** Every key counts, also those typed into a password box. With `on`, which keys were pressed isn't kept at all.
- Keys are counted, not characters: `a` and `A` are both the A key, and Shift has a count of its own.
- The distance is what the pointer covers on the screens, from the size each monitor reports (a monitor that doesn't say: a guess from its scaling). Pushing against an edge doesn't count, nor does the jump from one monitor to the next.
- A held key counts once. Keys sent by programs, and keys pressed in an administrator window or on the lock screen, aren't seen.
- Saved once a minute, and on exit. A break counts as taken if it ran to its end.

### Privacy: what is recorded

- **The sequence of the keys you press is never recorded**, whatever the settings. The only keys noted with a time are SuperHotKey's own shortcuts, in its log (below).
- **All counting of keys is off by default.** As shipped, `keys.ini` has `daily_stats = off`; without that line it's off too. `on` counts how many keys were pressed, not which. `keys` also counts each key: two numbers per key, today and in total.
- `SuperHotKey.log` lists problems and which of SuperHotKey's own shortcuts ran, with the time (`Caps+N -> note`), never what you type.
- For snippets, the last few characters typed are held in memory to recognise a trigger. They're never saved.
- `note` saves the text you select, in the file you choose, and only when you press its shortcut.
- **Screenshots** are taken only when you press the screenshot shortcut. One setting can change that, and it's **off by default**: with `save_pictures = on` under `[eye_breaks]`, a picture of each monitor is saved when an eye break doesn't show properly (see [Eye breaks](#eye-breaks)).
- `window-layouts.ini` holds the names of the programs in your layouts and how to start them, with fingerprints of the window titles, not the titles.
- All of this stays in files on your PC. SuperHotKey has no code to connect to the internet. (`google` and `run` with a web address open your browser, which does.)

### Settings

```ini
[settings]
numlock     = on      ; on, off, or free (leave the key alone)
capslock    = off     ; off also makes CapsLock the Caps modifier; free gives CapsLock back
scrolllock  = off
caps_tap_ms = 500     ; a CapsLock press shorter than this counts as a tap (0 = any length)
topmost_border = #F59E0B  ; colour of the frame around always-on-top windows, or off
daily_stats = off     ; on = count for the daily stats; keys = each key by itself too
```

### Files beside the program

| File | What's in it |
|---|---|
| `keys.ini` | All shortcuts and settings. If it's missing, SuperHotKey writes the one it was built with |
| `window-layouts.ini` | Saved window layouts |
| `daily-stats.csv`, `key-counts.csv` | The daily stats, if you turned them on |
| `display-layout.ini` | The place of a monitor you turned off from the tray, until it's back on |
| `wallpaper-changed.txt` | When the wallpaper last changed |
| `SuperHotKey.log`, `SuperHotKey.old.log` | Problems, and which shortcuts ran. At 512 KB the log becomes the old one, and a new one is started |
| `diagnostics` | Pictures of an eye break that didn't show properly, only with `save_pictures = on` (see [Eye breaks](#eye-breaks)). You can delete them at any time |

Quick notes are in your Documents folder.

## Adding a new kind of action (code)

1. In `src/Actions.cs`, add a `Register("name", "usage", ...)` block in the `Actions` constructor. Copy a similar one. The run function is called on the keyboard-hook thread, so it must only queue work: `h.Post(...)` for sending keys or mouse clicks, `h.Ui(...)` for anything else (clipboard, windows, programs).
2. Add a `Validate` function if the action takes arguments.
3. Run `build.bat` (exit SuperHotKey first: Windows won't let a running exe be replaced), then start `SuperHotKey.exe`.

## Building

`build.bat` uses the C# compiler that comes with Windows (.NET Framework 4.8). That compiler only understands C# 5, so don't use `$"..."` strings, `?.`, `=>` members, `nameof` or tuples.

- `build.bat` builds `SuperHotKey.exe`. Exit SuperHotKey first: Windows won't let a running exe be replaced.
- `build.bat test` builds and runs the automated tests.

`keys.ini` is also built into the exe, as it is at that moment, for when the file is missing.

## Notes

- **Admin windows:** Windows doesn't pass keys to a normal program while an admin window (Task Manager, an elevated terminal) is in front, so SuperHotKey's shortcuts don't work there. If you need them there for a while, exit SuperHotKey and start it with right-click → Run as administrator; programs it then starts (Win+B, Win+T, Google, Open settings) still open with normal rights, and if that isn't possible they aren't started at all. Keep admin runs short: this folder can be changed without admin rights, so anything run as admin from it trusts files any program of yours could have altered.
- **Keyboard without a ScrollLock key:** many compact keyboards put ScrollLock on an Fn combination (list them with Caps+F), so `Win+ScrollLock` becomes Win + Fn + that key. `Win+NumLock` does the same and is easier to reach.
- **Screens off** (`CapsLock+Z`) stops Windows putting the PC to sleep by itself until you've used it again for about 20 seconds. If the mouse is only knocked, the screens come on, the PC stays awake, and Windows turns the screens off again after its own time. Some wireless mice send an empty signal when they go to sleep, about 5 minutes after you last used them, and Windows turns the screens on for it: SuperHotKey turns them off again after about 5 seconds (at most 3 times). If they come on by themselves and stay on, `SuperHotKey.log` says whether it was the mouse, a key or neither. On PCs with "Modern Standby" (mostly laptops; `powercfg /a` lists it as S0), turning the screens off can put the PC to sleep all the same.
- **Sleep** may hibernate instead if hibernation is enabled on the PC.
- Keys sent by other programs (including AutoHotkey, remote-control tools and the on-screen keyboard) are ignored on purpose.

## Manual test checklist

Automated tests can't press real keys, so check these by hand after a change. **Exit AutoHotkey and other shortcut programs first**, otherwise both react to the same keys.

<details>
<summary>Show the checklist</summary>

- [ ] Hold `` ` `` and drag a window or select text; a quick tap clicks; a quick double-tap double-clicks (e.g. opens a file).
- [ ] Hold `` Shift+` `` for a right-click menu.
- [ ] `` CapsLock+` `` types `` ` ``, `` CapsLock+Shift+` `` types `~`. `` Ctrl+` `` still works in apps that use it.
- [ ] `Win+F5` / `Win+F6` change the volume, and the Start menu does **not** open when Win is released.
- [ ] `Alt+Q` types ₹ in Notepad and in a browser; holding Alt and pressing Q twice types ₹₹; the menu bar doesn't activate.
- [ ] NumLock, CapsLock and ScrollLock presses don't change their lights.
- [ ] Tapping CapsLock is Esc (e.g. closes a dialog); holding it and pressing H/J/K/L moves the cursor; with Shift held too it selects.
- [ ] `Ctrl+CapsLock` on selected text in Notepad and in a browser: each menu entry works, and the clipboard holds what it held before.
- [ ] `CapsLock+V` pastes formatted text as plain text; `CapsLock+G` searches the selection.
- [ ] `CapsLock+T` keeps a window on top (a message confirms); again turns it off.
- [ ] `CapsLock+M` moves a window, including a maximised one, to the other monitor.
- [ ] `CapsLock+1` to `9` and `CapsLock+Shift+1` to `4` snap a window on both monitors with no gaps; `CapsLock+0` puts it back, also after several snaps or if it was maximised; `CapsLock+M` keeps the position on the other monitor.
- [ ] `CapsLock+A` shows the amber dot; again removes it.
- [ ] `Win+B` / `Win+T` start the browser / Terminal, bring them to the front, and cycle their windows.
- [ ] Typing `;date` gives today's date.
- [ ] `CapsLock+A` toggles keep-awake; `CapsLock+A+H` shows "until HH:MM (30 min)" and the tray menu says "Keep awake (until HH:MM)"; it turns itself off then.
- [ ] `CapsLock+Shift+V` with copied text: ticking stays open and the top line previews; e.g. remove hard returns + remove blank lines + numbered list gives one numbered line per paragraph; the clipboard keeps the original text.
- [ ] `CapsLock+G` and `Ctrl+CapsLock` work right after a `CapsLock+V` paste (that order used to fail).
- [ ] `CapsLock+C` over a coloured area shows a swatch and copies `#RRGGBB`.
- [ ] `CapsLock+Tab` cycles a browser's windows; `CapsLock+W` lists the windows on the monitor under the pointer and switches to the one picked.
- [ ] `CapsLock+S` / `Shift+S` swap windows between a wide and an upright monitor at sensible sizes; maximised windows stay maximised.
- [ ] `CapsLock+D` empties the monitor under the pointer; pressing again brings the windows back.
- [ ] With rules in `[app_rules]`: each app opens in its place, also when it was last closed maximised or on the other monitor; a dialog, a small pop-up and a dragged-out tab stay where they are; `CapsLock+0` puts the window back.
- [ ] `CapsLock+Shift+F1` saves, then move, maximise and minimise some windows: `CapsLock+F1` puts them all back, the same one in front. Also after restarting SuperHotKey and one of the apps; a closed app is named and not started.
- [ ] `CapsLock+Space` jumps the pointer across; `CapsLock+X` keeps it on one monitor until pressed again (also after switching windows).
- [ ] `CapsLock+P` copies the monitor under the pointer and saves a PNG in Pictures\Screenshots.
- [ ] `CapsLock+=` / `CapsLock+-` change the brightness of the monitor under the pointer (try both monitors); with Shift, both together.
- [ ] `CapsLock+B`: sliders change brightness and warmth live; *Save as day/night* updates the line under the buttons; the schedule *On* + *Save* applies the day or night values for the current time. (Quit other screen-tint apps first.)
- [ ] `CapsLock+B` > *Full-screen games and videos* on, *Save*: a YouTube video in full screen loses warmth and dimming within about two seconds, on that monitor only, also while you work on the other one; leaving full screen brings both back. The same with a game.
- [ ] `CapsLock+O` puts the other monitor to sleep; pressing it again (pointer anywhere) wakes it, with both screens dark for a few seconds if the monitor ignores the plain wake command.
- [ ] `CapsLock+I` dims the screen without the pointer, follows it across, and stops on the second press. A full-screen video on one monitor stays bright while the pointer is on the other; leave full screen and that monitor is dimmed within about two seconds.
- [ ] `CapsLock+B` > *Dim the other monitor*: moving the slider darkens the other monitor at once (0% nothing, 100% black); closing the panel ends the preview and keeps the value, also after a restart.
- [ ] Tray > *Wallpaper*: choose a folder per monitor; each monitor gets its own picture; `CapsLock+Shift+W` changes them.
- [ ] Tray > *Displays* > *Make Monitor 2 the main display*: the countdown appears; *Go back* (or waiting 15 s) restores Monitor 1 as main.
- [ ] Tray > *Displays* > *Turn Monitor 2 off in Windows*, *Keep*; the menu then has one *Turn Monitor 2 back on* line, and it comes back in the same place. The same for Monitor 1: it's the main display again.
- [ ] Tray > *Displays* > *Line up the monitors for the pointer*: a line on each monitor; dragging, the wheel and the arrow keys move the second one, *Save* keeps it, Esc cancels. The pointer then crosses level, both ways and along the whole edge, also while dragging a window; not with `CapsLock+X` on.
- [ ] Tray > *Displays* > *Sticky edge between the monitors*: the pointer stops at the edge and crosses when pushed further, or at once with Ctrl held; it still moves up and down along the edge.
- [ ] Close two apps of a saved layout and press its shortcut: they're named, not started. Press it again: each opens once, in its place.
- [ ] `Caps+F5` to `F8`: each scene does what its section says, with one message; pressing it twice changes nothing more.
- [ ] `CapsLock+Shift+M` on a snapped window: the message names the place, and the app opens there next time. Again: undone.
- [ ] Select text, `CapsLock+N`: *Note added*. `CapsLock+Shift+N` opens the notes, with it at the end.
- [ ] In a terminal with nothing selected, `CapsLock+N` and `CapsLock+G` don't stop the program that's running.
- [ ] With `daily_stats = on`: `CapsLock+U`, move the mouse 10 cm on the screen, press 5 keys, `CapsLock+U`: up by about 0.1 m, and by 7 keys (CapsLock and U count too).
- [ ] Tray > *Take an eye break now*: both screens go dark with a countdown; typing does nothing; it ends by itself. With eye breaks on, a notice appears 10 s before each break.
- [ ] `CapsLock+T` puts an amber frame around the pinned window that follows it when moved, and disappears when unpinned or closed.
- [ ] `Win+ScrollLock` (or `Win+NumLock`) turns the icon grey and stops all of the above except the lock keys; pressing it again resumes.
- [ ] Left-click on the tray icon lists every shortcut. Edit `keys.ini` (add a line with a mistake), choose Reload: the mistake is reported with its line number and the rest works.
- [ ] `CapsLock+Z` turns both screens off, also when the keys are held for a second; something playing or downloading goes on. A key or the mouse turns them on.
- [ ] `CapsLock+Z` right after using a wireless mouse, then 7 minutes without touching anything: if the screens come on, they go off again within about 6 seconds.
- [ ] `Win+Shift+F12` sleeps the PC (last, as it ends the session).

</details>

## Licence

[MIT](LICENSE).
