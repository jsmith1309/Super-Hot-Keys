# SuperHotKey wishlist: multi-monitor features

For each item, put an `x` in the box if you want it (`- [x] I want this`), and write any ideas after **Comments:** (more lines are fine). Then save and tell me it's ready.

**Effort:** Easy = an afternoon or less · Medium = a day or two · Hard = a project of its own.
**Useful for you:** my estimate for *your* two monitors (below). Disagree freely.
**Seen in:** which of the reviewed tools has it. DF = DisplayFusion, DMT = Dual Monitor Tools, UM = UltraMon, AMM = Actual Multiple Monitors, MMT = NirSoft MultiMonitorTool, TT = Twinkle Tray, MON = Monitorian.

---

## Your setup (detected 2026-12-21)

| | Main (primary) | Second |
|---|---|---|
| Model | Monitor 1, 27" 4K | Monitor 2, 27" 1080p |
| As set up | 3840×2160 landscape, **150%** scaling | **portrait** 1080×1920, **100%** scaling, to the right |
| Brightness control from software (DDC/CI) | yes | yes |

What that means:
- **The mouse snags.** In pixels, the shared edge is only 1920 tall on the Monitor 2 side but 2160 on the Monitor 1 side, so the bottom strip of the Monitor 1's right edge leads nowhere. And because the screens are physically different sizes and orientations, the pointer jumps up or down when it crosses.
- **Windows change size between screens** (150% vs 100% scaling), and wide windows don't fit the portrait screen.
- **Both monitors accept brightness control**, so brightness hotkeys and sliders will work.

Is this right? Anything to add (e.g. what you use each screen for, which side the Monitor 2 physically sits on, whether you game)?
- **Comments:**

---

## How it would work (so it doesn't become clunky)

The tools you tried pile everything into big settings windows. My proposal for SuperHotKey:
- **Every feature is off until you add its line to `keys.ini`**, so nothing appears that you didn't choose.
- **Hotkeys first.** Plus at most a few ticks in the tray menu, no settings window.
- **Every action confirms itself** with the small on-screen message SuperHotKey already uses.
- **Anything that changes the display layout can be undone:** a 15-second "keep this?" countdown that reverts on its own, like Windows does.

Agree, or would you prefer something else (e.g. a small settings window)?
- **Comments:**

---

## Already in Windows 11 (no need to build; tell me if any doesn't work for you)

- **Move a window to the other monitor:** Win+Shift+← / →. (SuperHotKey also has Caps+M.)
- **Taskbar on both monitors:** Settings → Personalisation → Taskbar → Taskbar behaviours → "Show my taskbar on all displays", and choose where each window's button shows.
- **Different wallpaper per monitor:** Settings → Personalisation → Background, then right-click a picture → "Set for monitor 1/2".
- **Remember window positions when a monitor sleeps or is unplugged:** Settings → System → Display → Multiple displays → "Remember window locations based on monitor connection".
- **Easier pointer crossing:** Settings → System → Display → Multiple displays → "Ease cursor movement between displays". This helps a little with the snagging, but not with the jump.
- **Scroll the window under the mouse without clicking it:** already on by default (Settings → Bluetooth & devices → Mouse).
- **Snip one area or screen:** Win+Shift+S.
- **Duplicate / extend / second screen only:** Win+P.

- **Comments:**

---

## Mouse between monitors

### Smooth crossing (no snagging, no jump) · Medium · Useful for you: **High**
When the pointer crosses between the screens, SuperHotKey maps its position by physical size instead of pixels. The pointer then enters the other screen level with where it left, and it can cross anywhere along the edge, including the bottom strip that leads nowhere today. Needs a mouse hook (see note at the end).
*Seen in:* DF ("no snagging on unaligned edges")
- [x] I want this
- **Comments:**

### Jump the pointer to the other monitor · Easy · Useful for you: Medium
A hotkey moves the pointer to the same relative spot on the other screen (or its centre), instead of dragging it across.
*Seen in:* (common in launchers; DF functions)
- [x] I want this
- **Comments:**

### Sticky edge · Medium · Useful for you: Medium
The pointer stops briefly at the edge between monitors, so you don't overshoot (e.g. to a scrollbar or a window's close button at the edge). Push a little further, or hold a key, to cross. Needs a mouse hook.
*Seen in:* DMT (Cursor)
- [x] I want this
- **Comments:**

### Lock the pointer to one monitor · Easy–Medium · Useful for you: Low–Medium
A toggle hotkey keeps the pointer on the current screen (games, full-screen charts). Windows sometimes releases such a lock when you switch windows, so SuperHotKey would re-apply it.
*Seen in:* DMT (Cursor), AMM (Lock Mouse for games)
- [x] I want this
- **Comments:**

---

## Moving and arranging windows

### Swap the two screens' windows · Easy–Medium · Useful for you: Medium–High
One hotkey swaps the active window with the top window on the other screen. A second option rotates *all* windows to the other screen and back. Sizes are adapted to each screen: wide windows fit on the portrait screen, tall ones on the main one.
*Seen in:* DMT (Swap Screen: rotate contents)
- [x] I want this
- **Comments:**

### Stretch a window across both monitors · Easy · Useful for you: Low–Medium
Hotkey to make one window cover both screens (e.g. a very wide chart). With a 4K landscape plus a 1080p portrait screen, the result is an odd shape, so it's less useful for you than for matched monitors.
*Seen in:* UM, AMM
- [ ] I want this
- **Comments:**

### Minimise everything on one monitor · Easy · Useful for you: Medium
A hotkey minimises all windows on the screen under the mouse (or the active one); press again to bring them back. Like Win+D, but for one screen.
*Seen in:* DMT (Swap Screen)
- [x] I want this
- **Comments:**

### Rescue lost windows · Easy · Useful for you: Medium–High
A hotkey moves every window that is off-screen or partly off-screen back onto a visible monitor (this happens after a monitor sleeps, disconnects or changes resolution). Optionally: move all windows to the main monitor.
*Seen in:* MMT ("move all windows to primary")
- [x] I want this
- **Comments:**

### Window layouts: save and restore · Medium · Useful for you: **High**
Hotkey 1 saves where every window is. Hotkey 2 puts them all back: after a reboot of apps, monitor sleep, or a game that changed the resolution. Several named layouts are possible (e.g. "work", "evening").
*Seen in:* DF (window position profiles)
- [x] I want this
- **Comments:**

### Rules: an app always opens on a given monitor · Medium · Useful for you: Medium–High
In `keys.ini`, e.g. "a chat app always on Monitor 2, top half". When the app's window appears, SuperHotKey moves it there. No hotkey needed.
*Seen in:* DF (triggers), DMT (Launcher positions)
- [x] I want this
- **Comments:**

### Snap positions per monitor · Medium · Useful for you: **High**
Hotkeys that place the active window in a slot, e.g. on the portrait Monitor 2: top half, bottom half, top third; on the 4K: left/right half, thirds, a centred size. The slots are defined in `keys.ini`. (Same idea as "FancyZones lite" in the PowerToys wishlist; tick it in one place.)
*Seen in:* AMM (Desktop Divider), DF (window snapping), PowerToys (FancyZones)
- [x] I want this
- **Comments:**

### Title-bar buttons · Hard · Useful for you: Low
Extra buttons drawn on every window's title bar (e.g. "move to other monitor"). This draws on top of other programs' windows, which is fragile and a common source of the bugginess you've seen. I'd recommend hotkeys instead.
*Seen in:* DF, AMM
- [ ] I want this
- **Comments:**

---

## Monitor controls

### Brightness hotkeys and sliders · Medium · Useful for you: **High**
Hotkeys for brightness up/down: each monitor, or both together. Plus a small slider popup from the tray. Your Monitor 1 and Monitor 2 both answered the brightness test. Optional: keep both at a matching perceived brightness, and contrast control.
*Seen in:* TT, MON, DF
- [x] I want this
- **Comments:**

### Brightness by time of day · Easy (once the above exists) · Useful for you: Medium
E.g. 70% by day, 35% after 9 pm, changing gradually.
*Seen in:* TT
- [x] I want this
- **Comments:**

### Turn one monitor off / on · Easy–Medium · Useful for you: Medium
A hotkey puts one monitor to sleep (e.g. the Monitor 2 while gaming or watching a film) and wakes it again. Uses the same monitor control as brightness. Some monitors won't wake that way and need their power button; we'd test yours first.
*Seen in:* MMT, TT
- [x] I want this
- **Comments:**

### Dim the monitor you're not using · Easy–Medium · Useful for you: Medium
Darkens the other screen (adjustable, e.g. 50%) while you work on one; it lights up again when the mouse goes there. Done with a see-through overlay, not the monitor's brightness, so it's instant.
*Seen in:* DF (monitor fading)
- [x] I want this
- **Comments:**

### Switch the main (primary) monitor / disable one in Windows · Medium · Useful for you: Low–Medium
A hotkey makes the Monitor 2 the primary display, or detaches it from the desktop entirely (as Win+P "PC screen only" does, but for a chosen monitor). Always with the 15-second "keep this?" safety countdown.
*Seen in:* MMT
- [x] I want this
- **Comments:**

### Display profiles · Medium–Hard · Useful for you: Low
Save and switch whole setups: which monitors are on, resolution, scaling, orientation, primary. Mainly useful if you change setups often (e.g. a TV for films, or turning the Monitor 2 landscape now and then).
*Seen in:* MMT, DF, AMM
- [ ] I want this
- **Comments:**

### Monitor info list · Easy · Useful for you: Low–Medium
A tray list (like the shortcut list) showing each monitor: model, resolution, scaling, orientation, brightness. Handy for checking at a glance.
*Seen in:* MMT, DMT (General)
- [ ] I want this
- **Comments:**

---

## Screens and pictures

### Screenshot of one monitor · Easy · Useful for you: Medium
A hotkey copies the whole screen under the mouse to the clipboard (and/or saves it to a folder). Win+Shift+S can do it too, but in more steps.
*Seen in:* DF functions
- [x] I want this
- **Comments:**

### Mirror a window or area onto the other monitor · Medium · Useful for you: Low
A live copy of one window (or part of the screen) on the other monitor, e.g. to keep an eye on a chart while it's covered.
*Seen in:* UM, AMM, DMT (Snap)
- [ ] I want this
- **Comments:**

### Alt+Tab per monitor · Medium (a separate switcher) / Hard (replacing Alt+Tab) · Useful for you: Medium
A switcher that lists only the windows on the current monitor. I'd add it as a separate hotkey rather than replace Windows' Alt+Tab.
*Seen in:* DF
- [x] I want this
- **Comments:**

---

## Not recommended (for reference)

- **A taskbar per monitor, wallpaper per monitor:** Windows 11 already does both (see above).
- **Multi-monitor screen savers:** little use on modern monitors. Monitor sleep, or "turn one monitor off", serves the purpose better.
- **Splitting a monitor into virtual monitors (with taskbars):** heavy and fragile. "Snap positions" gives you the useful part.
- **Remote control from a phone:** needs networking and security work for little gain.
- **Triggers and scripting engines:** powerful but confusing, the opposite of what you're after. The "Rules" item covers the common case.

If you want any of these anyway, say so here:
- **Comments:**

---

> **Note on mouse hooks:** smooth crossing and sticky edges need SuperHotKey to watch the mouse, as do some PowerToys items. A bug or slow moment in a mouse hook can make the pointer stutter, so it'd get the same care as the keyboard hook (its own thread, doing nothing slow). Decide once, here or in the PowerToys wishlist.

## Your own ideas or annoyances

What bothers you most about using two monitors today? Even one sentence helps me prioritise.
- **Comments:**
- 1. I want to use wallpaper slideshow on both monitors with both monitors using separate folders for images.
- 2. I want to be able to independently set brightness for each monitor (check is monitors support it).

---

Sources reviewed (2026-12-21): [DisplayFusion features](https://www.displayfusion.com/Features/) · [Dual Monitor Tools](https://dualmonitortool.sourceforge.net/) · [UltraMon](https://www.realtimesoft.com/ultramon/) · [Actual Multiple Monitors](https://www.actualtools.com/multiplemonitors/) · [NirSoft MultiMonitorTool](https://www.nirsoft.net/utils/multi_monitor_tool.html) · [Twinkle Tray](https://twinkletray.com/) · [Monitorian](https://github.com/emoacht/Monitorian)
