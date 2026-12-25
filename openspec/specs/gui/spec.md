# gui Specification

## Purpose
Native desktop frontend (Avalonia) over the session thread; not browser-based.

## Requirements

### Requirement: Display
The GUI SHALL show the framebuffer scaled with nearest-neighbour or optional smoothing, with border and aspect options and full screen.

#### Scenario: Resize
- **WHEN** the window is resized
- **THEN** the screen scales and keeps its aspect ratio (unless disabled)

### Requirement: Panels
The GUI SHALL provide debugger panels (registers, disassembly, memory, breakpoints, trace), a tape panel, and a virtual keyboard, all driven by commands.

#### Scenario: Live edit
- **WHEN** a memory cell is edited in the memory panel while running
- **THEN** the machine sees the new value

### Requirement: File handling
The GUI SHALL open TAP/TZX/SNA/Z80 via dialog and drag-and-drop, and save snapshots, TAPs, screenshots and dumps.

#### Scenario: Drag and drop
- **WHEN** a TAP file is dropped onto the window
- **THEN** it is loaded into the tape deck (and auto-started if configured)

### Requirement: Cross-platform
The GUI SHALL build and run on Windows and Linux, and on macOS and Raspberry Pi ARM64 where practical.

#### Scenario: Windows and Linux CI
- **WHEN** CI builds the solution
- **THEN** both targets compile without platform-specific forks in core logic

### Requirement: Responsiveness
GUI interaction SHALL not block the emulation, and emulation SHALL not block the GUI.

#### Scenario: Slow UI frame
- **WHEN** a UI frame takes 100 ms
- **THEN** emulation timing is unaffected

### Requirement: Splash screen
The GUI SHALL show a splash window with an animated GIF while the configuration, ROMs and machine are loaded, then open the main window. The GIF SHALL be chosen at random from the
built-in set (GIF files included as app resources from `src/ZXmachina.App/assets/splash/`) combined with an optional user set (a `splash/` folder in the user config folder).
Only the chosen GIF SHALL be decoded. The splash SHALL be controlled by the `[ui]` settings `splash` (`random`, `off`, or a specific file name) and `splash_min_ms`.
Splash code lives only in the App project; the core and the CLI/headless modes SHALL NOT depend on it.

#### Scenario: Random choice
- **WHEN** the app starts with `splash = "random"` and several GIFs are available
- **THEN** one GIF is chosen at random from the combined built-in and user sets and plays in a borderless, centred window

#### Scenario: No immediate repeat
- **WHEN** more than one GIF is available and the previous run showed GIF A
- **THEN** the chosen GIF is not A (the last-shown file name is stored in a small state file in the user config folder)

#### Scenario: Minimum display time and skipping
- **WHEN** the splash is shown and loading finishes in less than `splash_min_ms` (default 1500)
- **THEN** the splash stays until `splash_min_ms` has elapsed, and a key press or click closes it earlier

#### Scenario: Bad GIF
- **WHEN** the chosen file is corrupt, unreadable, or exceeds the size or frame limits
- **THEN** another available GIF is tried, and if none can be shown the splash is skipped and the app starts normally

#### Scenario: Pinned or disabled
- **WHEN** `splash = "off"`, or `splash` names a specific available file
- **THEN** no splash is shown, or that file is always used

#### Scenario: Decode limits
- **WHEN** a GIF is decoded for the splash
- **THEN** decoding is capped (a few MB of file size and a couple of hundred frames) so startup cannot stall

#### Scenario: Frame timing
- **WHEN** the GIF plays
- **THEN** frames change according to the GIF's own frame delays (with a sane minimum delay) on a UI timer
