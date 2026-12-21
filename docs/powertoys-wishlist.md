# SuperHotKey wishlist: ideas from PowerToys

For each item, put an `x` in the box if you want it (`- [x] I want this`), and write any ideas after **Comments:** (more lines are fine). Then save the file and tell me it's ready.

**Effort:** Easy = an afternoon or less · Medium = a day or two · Hard = a project of its own. All of these would run with your normal rights unless the item says otherwise.

---

## Extensions of things SuperHotKey already does

### Always On Top: coloured border (Medium)
Caps+T already pins a window. This would add a coloured border around pinned windows, so you can see which ones are pinned.
- [x] I want this
- **Comments:**

### Awake: timers (Easy)
Caps+A already keeps the PC awake. This would add "keep awake for 30 min / 1 h / 2 h, then stop", from the tray menu or a hotkey.
- [x] I want this
- **Comments:** We can add timers like Caps+A+H: 30min, Caps+A+1: 1 hr, Caps+A+2: 2 hrs, etc

### Keyboard Manager: app-only shortcuts (Easy–Medium)
Shortcuts that work only when a particular app is in front (e.g. only in Chrome), and do nothing or their normal thing elsewhere.
- [x] I want this
- **Comments:**

### Advanced Paste: more paste formats (Easy)
Caps+V already pastes plain text. This would add more choices, e.g. a small menu: plain, trimmed, all on one line, UPPERCASE / lowercase, as a Markdown list, as JSON text. (No AI: that needs a paid API key and internet.)
- [x] I want this
- **Comments:** add more choices but no AI

---

## Quick wins (Easy)

### Window Hopper
One hotkey cycles through the windows of the app in front (e.g. all your Chrome windows), whatever the app.
- [x] I want this
- **Comments:**

### Shortcut Guide (Windows shortcuts list)
A hotkey shows a list of Windows' own useful shortcuts, the same way Caps+F shows the keyboard's Fn keys.
- [x] I want this
- **Comments:**

### Light Switch
A hotkey toggles Windows between dark and light mode. Optionally: switch automatically at set times (Easy–Medium).
- [ ] I want this
- **Comments:**

### Color Picker (basic)
A hotkey copies the colour of the pixel under the mouse pointer, e.g. `#2563EB`. A version with a magnifier is Medium.
- [x] I want this
- **Comments:**

---

## Feasible, more work (Medium)

### PowerDisplay: monitor brightness hotkeys
Hotkeys to change your external monitors' brightness (and maybe contrast). Works only if the monitors support DDC/CI; we'd check that first.
- [x] I want this
- **Comments:**

### FancyZones lite: snap hotkeys
Hotkeys to put the active window in the left/right half, a third, a corner, or a grid cell you define in `keys.ini`. (The full drag-to-zone editor would be Hard; Windows 11 Snap layouts already cover some of this.)
- [ ] I want this
- **Comments:**

### Workspaces
One hotkey opens a set of apps and places their windows where you want them (e.g. a "work" or "coding" layout).
- [x] I want this
- **Comments:**

### File Locksmith
Select a file in Explorer, press a hotkey, and see which programs are keeping it locked ("file in use").
- [ ] I want this
- **Comments:**

### New+ (file from template)
A hotkey in Explorer creates a new file from one of your templates in the folder you're looking at.
- [ ] I want this
- **Comments:**

### Find My Mouse
A hotkey shows a spotlight around the mouse pointer, to find it on a big or multi-monitor desktop.
- [ ] I want this
- **Comments:**

### Mouse Crosshairs
A hotkey shows crosshair lines through the mouse pointer, across the screen.
- [ ] I want this
- **Comments:**

### Mouse Highlighter
Shows a circle wherever you click (useful for screen sharing). Needs a mouse hook (see note below).
- [ ] I want this
- **Comments:**

### CursorWrap
The mouse pointer wraps around: off the right edge, back in at the left. Needs a mouse hook (see note below).
- [ ] I want this
- **Comments:**

### Grab And Move
Hold a key (e.g. Alt) and drag anywhere inside a window to move it; another key to resize. Needs a mouse hook (see note below).
- [ ] I want this
- **Comments:**

### Auto Hide Cursor
Hides the mouse pointer while you type. Risk: if SuperHotKey crashed mid-hide, the pointer could stay hidden until it's restarted.
- [ ] I want this
- **Comments:**

### Quick Accent
Hold a letter and press a key to pick an accented version (é, ü, ñ…). Letter keys must wait briefly to see if you're holding them, so typing can feel a little laggy. Snippets may be enough instead.
- [ ] I want this
- **Comments:**

### Image Resizer
Resize selected images from Explorer (with a hotkey or right-click) to set sizes.
- [ ] I want this
- **Comments:**

> **Note on mouse hooks:** so far SuperHotKey only watches the keyboard. A mouse hook sees every mouse movement too, so a bug or a slow moment in SuperHotKey could make the mouse stutter. It's doable and common, but it's a design change worth deciding once, for all the mouse items together.

---

## Hard (probably not worth building into SuperHotKey)

### PowerToys Run / Command Palette (launcher)
A search box to launch apps, files and commands. A simple version, "type to run one of your `keys.ini` actions", would be Medium.
- [ ] I want this
- **Comments:**

### Text Extractor (copy text from the screen with OCR)
Drag a box over any part of the screen to copy the text in it. Windows has built-in OCR, but using it from this compiler is fiddly.
- [ ] I want this
- **Comments:**

### ZoomIt (zoom, draw on screen, record)
Zoom is Medium, drawing is Medium, recording is Hard. Microsoft's free standalone ZoomIt already does all of it.
- [ ] I want this
- **Comments:**

### Crop And Lock
Make a small live window showing just part of another window.
- [ ] I want this
- **Comments:**

### Screen Ruler
Measure distances on screen in pixels.
- [ ] I want this
- **Comments:**

### PowerRename
Bulk-rename files with search/replace.
- [ ] I want this
- **Comments:**

---

## Not suitable (for reference)

- **Hosts File Editor:** writing the hosts file needs admin rights.
- **Environment Variables:** system variables need admin rights; it's an editor, not a hotkey.
- **Registry Preview:** a registry viewer/editor, no hotkey role.
- **File Explorer Add-ons, Peek:** these plug into Explorer and need an installed component. Free preview tools that do what Peek does already exist.
- **Mouse Without Borders:** networking between PCs; big and security-sensitive.
- **Command Not Found:** a PowerShell module, unrelated to SuperHotKey.

If you want any of these anyway, say so here:
- **Comments:**

---

## Your own ideas

Anything else you'd like SuperHotKey to do, PowerToys-related or not:
- **Comments:**
