# FT891.Tests

The test suite for the solution — **62 xUnit tests**, all green. It checks the
command table, spot-checks the exact bytes the client puts on the wire, and runs
full set/get round-trips against the [simulator](../FT891.Simulator/README.md)
over a real TCP loopback socket.

> Target framework: **net48** · References [FT891.Core](../FT891.Core/README.md)
> and [FT891.Simulator](../FT891.Simulator/README.md).
> Packages: `xunit` 2.9.2, `xunit.runner.visualstudio` 2.8.2, `Microsoft.NET.Test.Sdk` 17.11.1.

---

## Running

```bash
dotnet test FT891.sln
# or, just this project:
dotnet test FT891.Tests/FT891.Tests.csproj
```

Expected:

```
Passed!  - Failed: 0, Passed: 62, Skipped: 0, Total: 62
```

---

## What's covered

### `CatSpecTests.cs` — the command table

Validates the integrity of `CatSpec.ResponseLength`:

* the table isn't empty;
* **every command key maps to a positive length**;
* every length is at least 3 (room for the 2-char prefix + `;`);
* lookups are case-insensitive (`FA` == `fa`);
* every key is a 2-character alphabetic prefix.

### `ProtocolFormatTests.cs` — frame formatting

Uses [`CapturingTransport`](CapturingTransport.cs) — an in-memory `ICatTransport`
that records what the client writes and serves canned replies — so each test
asserts on the **literal bytes** `FT891Cat` builds, with no sockets involved.
Spot-checks include:

* frequency zero-padding → `FA014250000;`, `FB007100000;`;
* mode as a single hex digit → `MD03;`, `MD0C;`;
* TX-power clamping (5–100) and padding → `PC025;`, `PC100;`, `PC005;`;
* signed fields → IF-shift `IS01-0200;`, clarifier `CF01+0150;`;
* packed fields → contour `CO0101000050;`, manual notch `BP010100;`;
* keyer memory padded to a 54-byte frame;
* read **queries** are well-formed and replies parse back (`MD0;`→mode, `FA;`→Hz).

### `SimulatorIntegrationTests.cs` — end-to-end over TCP

Each test boots a `SimulatorServer` on an **ephemeral port** (port 0) and
connects a real `FT891Cat` through `TcpCatTransport` on loopback — the same code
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
* read-only telemetry — `IF` status, radio ID (`0650`), opposite-VFO info, S-meter, meters, busy.

It also pins down **real-radio behaviour**: malformed frames are silently
dropped. An unknown prefix (`ZQ;`) and an over-long frame (`MD0123;`) both leave
the client waiting until its read times out — asserted as `TimeoutException`
(with a short-timeout probe client so the suite stays fast).

---

## Files

| File | Role |
|---|---|
| `CatSpecTests.cs` | Command-table integrity. |
| `ProtocolFormatTests.cs` | Exact outbound-frame formatting (via capturing transport). |
| `SimulatorIntegrationTests.cs` | Full loopback round-trips against the in-process simulator. |
| `CapturingTransport.cs` | In-memory `ICatTransport` test double. |

---

*READMEs written by Claude Code Opus 4.8m Context - From CodeBase - TSGBMPPT*
