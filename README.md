[English](README.md) | [Русский](README_RU.md)

> **[Download Latest Installer (EXE Asset)](https://github.com/carbonumbrella/claw-ambilight/releases/download/v0.9.9/ClawAmbilight-Setup-0.9.9.0.exe)** | **[Release Notes & Files](https://github.com/carbonumbrella/claw-ambilight/releases)**

# MSI Claw Analog Stick Ambilight (ClawAmbilight)

[![release](https://img.shields.io/github/v/release/carbonumbrella/claw-ambilight?include_prereleases&label=release)](https://github.com/carbonumbrella/claw-ambilight/releases)

Dynamic screen reactive LED lighting for analog sticks and ABXY buttons on **MSI Claw 8 AI+** (and compatible models), functioning similarly to TV Ambilight systems.

## Compatibility

| Model | Generation | Status |
|---|---|---|
| Claw 8 AI+ (A2VM, Intel Lunar Lake) | Gen 2 | Verified, controller firmware 2.30+ |
| Claw 7 AI+ (A2VM, Intel Lunar Lake) | Gen 2 | Likely supported (same architecture) |
| Claw A1M (Intel Meteor Lake) | Gen 1 | Untested (profile memory addresses may differ) |
| Claw A8 (AMD Ryzen Z2 Extreme) | Gen 3 | Verified, supported since v0.9.5 |

The vendor lighting protocol is shared across the MSI Claw series. Profiles are written strictly to volatile controller RAM and reset on reboot, preventing any risk of hardware damage.

## Key Features

- **Screen-Reactive Ambilight:** Each quadrant of the screen dynamically illuminates its corresponding quadrant on the stick LED ring:
  left screen half maps to the left stick, right half maps to the right stick and ABXY cluster.
  Two distinct modes: **Ambient** (balanced, natural scene palette) and **Vibrant** (dominant scene color at maximum LED luminance).
- **Static Single Color:** Custom static color selection for left and right sticks, 16 million colors via color picker, plus a one-click **Joy-Con** preset (neon blue and red).
- **Buttons Only Mode:** Lights up only the ABXY buttons while disabling stick rings and skipping screen capture.
- **Dynamic Brightness:** Follows the physical display brightness automatically, or can be set to fixed manual percentage.
- **Resource Efficient:** Screen capture uses DXGI Desktop Duplication and mipmap downscaling on the GPU. The CPU receives only a lightweight 60x37 pixel buffer. CPU utilization is around 1.5% of a single core (near 0% on static scenes). Fully functional in exclusive fullscreen games.
- **Battery Friendly:** Automatically switches between normal, eco (10 FPS polling), or off when running on battery. Turns off automatically on lock screen, display sleep, or app exit.
- Lives in the system tray, installs without administrator privileges, and supports optional autostart.

> **In-Game FPS Note:** Screen-reactive modes continuously capture display frames. In heavy GPU-bound games, you can limit capture rate to 15 FPS or switch to Static or Buttons mode (which perform zero screen capture).

## Installation

Download `ClawAmbilight-Setup-<version>.exe` from [Releases](https://github.com/carbonumbrella/claw-ambilight/releases) and run the installer. The program installs into `%LOCALAPPDATA%\Programs\ClawAmbilight` without requiring Administrator rights. Requires .NET 10 Desktop Runtime (downloaded automatically if missing).

## Controls and Automation

- Left click on the tray icon opens settings, right click brings up quick options (toggle, mode, exit).
- CLI switches: `ClawAmbilight.exe --tray` (start minimized), `--quit` (clean exit with LEDs turned off).
- Configuration is stored in `%APPDATA%\ClawAmbilight\settings.json` and hot-reloaded instantly:

```json
{
  "enabled": true,
  "mode": "static",
  "staticLeft": "#0AB9E6",
  "staticRight": "#FF3C28",
  "brightnessSource": "display",
  "brightness": 100
}
```

Autostart is implemented via a Windows Task Scheduler logon task rather than standard Run registry keys, ensuring Ambilight activates even when the Claw boots directly into Xbox Full Screen Experience (FSE) mode.

## Voice Control Integration

Lighting can be controlled hands-free via [SaySo](https://github.com/carbonumbrella/sayso) voice commands: "ambilight red", "nintendo colors", "soft ambilight", "buttons only", "ambilight brightness 50", "turn off ambilight".

## Technical Architecture

LEDs are addressed directly via the vendor HID interface (`VID_0DB0&PID_1902&MI_00&COL02`): report `0x0F`, header `0x3C`, command `0x21` writing the profile to volatile controller RAM. Screen capture utilizes DXGI Desktop Duplication with GPU mipmap averaging, transmitting USB HID packets only when visual differences exceed deadzone thresholds.

## Building from Source

Requires .NET 10 SDK and Inno Setup 6. Run `build.cmd` to compile standalone binaries into `publish\fd` and the installer into `publish\installer`.

## License

MIT License, see [LICENSE](LICENSE).
