# Changelog

All notable changes, at the highest level. Versions follow the GitHub Release
tags; packages publish to NuGet.org and GitHub Packages on each release.

## [2.1.0]  -  2026-06-07

Protocol realignment to the **real** Yaesu FT-891 CAT spec. The 2.0.0 frame
layouts were validated only against the project's own simulator and diverged
from the radio on ~17 commands, which is why apps saw permanent `IF;`
timeouts, a red wall in function tests, and needed enormous serial timeouts.
Every frame is now aligned to the official **FT-891 CAT Operation Reference
Book (1909-C)**, cross-checked against Hamlib.  **Several API signatures
changed shape  -  see the CHANGED list before upgrading.**

- **CHANGED:** Engine reads replies to the `;` terminator instead of counting
  bytes  -  wrong-length stalls are impossible by construction, and the
  variable-length `KM` reply now works
- **FIXED:** `IF`/`OI`/`MR` are 28-byte frames (channel @2, frequency @5,
  mode @21)  -  not the invented 34/30-byte layouts; `GetRadioInfoAsync` and
  `RadioMonitor` no longer time out on every poll (the cause of the
  "needs a 1500 ms timeout" symptom)
- **FIXED:** TX state has no flag inside `IF`  -  `IsTransmittingAsync` now
  reads `TX;`; `GetRadioInfoAsync` composes `IF;` + `TX;` + `ST;`
- **FIXED:** Timeout errors report the true partial byte count (previously
  always "0/N" because `SerialPort.Read` throws instead of returning 0)
- **ADDED:** `?;` (command rejected) is recognised, retried like a timeout,
  and surfaced as a descriptive `FT891Exception`
- **ADDED:** `PlayKeyerMemoryAsync` (`KY6;`-`KYA;`); `SendCwAsync` now goes
  through keyer memory 1 (the FT-891 has no free-text keying command)
- **CHANGED:** `GetRfAttenuatorAsync`/`Set` are now `bool` (single fixed stage,
  `RA0...;`); monitor level uses `ML1...;`; CTCSS tone number is 3-digit
- **CHANGED:** `GetOffsetAsync`/`SetOffsetAsync` -> `GetRepeaterShiftAsync`/
  `SetRepeaterShiftAsync` with a `RepeaterShift` enum (the radio reports a
  direction, not a 9-digit offset)
- **CHANGED:** `GetDimmerAsync`/`SetDimmerAsync` use a `DimmerSettings` record  -
  the real `DA` frame carries four 2-digit fields
- **CHANGED:** Contour is on/off + frequency via `CO00;`/`CO01;` (no "bias");
  manual notch reads/writes via `BP00;`/`BP01;`; speech-processor level is a
  single value; clarifier reads from `IF` and sets via `RT`/`RC`/`RU`/`RD`
  (the FT-891 has no `CF` command)
- **CHANGED:** `FT891Ranges` corrected to the manual  -  RF gain 0-30, mic gain
  0-100, squelch 0-100, monitor 0-100, notch 1-320, delays 30-3000 ms
- **CHANGED:** Memory writes (`MW`/`MT`) build the full 28/41-byte grids; the
  `MT` tag is 12 characters
- **CHANGED:** Simulator emits the real 1909-C frames and answers `?;` to
  rejected commands; tests now validate against the manual's grids, not the
  code's own assumptions

## [2.0.0]  -  2026-06-06

- **ADDED:** One exception type for everything  -  `FT891Exception`, with the original error preserved as `InnerException`
- **ADDED:** Full support for CancellationTokens on every async method
- **ADDED:** Opt-in automatic retry on timeouts (`TimeoutRetryCount`)
- **ADDED:** Wire tracing  -  `LastCommand` / `LastResponse` / `LastResponseBytes()` plus `FrameSent` / `FrameReceived` events
- **ADDED:** `RadioMonitor`  -  background polling with change events (`FrequencyChanged`, `ModeChanged`, `SMeterChanged`, ...) for UI and event-driven apps
- **ADDED:** `KeyingPort`  -  PTT / CW keying over the FT-891's second USB COM port (RTS/DTR lines)
- **ADDED:** Frequency formatting and parsing helpers  -  `hz.ToFormattedString()` ("14.250.000"), MHz/kHz strings, `TryParseFrequency`
- **ADDED:** Public value ranges with clamp helpers (`FT891Ranges`)
- **ADDED:** Meter scaling helpers (`MeterScale`  -  S-units, watts, SWR)
- **ADDED:** One-line summaries on `RadioInfo` / `MeterReading` (`ToFormattedString()`)
- **ADDED:** Full XML documentation  -  IntelliSense ships in the NuGet package
- **CHANGED:** Blocking serial I/O moved off the caller's thread  -  an unresponsive radio never freezes a UI
- **CHANGED:** Setters clamp through the public `FT891Ranges`  -  the limits live in one place
- **CHANGED:** **BREAKING**  -  raw `TimeoutException` / `InvalidOperationException` / `FormatException` no longer escape the library; catch `FT891Exception` instead
- **REMOVED:** Stray pre-refactor `FT891Cat.cs` at the repository root

## [1.2.1]  -  DEPRECATED, use 2.0.0

- **ADDED:** Self-pacing engine  -  configurable inter-command delay so command bursts can't outrun the radio
- **ADDED:** `InitializeLibraryAsync`  -  measures the attached radio and calibrates the pacing automatically
- **ADDED:** `RunDiagnosticAsync`  -  PASS/FAIL sweep of every read command

## [1.2.0]  -  DEPRECATED, use 2.0.0

- **ADDED:** FT891.Demo  -  interactive console playground (front panel, band scanner, waterfall, Morse decoder, spectrum heatmap)
- **ADDED:** Morse stack in the simulator  -  encoder, real-time decoder, abbreviation expansion, CW beacon
- **CHANGED:** Packages now publish to NuGet.org as well as GitHub Packages

## [1.0.0]  -  DEPRECATED, use 2.0.0

- **ADDED:** FT891.Core  -  the CAT client (`ICatInterface` / `FT891Cat`), count-driven protocol engine, `CatSpec` command table, serial + TCP transports
- **ADDED:** FT891.Simulator  -  a virtual FT-891 over TCP for hardware-free development
- **ADDED:** FT891.Tests  -  xUnit suite: command table, wire formats, parsing, clamping, loopback integration
- **ADDED:** CI (Windows, net48) and the GitHub Packages publish workflow
