# FT891.Tests

The test suite for the solution  -  **189 xUnit tests**, all green. It checks the
command table, spot-checks the exact bytes the client puts on the wire, verifies
the one-exception error contract (wrapping, retry, cancellation), exercises the
pacing/calibration engine and the meter-scaling helpers, and runs full set/get
round-trips against the [simulator](../FT891.Simulator/README.md) over a real
TCP loopback socket.

> Target framework: **net48** . References [FT891.Core](../FT891.Core/README.md)
> and [FT891.Simulator](../FT891.Simulator/README.md).
> Packages: `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.5, `Microsoft.NET.Test.Sdk` 18.6.0.

---

## Running

```bash
dotnet test FT891.sln
# or, just this project:
dotnet test FT891.Tests/FT891.Tests.csproj
```

Expected:

```
Passed!  - Failed: 0, Passed: 189, Skipped: 0, Total: 189
```

---

## What's covered

### `CatSpecTests.cs`  -  the command table

Validates the integrity of `CatSpec.ResponseLength`:

* the table isn't empty;
* **every command key maps to a positive length**;
* every length is at least 3 (room for the 2-char prefix + `;`);
* lookups are case-insensitive (`FA` == `fa`);
* every key is a 2-character alphabetic prefix.

### `ProtocolFormatTests.cs`  -  frame formatting

Uses [`CapturingTransport`](CapturingTransport.cs)  -  an in-memory `ICatTransport`
that records what the client writes and serves canned replies  -  so each test
asserts on the **literal bytes** `FT891Cat` builds, with no sockets involved.
Spot-checks include:

* frequency zero-padding -> `FA014250000;`, `FB007100000;`;
* mode as a single hex digit -> `MD03;`, `MD0C;`;
* TX-power clamping (5-100) and padding -> `PC025;`, `PC100;`, `PC005;`;
* signed fields -> IF-shift `IS01-0200;`, clarifier `CF01+0150;`;
* packed fields -> contour `CO0101000050;`, manual notch `BP010100;`;
* keyer memory padded to a 54-byte frame;
* read **queries** are well-formed and replies parse back (`MD0;`->mode, `FA;`->Hz).

### `ProtocolParseTests.cs`  -  reply parsing

The inverse of the format tests. Each test enqueues a canned reply of exactly the
`CatSpec` length on the capturing transport, calls a getter, and asserts **both
the outbound query and the parsed value**. Covers every parse shape:

* plain and selector-offset integers (`FB`->Hz, `PC`->W, `AG0`->level, `SM0`->S-meter);
* booleans at index `[2]` and `[3]` (`ST`, `PA`, `PS`, `BY`, `LK`);
* enums incl. the hex mode digit (`MD`, `GT`, `SC`, `BI`) and `OS` repeater shift;
* sign+magnitude (`IS` IF-shift, clarifier-from-`IF`) and the dual-query
  reads (`BP00`/`BP01` notch, `CO00`/`CO01` contour);
* the real 28-byte `IF`/`MR` status grids (plus the `TX;`/`ST;` follow-ups);
* strings (`ID`, variable-length keyer memory) and `RM` meter readings.

### `ClampingTests.cs`  -  range limiting

Confirms each setter clamps to the radio's documented limits (via `Num.Clamp`) and
pads to the right field width: key speed 4-60, NR 1-15, NB 0-10, AF 0-255, VOX
0-100, break-in delay 30-3000, CTCSS 0-49, speech level 0-100, manual-notch
1-320, keyer-memory slot 1-5 with 50-char message truncation, plus the `MW`
memory-write frame.

### `CatSpecConsistencyTests.cs`  -  the spec stays truthful

Pins that each declared `CatSpec.ResponseLength` equals the frame width
documented in the Yaesu 1909-C reference (sample frames written out
field-by-field per the manual's grids), including the 28-byte `IF`/`OI`/`MR`
invariant and the variable-length `KM` maximum.

### `SimulatorIntegrationTests.cs`  -  end-to-end over TCP

Each test boots a `SimulatorServer` on an **ephemeral port** (port 0) and
connects a real `FT891Cat` through `TcpCatTransport` on loopback  -  the same code
path a physical radio would use. A set/get round-trip is exercised for **every
command group**:

* VFO-A / VFO-B frequency, mode (theory over 5 modes), memory channel + memory read;
* power, TX power, split;
* all audio levels (AF/RF/Mic/Monitor/Squelch);
* RF attenuator, preamp, antenna tuner;
* AGC, NR (+level), NB (+level), auto notch, manual notch, IF-shift, bandwidth, contour;
* CW (speed, pitch, break-in, delay, spot, keyer, keyer memory);
* VOX, speech processor (+levels), clarifier;
* CTCSS (+number, +offset), scan, display/UI toggles;
* read-only telemetry  -  `IF` status, radio ID (`0650`), opposite-VFO info, S-meter, meters, busy.

It also pins down **real-radio behaviour**: malformed frames are silently
dropped. An unknown prefix (`ZQ;`) and an over-long frame (`MD0123;`) both leave
the client waiting until its read times out  -  asserted as `FT891Exception` with
the offending command in the message (with a short-timeout probe client so the
suite stays fast).

### `ErrorHandlingTests.cs`  -  the one-exception contract

Every runtime failure escaping the library is a single `FT891Exception`:

* parse failures wrap with the command **and the raw response** in the message,
  original `FormatException` as `InnerException`;
* not-connected wraps with "Call Connect() first" guidance;
* timeouts wrap exactly once (never nested FT891Exceptions);
* `Connect()` failures wrap the original `IOException`;
* `Disconnect()`/`Dispose()` never throw (double-Dispose safe);
* argument validation stays standard `ArgumentNullException`  -  deliberately
  **not** wrapped.

### `InterCommandDelayTests.cs`  -  self-pacing & calibration

Default 10 ms gap, constructor override, negative clamping, genuine pacing
between back-to-back commands, 0-disables, and `InitializeLibraryAsync`
calibration (including delay restoration when calibration fails).

### `DiagnosticTests.cs`  -  the read-command sweep

`RunDiagnosticAsync` reports PASS for every read command against the simulator
(no duplicates, 50+ checks); against a closed port every entry reports a
per-function `FAIL  -  FT891Exception: ...` instead of throwing.

### `RetryTests.cs`  -  TimeoutRetryCount

Only timeouts retry: exhausted retries write the frame once per attempt and the
final message says "after N attempts"; a flaky transport that times out once
then recovers succeeds on the second write; transport faults and parse failures
never retry.

### `CancellationTests.cs`  -  cancellation contract

Cancellation surfaces as `OperationCanceledException` (never wrapped into
`FT891Exception`), `SendCwAsync` honours the token between chunks, and a
cancelled `RunDiagnosticAsync` stops instead of logging dozens of FAILs.

### `MeterScaleTests.cs`  -  meter conversions

Anchor exactness (S9 at raw 120, 100 W at raw 255, SWR cap at 5.0), midpoint
interpolation, input clamping, a full 0-255 monotonicity sweep, and
`FormatSMeter` formatting (`"S0"`, `"S9"`, `"S9+20"`).

### `Morse/MorseTests.cs`  -  the simulator's CW stack

Text -> keyed timeline -> decode round-trips, abbreviation expansion (Q-codes,
prosigns), and `CwBeacon` keying the exact timeline its source text encodes.

---

## Files

| File | Role |
|---|---|
| `CatSpecTests.cs` | Command-table integrity. |
| `CatSpecConsistencyTests.cs` | Declared reply lengths match real frame widths. |
| `ProtocolFormatTests.cs` | Exact outbound-frame formatting (via capturing transport). |
| `ProtocolParseTests.cs` | Reply parsing for every getter / parse shape. |
| `ClampingTests.cs` | Setter range-clamping and field padding. |
| `InterCommandDelayTests.cs` | Self-pacing, constructor override, calibration. |
| `DiagnosticTests.cs` | `RunDiagnosticAsync` all-PASS sweep; per-function FAIL reporting. |
| `ErrorHandlingTests.cs` | The one-exception contract: wrapping, pass-through, no-throw teardown. |
| `RetryTests.cs` | `TimeoutRetryCount`: only timeouts retry, attempt counting. |
| `CancellationTests.cs` | `OperationCanceledException` contract; diagnostics stop on cancel. |
| `MeterScaleTests.cs` | Meter conversions: anchors, interpolation, clamping, monotonicity. |
| `Morse/MorseTests.cs` | Morse encode/decode, abbreviation expansion, beacon keying. |
| `SimulatorIntegrationTests.cs` | Full loopback round-trips against the in-process simulator. |
| `CapturingTransport.cs` | In-memory `ICatTransport` test double. |

---

*READMEs written by Claude Code Opus 4.8m Context - From CodeBase - TSGBMPPT*
