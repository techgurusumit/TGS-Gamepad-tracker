# TGS Gamepad Tracker

A Windows desktop application for automatic game-controller detection, live input visualization, and customizable gaming overlays.

## Planned capabilities

- Automatic controller discovery for XInput and HID-compatible devices.
- USB and Bluetooth controller support where exposed by Windows.
- Live buttons, triggers, D-pad, and analog-stick visualization.
- Multiple-controller display and selected-controller modes.
- Independent visual themes (Xbox, PlayStation, minimal, neon, and custom layouts).
- Always-on-top, borderless, transparent, resizable, repositionable overlays.
- Background, opacity, and layout customization.
- OBS-friendly transparent overlay window.
- Persistent local settings and reconnect handling.

## Technology direction

The project will target a supported .NET LTS release and Windows desktop APIs. Controller input will be abstracted behind device providers so XInput and HID support can evolve independently. UI and overlay rendering will be kept separate from device discovery and input normalization.

## Development status

Repository initialized. Application implementation and hardware validation are pending.

## Build

Build instructions will be added with the first application project files.
