# Flick Macro

Run [`FlickMacro.exe`](FlickMacro.exe), set the distance and delay, turn on the **Flick Macro** checkbox, then press Space while a Roblox Player window is active. The defaults are 80 px and 100 ms. Distance can be set from 1 to 1000 px, and delay from 1 to 10000 ms.

The executable is a self-contained Windows x64 build. The C# project is in [`FlickMacro`](FlickMacro/).

## Wall Jump Macro

Run [`WallJumpMacro.exe`](WallJumpMacro.exe), set the delay between Shift taps, and enable the toggle. Close Roblox chat and focus the game before pressing E to start. Press E again to stop, or disable the toggle. While active, it refreshes A and Space key-down events every 40 ms, then taps Shift for 10 ms before waiting the selected delay. The delay range is 1 to 10000 ms, with a default of 100 ms. Disabling the toggle or closing the app releases the held keys. If chat is focused, the repeated A and Space events can appear as text.

The C# project is in [`WallJumpMacro`](WallJumpMacro/).
