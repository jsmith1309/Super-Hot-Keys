# SuperHotKey: features

SuperHotKey is a small Windows tray app for keyboard shortcuts, monitor control and eye breaks. All shortcuts and settings live in one text file, `keys.ini`. For how to use each feature, see [USER_GUIDE.md](USER_GUIDE.md).

**Caps** below means *hold CapsLock*: SuperHotKey turns CapsLock into an extra modifier key.

## Keyboard and mouse

| Feature | Default shortcut |
|---|---|
| Hold a key to hold the left mouse button (double-tap double-clicks) | `` ` `` |
| …the right mouse button | `Shift+`` ` `` |
| Type `` ` `` / `~` (since `` ` `` is now a mouse button) | `Caps+`` ` `` / `Caps+Shift+`` ` `` |
| Tap CapsLock for Esc | `CapsLock` (tap) |
| Arrow keys on the home row (Shift and Ctrl still work, to select or jump words) | `Caps+H/J/K/L` |
| NumLock always on, CapsLock and ScrollLock always off | automatic |
| Type ₹ | `Alt+Q` |
| Volume down / up | `Win+F5` / `Win+F6` |
| Both screens off while the PC stays awake and keeps working | `Caps+Z` |
| Sleep the PC | `Win+Shift+F12` |
| Pause / resume all shortcuts | `Win+ScrollLock` or `Win+NumLock` |
| Chords: two keys held together, e.g. CapsLock+A then H | `Caps+A+H` |
| Shortcuts that work only in one app | `[keys: APP]` section |
| Snippets: type a trigger, get text (`;date` → today's date) | `;date` |

## Text and clipboard

| Feature | Default shortcut |
|---|---|
| Change case of the selected text (UPPER, lower, Title, Sentence, fix line breaks, reverse) | `Ctrl+CapsLock` |
| Paste as plain text | `Caps+V` |
| Paste with any mix of changes: trimmed, one line, remove hard returns, remove blank lines, case, bullet or numbered list (with a live preview) | `Caps+Shift+V` |
| Google the selected text | `Caps+G` |
| Quick note: add the selected text to a notes file, with the date and time / open the notes | `Caps+N` / `Caps+Shift+N` |
| Copy the colour under the pointer (`#RRGGBB`) | `Caps+C` |
| The clipboard is always put back afterwards, and temporary contents stay out of Win+V history | automatic |

## Windows and apps

| Feature | Default shortcut |
|---|---|
| Bring an app to the front, cycle its windows, or start it | `Win+B` (browser), `Win+T` (terminal) |
| Next window of the app in front (Window Hopper) | `Caps+Tab` |
| Always on top, with a coloured frame around the pinned window | `Caps+T` |
| Move the window to the other monitor (a snapped window keeps its position) | `Caps+M` |
| Snap the window to a half, third, two thirds, the centre or the whole screen; an upright monitor is divided top to bottom | `Caps+1` to `Caps+9` |
| Snap it to a quarter (upright monitor: a strip) | `Caps+Shift+1` to `4` |
| Put a snapped window back where it was | `Caps+0` |
| Snap positions of your own, in percent of the screen | `snap` in `keys.ini` |
| Save where all windows are (three layouts) / put them back (press again: open the apps that are missing) | `Caps+Shift+F1` to `F3` / `Caps+F1` to `F3` |
| Scenes: several actions with one shortcut (Work, Evening, Film, Back to normal, or your own) | `Caps+F5` to `F8` |
| App rules: an app always opens on the monitor and in the position you choose | `Caps+Shift+M` with the window in place, or `[app_rules]` in `keys.ini` |
| Swap this window with the other monitor's / swap the two screens | `Caps+S` / `Caps+Shift+S` |
| Pick from the windows on the monitor under the pointer | `Caps+W` |
| Minimise everything on one monitor (again: bring it back) | `Caps+D` |
| Bring back windows that ended up off screen | `Caps+R` |
| Screenshot of the monitor under the pointer (copied and saved) | `Caps+P` |

## Two monitors and the pointer

| Feature | Default shortcut |
|---|---|
| Jump the pointer to the other monitor | `Caps+Space` |
| Smooth crossing: the pointer enters the other monitor level with where it left, with no dead ends along the edge | tray > Displays (off by default) |
| Sticky edge: the pointer stops at the edge between the monitors until pushed a little further | tray > Displays (off by default) |
| Keep the pointer on one monitor (again: free it) | `Caps+X` |
| Dim the monitor you're not using (follows the pointer; not while a game or video is full screen there) | `Caps+I` |
| Choose how much darker, 0–100% in steps of 5% | `Caps+B` panel |

## Monitor controls

| Feature | Default shortcut |
|---|---|
| Brightness up / down for the monitor under the pointer (Shift: both) | `Caps+=` / `Caps+-` |
| Brightness and warmth panel, per monitor, with day/night values | `Caps+B` |
| Day/night schedule: brightness and warmth fade at set times or at sunrise/sunset, separately for each monitor | `Caps+B` panel, `[display]` |
| Full-screen games and videos without warmth or dimming, on the monitor they're on | `Caps+B` panel (off by default) |
| Put the other monitor to sleep / wake it | `Caps+O` |
| Make another monitor the main display, or turn one off or on in Windows (with a 15-second undo) | tray > Displays |
| Give the taskbar its room back when Windows forgets it and maximised windows cover it | tray > Displays (off by default) |
| Wallpaper slideshow with a separate picture folder for each monitor | tray > Wallpaper, `Caps+Shift+W` |
| Monitors are named Monitor 1, Monitor 2, … from left to right; a replacement monitor takes over its place's settings | automatic |

## Eye breaks

| Feature | Default |
|---|---|
| Every 20 minutes every screen goes dark for 20 seconds, with a countdown and a reminder to look into the distance | on |
| A notice 10 seconds before, with *Start now* (and *Postpone 5 min* if allowed) | on |
| Time away (5 minutes idle, locked, asleep, or the screens turned off with `Caps+Z`) counts as a rest | automatic |
| Keys are blocked during a break; Esc and Alt+F4 don't end it; optional Skip button | `allow_skip` |
| Take a break now | tray menu |

## Lists and help

| Feature | Default shortcut |
|---|---|
| List of every shortcut | left-click the tray icon |
| Windows' own shortcuts | `Caps+/` |
| Fn keys Shortcuts: your keyboard's Fn-key combinations | `Caps+F` |
| Your own reference lists (`[list: NAME]` sections) | `show_list` action |
| Daily stats: metres the pointer travelled, keys pressed, eye breaks taken | `Caps+U` (counting is off until `daily_stats = on`) |
| How often each key was pressed, today and in total | `Caps+Shift+U` (off until `daily_stats = keys`) |
| Privacy: the sequence of keys pressed is never recorded, and all counting of keys is off by default | automatic |

## The app itself

- A tray icon: blue when running, grey when paused, with an amber dot while keep-awake is on (`Caps+A`; `Caps+A+H` / `+1` / `+2` for 30 minutes / 1 hour / 2 hours).
- *Start with Windows* tick in the tray menu (runs with your normal rights).
- Settings in one text file, `keys.ini`. *Reload settings* applies changes; mistakes are reported with their line number, and the other lines keep working.
- Works on its own: no installer and nothing extra to install. It's built with the compiler that comes with Windows.
- A log, `SuperHotKey.log`, records problems and a trail of which shortcuts ran (never what you type).
