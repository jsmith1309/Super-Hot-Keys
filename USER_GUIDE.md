# SuperHotKey user guide

SuperHotKey runs quietly in the corner of your taskbar and gives you keyboard shortcuts for everyday jobs: a key that works as a mouse button, quick text tidying, window juggling across two monitors, one-key scenes, quick notes, monitor brightness and warmth, wallpapers, and regular eye breaks.

A one-page overview of everything is in [FEATURES.md](FEATURES.md).

> **Privacy:** SuperHotKey never records the sequence of the keys you press, and all counting of keys is off by default ([more](#privacy)).

## Contents

1. [The first five minutes](#the-first-five-minutes)
2. [Starting, pausing, updating and stopping](#starting-pausing-updating-and-stopping)
3. [The tray icon](#the-tray-icon)
4. [CapsLock: your extra key](#capslock-your-extra-key)
5. [Everyday shortcuts](#everyday-shortcuts)
6. [Working with text](#working-with-text)
7. [Windows and apps](#windows-and-apps)
   - [Open or switch to an app](#open-or-switch-to-an-app)
   - [Arranging windows](#arranging-windows)
   - [Snapping a window into place](#snapping-a-window-into-place)
   - [Window layouts](#window-layouts-save-where-everything-is-and-put-it-back)
   - [Scenes](#scenes-several-things-with-one-shortcut)
   - [App rules](#app-rules-an-app-always-opens-in-the-same-place)
8. [Two monitors](#two-monitors)
9. [Brightness, warmth and the day/night schedule](#brightness-warmth-and-the-daynight-schedule)
10. [Monitor sleep, dimming and the main display](#monitor-sleep-dimming-and-the-main-display)
11. [Wallpaper slideshow](#wallpaper-slideshow)
12. [Eye breaks](#eye-breaks)
13. [Keep awake](#keep-awake)
14. [Snippets](#snippets)
15. [Reference lists](#reference-lists)
16. [Daily stats](#daily-stats)
17. [Changing your shortcuts](#changing-your-shortcuts)
18. [Privacy](#privacy)
19. [Good to know](#good-to-know)
20. [Something not right?](#something-not-right)

---

## The first five minutes

Don't have it yet? [Getting started](README.md#getting-started) shows how to download and build it. It takes one double-click.

**A few keys behave differently from now on:**

| Key | What it does now | Prefer the old way? |
|---|---|---|
| CapsLock | Held: the **Caps** key of all the shortcuts here. Tapped: Esc | In `keys.ini`, write `capslock = free` (the Caps shortcuts stop working then) |
| `` ` `` | The left mouse button. **Caps+`` ` ``** types it | In `keys.ini`, put a `;` before the four lines for it, at the top of `[keys]` |
| NumLock | Always on | In `keys.ini`, write `numlock = free` |

And every 20 minutes the screens go dark for 20 seconds: an [eye break](#eye-breaks). If you don't want that, untick **Eye breaks** in the tray menu. How to change `keys.ini` is under [Changing your shortcuts](#changing-your-shortcuts).

**Try these first:**

1. **Caps+1**, then **Caps+2**: the window goes to one half of the screen, then the other. **Caps+0** puts it back.
2. Select some text and press **Ctrl+CapsLock** to change its case.
3. Hold **Caps** and press **H**, **J**, **K**, **L**: arrow keys, without moving your hand.
4. With two monitors: **Caps+M** moves the window to the other one, and **Caps+Space** the pointer.
5. **Caps+B**: brightness and warmth of each monitor.
6. **Left-click the tray icon** for the list of all shortcuts.

---

## Starting, pausing, updating and stopping

- **Starting:** double-click `SuperHotKey.exe` in the SuperHotKey folder. To have it start by itself when you sign in to Windows, tick **Start with Windows** in the tray menu.
- **Pausing:** press **Win+ScrollLock** or **Win+NumLock** (handy on keyboards without a ScrollLock key). The tray icon turns grey and every shortcut stops, except that NumLock stays on and CapsLock and ScrollLock stay off. Press it again to resume. *Pause* is also in the tray menu.
- **Updating:** exit SuperHotKey and make a copy of your `keys.ini`. Unpack the new version over the old one, put your `keys.ini` back, double-click `build.bat`, and start SuperHotKey again.
- **Stopping:** right-click the tray icon and choose **Exit**.

Only one copy can run at a time. If you start it twice, a message tells you it's already running.

---

## The tray icon

The tray icon is a blue square with an **S**, by the clock at the bottom right of the screen. If you can't see it, click the small **^** arrow there.

| What you see | Meaning |
|---|---|
| Blue **S** | Running |
| Grey **S** | Paused |
| Amber dot | Keep awake is on |

**Left-click** the icon for a list of every shortcut and what it does.

**Right-click** it for the menu:

| Item | What it does |
|---|---|
| Show shortcuts | The same list as a left-click |
| Fn keys Shortcuts, Windows shortcuts | Your reference lists ([more](#reference-lists)) |
| Pause | Turns all shortcuts off or on |
| Keep awake | Stops the PC and screens going to sleep ([more](#keep-awake)) |
| Start with Windows | Start SuperHotKey when you sign in |
| Eye breaks | On or off; shows when the next one is due ([more](#eye-breaks)) |
| Take an eye break now | Starts a break straight away |
| Displays | Brightness panel, dimming, monitor sleep, how the pointer crosses, the taskbar repair, main display ([more](#monitor-sleep-dimming-and-the-main-display)) |
| Wallpaper | Picture folders and timing for each monitor ([more](#wallpaper-slideshow)) |
| Open settings (keys.ini) | Opens your settings file in Notepad |
| Reload settings | Applies changes you made to the settings file |
| Exit | Closes SuperHotKey |

Many actions show a short message near the bottom of the screen, such as "Keep awake: on", so you know they worked.

---

## CapsLock: your extra key

SuperHotKey keeps CapsLock switched off and turns the key into a second Ctrl-like key. In this guide, **Caps+H** means *hold CapsLock and press H*.

- **Tap** CapsLock on its own and you get **Esc**.
- **Hold** it with another key for the shortcuts in this guide.
- **Ctrl+CapsLock** opens the case-change menu ([Working with text](#working-with-text)).

**Arrow keys without moving your hand:** Caps+**H** / **J** / **K** / **L** are ← ↓ ↑ →. They work with Shift (to select text) and Ctrl (to jump by word), e.g. Caps+Shift+H selects to the left.

**Chords** are three keys at once: Caps+A+H means hold CapsLock, hold A, then tap H. Press them in that order. If H goes down before A, you get the H shortcut (a left arrow) instead.

---

## Everyday shortcuts

**The `` ` `` key as a mouse button**

| Do this | You get |
|---|---|
| Hold `` ` `` | The left mouse button is held: drag, select text, move windows |
| Tap `` ` `` | A click |
| Tap `` ` `` twice quickly | A double-click |
| Hold **Shift+`` ` ``** | The right mouse button |

The "left" button is always your main button, even if you've swapped the mouse buttons in Windows settings.

Because `` ` `` is now a mouse button, type the characters with **Caps+`` ` ``** (`` ` ``) and **Caps+Shift+`` ` ``** (`~`). Shortcuts in other apps that use it, such as `` Ctrl+` ``, still work.

**Other everyday shortcuts**

| Shortcut | What it does |
|---|---|
| Alt+Q | Types ₹ |
| Win+F5 / Win+F6 | Volume down / up |
| Caps+Z | Turns both screens off; the PC stays awake and keeps working ([more](#keep-awake)) |
| Win+Shift+F12 | Puts the PC to sleep |
| Caps+Tab | Next window of the same app (e.g. your other browser window) |

NumLock always stays on, and CapsLock and ScrollLock always stay off, whatever you press.

---

## Working with text

**Change case: Ctrl+CapsLock.** Select some text, press Ctrl+CapsLock, and pick from the menu: UPPERCASE, lowercase, Title Case, Sentence case, Fix Linebreaks, or Reverse. The text is replaced, and your clipboard is left as it was.

**Paste as plain text: Caps+V.** Pastes what you copied without its fonts, colours or links.

**Paste with changes: Caps+Shift+V.** A menu of changes to apply to what you copied. You can tick several:

1. Click the options you want, or press their underlined letter. The menu stays open while you tick.
2. The top line previews the result.
3. Click **Paste**, or press **P**.

| Option | What it does |
|---|---|
| Trimmed | Removes spaces at the start and end of each line, and empty lines at the very start and end |
| One line | Joins everything into one line |
| Remove hard returns | Joins lines broken mid-paragraph (as text copied from a PDF or email often is), but keeps the gaps between paragraphs |
| Remove blank lines | Deletes empty lines |
| UPPERCASE, lowercase, Title Case, Sentence case | Changes the case; one at a time |
| Bullet list, Numbered list | Puts • or 1. 2. 3. before each line; one at a time |

The changes are always applied in the same order: clean-up first, then case, then list. So *Remove hard returns + Remove blank lines + Numbered list* gives one numbered line per paragraph. Your ticks are remembered for next time; **Clear ticks** resets them.

**Google it: Caps+G.** Select text anywhere and press Caps+G to search for it in your browser.

**Quick note: Caps+N.** Select text anywhere and press Caps+N. It's added to `Quick notes.txt` in your Documents folder, with the date and time above it. **Caps+Shift+N** opens your notes; the newest is at the end. In a terminal running a program such as Claude Code, press it within a minute of selecting the text. If you leave the notes open while adding more, reload the file before editing it, or your editor may save its older copy over the new notes.

**Copy a colour: Caps+C.** Point at anything on screen and press Caps+C. The colour is copied as `#RRGGBB`, and a small swatch confirms it.

---

## Windows and apps

### Open or switch to an app

| Shortcut | App |
|---|---|
| Win+B | Your web browser |
| Win+T | Windows Terminal |

Press it once to bring the app to the front, or to start it if it isn't running. Press again to go to its next window. If the app has only one window and it's already in front, a message says so.

These two replace Windows' own Win+B and Win+T. **Win+C** is free for a program of your choice ([Changing your shortcuts](#changing-your-shortcuts)).

### Arranging windows

| Shortcut | What it does |
|---|---|
| Caps+T | Always on top: keeps the window above all others; an amber frame shows it's pinned. Press again to unpin. |
| Caps+M | Moves the window to the other monitor |
| Caps+R | Brings back windows that ended up off screen (e.g. after a monitor was off) |

### Snapping a window into place

Each shortcut puts the active window in part of the monitor it's on. A wide monitor is divided left to right, an upright one top to bottom.

| Shortcut | Wide monitor | Upright monitor |
|---|---|---|
| Caps+1 / Caps+2 | Left / right half | Top / bottom half |
| Caps+3 / Caps+4 / Caps+5 | Left / middle / right third | Top / middle / bottom third |
| Caps+6 / Caps+7 | Left / right two thirds | Top / bottom two thirds |
| Caps+8 | Centred, 60% wide | Centred, 60% tall |
| Caps+9 | Whole screen | Whole screen |
| Caps+Shift+1 to 4 | Quarters: top left, top right, bottom left, bottom right | Four strips, top to bottom |
| Caps+0 | Back to its size and place before snapping | The same |

- Moved to the other monitor (Caps+M, or a swap), a snapped window keeps its position: a left half becomes a top half.
- A window that can't be resized is centred in that part of the screen. One that can't get small enough stays as small as it can, and stays on its monitor.
- It doesn't work on the windows of programs that run as administrator. Windows' own snapping (Win+arrow keys, dragging to an edge) works as before.
- In the tray icon's shortcut list, these are together under *Snap the window to part of its monitor*.
- For a position of your own, see the `snap` lines in `keys.ini`: `snap 10 0 80 100` starts 10% from the left and 0% from the top, 80% wide and 100% tall.

### Window layouts: save where everything is, and put it back

Arrange your windows the way you like them and press **Caps+Shift+F1** to save that as layout 1. Later, **Caps+F1** puts them all back: after a restart, after a game changed the resolution, or just when things got messy. F2 and F3 hold two more layouts, for example one for work and one for the evening.

- **Apps that aren't open** are named in the message, for example *Not open: winword, brave. Press Caps+F1 again to open them*. Press it again within 30 seconds and each of them opens once, in its place. Documents and web pages aren't reopened.
- If a message says an app can't be opened, open it yourself, arrange the windows, and save the layout again. Some apps can't be started this way, such as Calculator.
- Windows you opened since then stay where they are.
- Minimised windows are minimised again, and the window that was in front comes to the front.
- **Caps+0** puts one window back where it was before. Saving again replaces the layout.
- If an app has several windows and was restarted, SuperHotKey goes by their titles. If those have changed, two windows of the same app may swap places.
- In the tray icon's shortcut list, these are together under *Window layouts*.

### Scenes: several things with one shortcut

| Shortcut | Scene | What it does |
|---|---|---|
| **Caps+F5** | Work | Opens and arranges layout 1, no dimming, brightness for work |
| **Caps+F6** | Evening | Arranges layout 2, dims the other monitor, lower brightness |
| **Caps+F7** | Film | Dims the other monitor, keeps the PC awake and pauses eye breaks for 3 hours |
| **Caps+F8** | Back to normal | No dimming, normal sleep, eye breaks on, brightness by your day/night schedule |

- **Before you use them:** Work uses layout 1 and Evening layout 2, so save those first ([Window layouts](#window-layouts-save-where-everything-is-and-put-it-back)).
- Pressing a scene twice does no harm: it sets things, it doesn't switch them.
- The brightness a scene sets stays until you change it, or press **Caps+F8**. The evening fade doesn't change it.
- To change a scene, open `keys.ini` and find its section, such as `[scene: Work]`. Each line is one action, for example `brightness 60% monitor 1`. Save, then choose **Reload settings**.
- For a scene of your own, add a section like `[scene: Meeting]` and a shortcut like `Caps+F9 = scene Meeting`.

### App rules: an app always opens in the same place

Tell SuperHotKey once where an app belongs, and its windows go there each time they open.

**The easy way: Caps+Shift+M.** Put the app's window where you want it (snapped, maximised, or any size), and press **Caps+Shift+M**. That's all: from now on it opens there. Changed your mind? Press it again within 10 seconds. To change a rule later, move the window and press it again; to remove one, press it twice while the window is in its place.

**By hand:** write one line per app in the `[app_rules]` section of `keys.ini`, then choose **Reload settings** from the tray icon:

```ini
[app_rules]
notepad = monitor 2 full        ; fills Monitor 2
mspaint = monitor 1 half 1      ; left half of Monitor 1
```

- **The name** is the app's process name. To find it, open the app, then Task Manager > **Details** (leave out `.exe`).
- **The place** is a monitor, a position, or both. Positions are the ones from the snapping table: `half 1`, `third 2`, `two_thirds 1`, `quarter 4`, `centre`, `full`, or your own in percent.
- Windows that are already open stay where they are, and you can move any window afterwards. **Caps+0** puts it back where the app had opened it.
- Dialogs, small pop-ups and tabs you drag out into their own window are left alone.

---

## Two monitors

These work on the monitor under the mouse pointer.

| Shortcut | What it does |
|---|---|
| Caps+W | A menu of the windows on this monitor; pick one (or press its number) to switch to it |
| Caps+S | Swaps this window with the front window on the other monitor |
| Caps+Shift+S | Swaps everything: all windows move to the other monitor |
| Caps+D | Minimises everything on this monitor. Press again to bring it all back. |
| Caps+Space | Jumps the pointer to the same spot on the other monitor |
| Caps+X | Keeps the pointer on this monitor (handy for games or full-screen charts). Press again to free it. |
| Caps+P | Screenshot of this monitor: copied, and saved to `Pictures\Screenshots` |

**Smooth pointer crossing.** Windows only looks at pixels, so between two different monitors the pointer jumps up or down, and part of the edge can be a dead end. SuperHotKey uses the monitors' real sizes: the pointer comes in level with where it left, along the whole edge.

- Turn it on or off: tray > **Displays** > **Smooth pointer crossing**. It's off until you do.
- Do this once, and again after you move a monitor: tray > **Displays** > **Line up the monitors for the pointer**. Each monitor shows a line. Move the one on Monitor 2 until the two form one straight line (drag it, or use the wheel or the arrow keys), then press **Save**.
- Where one monitor is taller than the other, the pointer goes to the nearest point of the shorter one.

**Sticky edge.** The pointer stops at the edge between the monitors, so you don't slip onto the other one when you go for a scrollbar or a close button. To cross, just keep pushing a little, or hold **Ctrl** to cross at once.

- Turn it on or off: tray > **Displays** > **Sticky edge between the monitors**. It's off until you do.
- Too sticky, or not enough? In `keys.ini`, under `[pointer]`, change `sticky_edge = on` to a number: `80` is lighter, `300` is stronger (*on* is 150). Then choose **Reload settings**.

**Windows covering the taskbar?** Sometimes Windows forgets to keep room for the taskbar, often after the monitors were off, and maximised windows go over it. Turn on tray > **Displays** > **Keep windows off the taskbar**, and SuperHotKey puts that right within a few seconds, without restarting anything.

Windows keep their relative size and position when moved between monitors, even between a landscape and a portrait one, and maximised windows stay maximised.

---

## Brightness, warmth and the day/night schedule

SuperHotKey can change each monitor's **brightness** (through the monitor's own controls) and **warmth** (a warmer, more orange tint for evenings), separately for each monitor.

**Quick brightness**

| Shortcut | What it does |
|---|---|
| Caps+= / Caps+- | Brighter / dimmer, on the monitor under the pointer |
| Caps+Shift+= / Caps+Shift+- | Both monitors at once |

**The brightness and warmth panel: Caps+B** (also tray > Displays)

For each monitor:
- A **Brightness** slider (0–100%).
- A **Warmth** slider, from 6500K (neutral) down to 1200K (very warm). 3400K is a gentle evening tone.
- **Save as day** and **Save as night**: keep the current slider values as that monitor's day or night setting. The line beside the buttons shows what's saved.

At the bottom, the **Day / night schedule**:

1. Tick **On**.
2. Set when day starts and when night starts.
3. Set how many minutes the change should fade over.
4. Click **Save**.

SuperHotKey then moves each monitor gently between its day and night settings. The line underneath shows where you are now (day, evening fade, night or morning fade).

If you move a slider or press a brightness shortcut, your change stays until the next step of the schedule (for example until night begins), then the schedule takes over again.

**Full-screen games and videos**

To see games and videos in their real colours, press Caps+B, tick **No warmth or dimming on that monitor** under *Full-screen games and videos*, choose the brightness you want for them, and click **Save**.

From then on, about two seconds after something goes full screen, that monitor gets neutral colours and the brightness you chose. The other monitor goes on as always. When you leave full screen, warmth and brightness go back to what they were. If you change either while watching, that change lasts until you leave full screen.

**Good to know**
- **Other screen-tint apps:** quit any other app that tints the screen, and leave Windows' Night light off, while you use warmth here. Otherwise they keep undoing each other. The panel warns you if a known one is running.
- **Sunrise and sunset:** to follow sunrise and sunset instead of fixed times, write `schedule = sun LATITUDE LONGITUDE` in the `[display]` section of `keys.ini` (e.g. `sun 51.51 -0.13` for London). It's worked out on your PC; no internet needed.
- **Monitor names:** monitors are called Monitor 1, Monitor 2, … numbered from left to right. If you replace a monitor, the new one in the same place takes over its settings. A monitor you turn off from the tray keeps its number, and so do the others.

---

## Monitor sleep, dimming and the main display

**Put a monitor to sleep: Caps+O.** Puts the monitor the pointer is *not* on to sleep, e.g. while you watch something on the other one.

To wake it, press **Caps+O** again (with the pointer anywhere). Some monitors ignore the normal wake command; for those, SuperHotKey wakes them the way Windows does: **both screens go dark for about 3 seconds**, then come back. If a monitor ever stays dark, press its power button.

**Dim the monitor you're not using: Caps+I.** Darkens every screen except the one with the pointer. Move the pointer across and the dimming follows. A monitor showing a game or video full screen stays bright, so you can watch on one screen and work on the other. Press again to stop.

To choose how dark, press **Caps+B** and move the slider under *Dim the other monitor*: from 0% (no change) to 100% (black) in steps of 5%. It's a reduction from the brightness that monitor has now. The other monitor shows the effect while you move the slider, and the value is remembered when you close the panel.

**Main display, or a monitor off in Windows: tray > Displays.**
- **Make Monitor 2 the main display** (or back to Monitor 1): the taskbar's clock and most new windows go to the main display.
- **Turn … off in Windows:** as if you'd unplugged it. Its windows move to the other monitor. **Turn … back on in Windows** brings it back where it was. (If it ever doesn't, press **Win+P** and choose **Extend**.)

After any of these, a box asks **Keep these display settings?** Click **Keep**, or wait 15 seconds (or click **Go back**) to undo it. That way you can't get stuck with a screen you can't see.

---

## Wallpaper slideshow

Each monitor can have its own folder of pictures, e.g. wide landscape pictures for one monitor and tall portrait ones for a monitor turned on its side.

1. Right-click the tray icon > **Wallpaper**.
2. Click a monitor's line and choose its picture folder.
3. Choose how often to change, under **Change every** (5 minutes to once a day, or Off).
4. Press **Caps+Shift+W** (or **Next picture**) for a new picture straight away.

Pictures are shuffled and don't repeat until all of a folder's pictures have been shown. JPG, PNG and BMP files are used. In Windows' own background settings, choose **Picture**, not **Slideshow**, so Windows doesn't change them too.

---

## Eye breaks

Looking at a screen for a long time strains the eyes. Every **20 minutes**, every screen goes dark for **20 seconds**, with a countdown and a reminder to look at something far away. Then everything comes back as it was.

- **A warning first:** 10 seconds before, a small notice at the top of each screen says "Eye break in 10 s". Click **Start now** to rest straight away.
- **It really happens:** during a break, keys you press don't reach your apps, and Esc or Alt+F4 don't end it.
- **Skip and Postpone:** with `allow_skip = on`, the break shows a **Skip** button and the notice offers **Postpone 5 min**.
- **Time away counts as rest:** if you've been away (no keyboard or mouse for 5 minutes, PC locked, asleep, or the screens turned off with **Caps+Z**), the count starts over when you're back.
- **On/off:** tray > **Eye breaks**. The menu also shows when the next break is due. **Take an eye break now** starts one straight away.

Change the timing in the `[eye_breaks]` section of `keys.ini`:

```ini
[eye_breaks]
enabled    = on
every      = 20        ; minutes between breaks
length     = 20        ; seconds each break lasts
warn       = 10        ; seconds of warning (0 = none)
allow_skip = on
save_pictures = off    ; see below
message    = Look at something about 20 feet (6 m) away.
```

**A break doesn't show properly?** If another window covers it, `SuperHotKey.log` names the program that was in the way. If that isn't enough to find the cause, set `save_pictures = on`: from then on, a picture of each monitor is saved in the `diagnostics` folder, beside `SuperHotKey.exe`, whenever it happens. It's off by default, because the pictures show whatever is on your screens. Turn it off again afterwards, and delete the folder.

---

## Keep awake

Stops the PC and the screens from going to sleep, e.g. during a long download or while reading.

| Shortcut | What it does |
|---|---|
| Caps+A | On or off |
| Caps+A+H | On for 30 minutes |
| Caps+A+1 | On for 1 hour |
| Caps+A+2 | On for 2 hours |

While it's on, the tray icon has an amber dot. With a timer, the tray menu shows when it ends ("Keep awake (until 15:30)"), and it switches itself off then.

**Screens off while the PC works: Caps+Z.** For a long download, a render or music with dark screens. Let go of the keys and the mouse, and the screens go off about half a second later. You don't need Caps+A as well.

- Press a key or move the mouse to turn the screens on.
- Some wireless mice wake the screens by themselves, about 5 minutes after you last used them. The screens then go off again after about 5 seconds.
- The PC won't go to sleep by itself until you've used it again for about 20 seconds. So if the mouse only gets knocked, the work goes on.

---

## Snippets

Type a short trigger and SuperHotKey replaces it with longer text. **;date** becomes today's date (e.g. 21-12-2026).

Add your own in the `[snippets]` section of `keys.ini`:

```ini
[snippets]
";date"  = {date:dd-MM-yyyy}
";mail"  = you@example.com
";addr"  = 12 Example Road{enter}Example Town
```

`{enter}` presses Enter. `{date:...}` can show the date and time in any layout, e.g. `{date:dd MMM yyyy}` gives 21 Dec 2026 and `{date:HH:mm}` gives 15:30. Start triggers with `;` so they don't go off while you type normally.

---

## Reference lists

| Shortcut | List |
|---|---|
| Caps+F | Fn keys Shortcuts: a keyboard's Fn-key combinations (lighting, Bluetooth, ScrollLock, …) |
| Caps+/ | Windows' own handy shortcuts |

The Fn list that comes with SuperHotKey is for one particular keyboard: replace it with your own keyboard's, in the `[list: Fn keys Shortcuts]` section of `keys.ini`.

Both are also in the tray menu. You can add your own lists to `keys.ini`, see [Changing your shortcuts](#changing-your-shortcuts).

---

## Daily stats

> **Privacy:** the sequence of the keys you press is **never recorded**, and all counting is **off by default**. Nothing is counted until you turn it on yourself.

How far did your mouse pointer travel today? **Caps+U** shows it, for today, each of the last 7 days, and in total:

- **Pointer travelled**, in metres, worked out from the real size of your monitors.
- **Keys pressed.** A key you hold down counts once.
- **Eye breaks** taken, and skipped.

It's off until you turn it on: in `keys.ini`, under `[settings]`, set `daily_stats = on`, then choose **Reload settings**.

**Which key do you press most?** Set `daily_stats = keys` instead, and each key gets a count of its own too. **Caps+Shift+U** shows the total of all keys, then the 40 most pressed: for each, today's count and the total.

**It only counts.** Neither the sequence nor the time of what you type is recorded: only a number for each key, such as "E: 412 today". (Every key press counts, also in a password box.) The numbers stay on your PC, beside `SuperHotKey.exe`: `daily-stats.csv`, and `key-counts.csv` for the keys. Both open in Excel; close them there again, as SuperHotKey can't save to a file that Excel has open. To start again from zero, exit SuperHotKey and delete them.

---

## Changing your shortcuts

Everything lives in one file, **keys.ini**. Open it from tray > **Open settings (keys.ini)**. It opens in Notepad.

1. Change or add a line, then save.
2. Right-click the tray icon and choose **Reload settings**.
3. If a line has a mistake, a message lists it with its line number. All the other lines keep working.

A shortcut line looks like this:

```ini
Win+N   = run   notepad.exe   ; Notepad
```

The keys go on the left of `=`, then what to do. Text after ` ;` is what the shortcut list shows. Lines starting with `;` are notes and are ignored.

**Keys you can use:** Ctrl, Shift, Alt, Win and Caps (CapsLock held), joined with `+`, plus a key: letters, numbers, F1–F24, arrows, `Space`, `Enter`, `Esc`, `` ` ``, and so on. The full list is in [README.md](README.md).

**Some useful things a shortcut can do:**

| Write | It does |
|---|---|
| `run "C:\path\program.exe"` | Starts a program, file, folder or web address |
| `app notepad "notepad.exe"` | Brings an app to the front, or starts it |
| `send Ctrl+Shift+Esc` | Presses a key combination |
| `type Hello` | Types text |
| `remap Left` | Acts as another key (here: ←) |
| `brightness +5` | Brighter by 5% |
| `eye_break` | Starts an eye break |
| `snap 10 0 80 100` | Puts the window in a place of your own, in percent of the screen |
| `keep_awake 30` | Keeps the PC awake for 30 minutes |
| `note Ideas` | Adds the selected text to `Ideas.txt` in Documents |
| `scene Work` | Runs a scene |

**Example: putting Win+C to use.** In `keys.ini`, find the line starting `; Win+C`. Remove the `;`, then fill in the program. For Notepad++ that would be:

```ini
Win+C = app notepad++ "C:\Program Files\Notepad++\notepad++.exe"   ; Notepad++
```

The first name is the program's file name without `.exe`, as shown in Task Manager > Details.

**Shortcuts for one app only:** put them under a heading with the app's name, e.g. `[keys: notepad]`. They work only while that app is in front.

**Your own list:** add a `[list: My notes]` section with lines like `Ctrl+K = Insert link`. Then show it with a shortcut such as `Caps+Y = show_list My notes`.

---

## Privacy

- **The sequence of the keys you press is never recorded**, whatever you turn on.
- **Counting keys is off by default.** If you turn it on, only numbers are kept: how many keys, or how often each one ([Daily stats](#daily-stats)).
- **The log**, `SuperHotKey.log`, lists problems and which of SuperHotKey's own shortcuts ran, with the time. It never contains what you type.
- **Screenshots** are taken only when you press **Caps+P**. One setting can change that, `save_pictures` for [eye breaks](#eye-breaks), and it's **off by default**.
- **Everything stays on your PC.** SuperHotKey doesn't connect to the internet. (Caps+G opens your browser, which does.)

---

## Good to know

- **Admin windows:** Windows doesn't let shortcuts reach windows running as administrator (e.g. Task Manager or an admin terminal) while they're in front. That's a Windows safety rule. Your shortcuts work again as soon as another window is in front.
- **Your clipboard is safe:** the case menu, paste options, quick notes and Google search borrow the clipboard for a moment and then put your original back. Those temporary contents stay out of Windows' clipboard history (Win+V).
- **Keyboards without ScrollLock:** many compact keyboards have ScrollLock on an Fn combination (see Caps+F); or simply use **Win+NumLock** to pause.

---

## Something not right?

| Problem | Try this |
|---|---|
| No shortcuts work | Is the tray icon grey? Press Win+NumLock to resume. No icon at all? Start `SuperHotKey.exe` again. |
| Shortcuts don't work in one window | That window is probably running as administrator ([Good to know](#good-to-know)). |
| A change in keys.ini does nothing | Choose **Reload settings** from the tray menu; check the message for line numbers. |
| A message about an *unknown setting* in keys.ini | Your `keys.ini` is newer than the program: exit SuperHotKey, run `build.bat` and start it again. Or the setting's name has a typing mistake. |
| Colours keep jumping back | Another screen-tint app or Windows' Night light is running at the same time; turn one of them off. |
| A monitor won't wake after Caps+O | Press Caps+O again and wait a few seconds; if it stays dark, use the monitor's power button. |
| Brightness doesn't change | The monitor's DDC/CI setting may be off in its own on-screen menu; turn it on there. |
| A window is lost off screen | Press **Caps+R**. |
| Maximised windows cover the taskbar | Turn on tray > **Displays** > **Keep windows off the taskbar**. |
| An app doesn't open where its rule says | It may run as administrator, or be a Store app such as Calculator: those can't be placed. A window that was already open stays where it is. |
| Caps+U shows only a message | Daily stats are off until you turn them on ([Daily stats](#daily-stats)). |
| `build.bat` says the build failed | SuperHotKey is still running: choose **Exit** from the tray icon first. |
| Something else | Look at `SuperHotKey.log` in the SuperHotKey folder. It lists problems and which shortcuts ran (never what you type). |
