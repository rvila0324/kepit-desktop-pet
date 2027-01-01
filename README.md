# Kepit, the desktop crab

![How Kepit came to be: from a rejected first crab to a mango mochi](promo/kepit-promo.gif)

A small, squishy mochi crab that lives on your desktop and reacts to Claude Code.
![Every Kepit pose and outfit](preview.png)

## Get it

**Windows 10 or 11:** unzip `Kepit-windows.zip` from the Releases page and double-click `Kepit.exe`. Nothing to install.
The app is unsigned, so Windows SmartScreen may warn you the first time.

**macOS 14 or later (new, needs testers):** `Kepit-mac-apple-silicon.zip` is for M-series Macs, `Kepit-mac-intel.zip` for Intel ones.
Unzip, move Kepit to Applications and open it. It isn't notarised by Apple, so the first time you'll need
System Settings > Privacy & Security > Open Anyway.

**Linux, 64-bit Intel/AMD:** `tar -xzf Kepit-linux-x64.tar.gz`, then run `Kepit/Kepit`.
It needs X11 or XWayland. A see-through background and staying on top depend on your desktop.

The Mac and Linux files are on the Releases page once a release includes them.

### Build it yourself

- Windows: run `build.cmd`, which uses the C# compiler that comes with Windows.
- Mac and Linux: install the .NET 10 SDK, then `dotnet publish cross -c Release -r osx-arm64 -o out`
  (or `osx-x64`, `linux-x64`). `.github/workflows/build.yml` shows the full packaging steps.

Kepit is an unofficial fan project, not made or endorsed by Anthropic.

## What it does

| What Claude Code is doing | What Kepit does |
|---|---|
| Thinking or writing a reply | Thought bubble |
| Editing files | Types on a laptop |
| Running commands or other tools | Hammers |
| Running a build (npm, make, dotnet, cargo and so on) | Chef's hat and a bubbling pot |
| Reading or searching files | Magnifying glass |
| Searching or reading the web | Surfs |
| Asking you something | Waves with a "!" |
| Just compacted the session | Sorts papers into a neat pile (8 seconds) |
| Using subagents | Baby crabs join in, up to three |
| Finished | Jumps with confetti (10 seconds) |
| Quiet for 5 minutes | Sleeps |

- Drag to move, click to poke, double-click to open Claude, right-click for the menu.
- Lost it off-screen? Tray icon > Bring Kepit back puts it in the bottom right corner.
- Right-click > Give a snack. Shake it while dragging and it gets dizzy. Between midnight and 5 am it yawns now and then.
- **Levels:** a finished task of a minute or more earns 10 points, and the first three snacks a day earn 2 each.
  Levels 2 to 6 unlock headphones, a straw hat, a pirate hat, a wizard hat and a crown. The festive outfits are free for everyone.
- **Dressing up:** on "Auto (by date)" Kepit changes for festivals by itself, and flies a "Happy New Year" flag in drifting confetti from 31 December to 5 January.
- **Daily recap:** the first time Claude works on a new day, the label sums up the last one. Today's total is under Level in the right-click menu.
  Only tasks that finish while Kepit is running count.
- **Quiet:** "Hide for an hour" is in both menus, and "Bring Kepit back" ends it early, right where Kepit was. On Mac and Linux, opening Kepit again does too.
  On Windows, "Hide during full-screen apps" is off until you switch it on.
- **Sounds** are off until you switch them on: a chime when Claude needs you, another when it finishes.
- With several sessions open, "needs you" wins, then whichever is working.
  If one finishes while another works, Kepit celebrates for 3 seconds and gets back to it.
- The label shows how long a task has taken, from one minute. With several sessions open,
  "needs you!" and "all done!" also name the project.

## How it knows

It reads the end of the session logs in `.claude/projects` in your home folder once a second.
It uses only the event type, tool name, time and project folder name (or the Git repository around it), and checks whether a command is a build. It never sends anything or writes there.
Points and today's totals are a few numbers in `progress.txt`, in `%APPDATA%\Kepit` on Windows, `~/Library/Application Support/Kepit` on a Mac
and `~/.config/Kepit` on Linux. Delete it to start again.
That log format is internal to Claude Code, so an update could change it; the place to fix is `Monitor.cs`.

Limits: normal Claude chats leave no local log, so only Claude Code activity shows.
Approval prompts are not logged either: a file edit pending over 25 seconds is guessed to be one,
but a command waiting for approval looks the same as a command running.
Compacting is logged only once it is over, so the paper sorting starts then.

## Changing it

Art and festival dates are in `Crab.cs` (lunar dates listed through 2028; Raya can shift by a day).
Both versions share `Crab.cs` and `Monitor.cs`; the window is `App.cs` on Windows and `cross/Program.cs` elsewhere.
Quit Kepit, build it, start it again. `Kepit.exe --sheet out.png` draws every pose.

## Licence

[MIT](LICENSE)
