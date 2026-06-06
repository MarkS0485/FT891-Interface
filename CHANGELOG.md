# Changelog

All notable changes, at the highest level. Versions follow the GitHub Release
tags; packages publish to NuGet.org and GitHub Packages on each release.

## [2.0.0] — 2026-06-06

- **ADDED:** One exception type for everything — `FT891Exception`, with the original error preserved as `InnerException`
- **ADDED:** Full support for CancellationTokens on every async method
- **ADDED:** Opt-in automatic retry on timeouts (`TimeoutRetryCount`)
- **ADDED:** Wire tracing — `LastCommand` / `LastResponse` / `LastResponseBytes()` plus `FrameSent` / `FrameReceived` events
- **ADDED:** `RadioMonitor` — background polling with change events (`FrequencyChanged`, `ModeChanged`, `SMeterChanged`, …) for UI and event-driven apps
- **ADDED:** `KeyingPort` — PTT / CW keying over the FT-891's second USB COM port (RTS/DTR lines)
- **ADDED:** Frequency formatting and parsing helpers — `hz.ToFormattedString()` ("14.250.000"), MHz/kHz strings, `TryParseFrequency`
- **ADDED:** Public value ranges with clamp helpers (`FT891Ranges`)
- **ADDED:** Meter scaling helpers (`MeterScale` — S-units, watts, SWR)
- **ADDED:** One-line summaries on `RadioInfo` / `MeterReading` (`ToFormattedString()`)
- **ADDED:** Full XML documentation — IntelliSense ships in the NuGet package
- **CHANGED:** Blocking serial I/O moved off the caller's thread — an unresponsive radio never freezes a UI
- **CHANGED:** Setters clamp through the public `FT891Ranges` — the limits live in one place
- **CHANGED:** **BREAKING** — raw `TimeoutException` / `InvalidOperationException` / `FormatException` no longer escape the library; catch `FT891Exception` instead
- **REMOVED:** Stray pre-refactor `FT891Cat.cs` at the repository root

## [1.2.1] — DEPRECATED, use 2.0.0

- **ADDED:** Self-pacing engine — configurable inter-command delay so command bursts can't outrun the radio
- **ADDED:** `InitializeLibraryAsync` — measures the attached radio and calibrates the pacing automatically
- **ADDED:** `RunDiagnosticAsync` — PASS/FAIL sweep of every read command

## [1.2.0] — DEPRECATED, use 2.0.0

- **ADDED:** FT891.Demo — interactive console playground (front panel, band scanner, waterfall, Morse decoder, spectrum heatmap)
- **ADDED:** Morse stack in the simulator — encoder, real-time decoder, abbreviation expansion, CW beacon
- **CHANGED:** Packages now publish to NuGet.org as well as GitHub Packages

## [1.0.0] — DEPRECATED, use 2.0.0

- **ADDED:** FT891.Core — the CAT client (`ICatInterface` / `FT891Cat`), count-driven protocol engine, `CatSpec` command table, serial + TCP transports
- **ADDED:** FT891.Simulator — a virtual FT-891 over TCP for hardware-free development
- **ADDED:** FT891.Tests — xUnit suite: command table, wire formats, parsing, clamping, loopback integration
- **ADDED:** CI (Windows, net48) and the GitHub Packages publish workflow
