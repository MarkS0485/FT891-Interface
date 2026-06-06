[![CI](https://github.com/MarkS0485/FT891-Interface/actions/workflows/ci.yml/badge.svg)](https://github.com/MarkS0485/FT891-Interface/actions/workflows/ci.yml)
[![CodeQL](https://github.com/MarkS0485/FT891-Interface/actions/workflows/github-code-scanning/codeql/badge.svg)](https://github.com/MarkS0485/FT891-Interface/actions/workflows/github-code-scanning/codeql)
[![Dependabot Updates](https://github.com/MarkS0485/FT891-Interface/actions/workflows/dependabot/dependabot-updates/badge.svg)](https://github.com/MarkS0485/FT891-Interface/actions/workflows/dependabot/dependabot-updates)
[![Publish packages](https://github.com/MarkS0485/FT891-Interface/actions/workflows/publish.yml/badge.svg)](https://github.com/MarkS0485/FT891-Interface/actions/workflows/publish.yml)

[[https://youtu.be/tXpEF4dQyqo?t=5100]] << Need 

# FT891-Interface

A **.NET Framework 4.8** solution for talking to the **Yaesu FT-891** HF/50 MHz
transceiver over its **CAT** (Computer Aided Transceiver) serial protocol —
plus a **virtual radio simulator** you can develop and test against without any
hardware, and a full **xUnit** test suite.

The whole stack is built around one idea: **the response length of every CAT
command is known in advance**, so the engine reads an *exact byte count* instead
of scanning for a delimiter. That single table (`CatSpec`) is the only place that
encodes per-command knowledge — everything else is thin glue on top of it.

---

## A note from the author

> Built as a hand-off for a friend — you know who you are, Mr Half Greek Sir 👋 —
> who's working on something genuinely interesting and wanted a clean CAT
> interface in a framework he's comfortable with.

Honest attribution, because it was a proper joint effort:

- **I wrote the core** — the `ICatInterface` contract and the `FT891Cat`
  transceiver implementation: the command-building and reply-parsing that
  actually talks to the radio.
- **Claude filled in the boilerplate** (after the thing kicked my ass for eight
  hours and I wanted to go to bed), then wrote all the READMEs and the code
  comments afterwards.
- I also ended up writing the **simulator**, because I was losing the plot
  testing against nothing.

So: a solid joint effort.

### Status & caveats

- ✅ It **builds**, and the test suite runs green.
- ✅ **Proven on real hardware** — see [the video below](#proven-on-real-hardware).
  (Originally shipped verified against the simulator only.)
- ⚠️ It's **light on error handling**, so expect a niggle or two.

It should, I hope, mostly work. Good luck with what you're building — a tidy
interface in the framework you're comfortable with should help.

### Proven on real hardware

It **worked first time, out of the box**, against a real FT-891 over USB —
pulled the library, followed the [wiki](https://github.com/MarkS0485/FT891-Interface/wiki),
and it just worked. Proof:

[![FT891-Interface running against a real FT-891](https://img.youtube.com/vi/tXpEF4dQyqo/maxresdefault.jpg)](https://youtu.be/tXpEF4dQyqo?t=5100)

---

## Why an interface?

There's a tempting way to build a rig-control layer: one big handler that works
out each command at runtime — parse, branch, cast, dispatch — with the
abstraction tucked *underneath* the work. It's a thing of beauty for version one.
Then you add commands. Every new one makes the handler heavier, because the
cleverness runs on *every call*, and the design fights you each time you try to
expand it. You make progress, but the longest way round.

The whole problem collapses on a single observation:

> **For CAT, the length of every reply is known in advance.**

Once that's true, you don't need a handler that figures things out on the fly —
you need a *table* and one read loop that trusts it. The cleverness moves to one
place, up front:

- **`CatSpec`** — every command mapped to its exact reply length.
- **`CatSerialEngine.TransceiveAsync`** — write the frame, read *exactly* that
  many bytes back. One method; the only I/O in the system.
- **`FT891Cat`** — every command is then a one-liner: build a frame, slice the
  value out of a fixed-width reply.

Adding a command becomes a single table entry plus a single line — not surgery.
The abstraction sits *in front of* the work instead of beneath it, so the cost is
paid once instead of on every call. That's the whole trick; everything else is glue.

---

## The projects

| Project | Type | What it is | Docs |
|---|---|---|---|
| **FT891.Core** | Class library | The CAT client, protocol engine, command table, and transport abstraction. | [FT891.Core/README.md](FT891.Core/README.md) |
| **FT891.Simulator** | Console app | A virtual FT-891 that listens on TCP and behaves like the real radio (validates frames, holds state, answers reads, drops junk). | [FT891.Simulator/README.md](FT891.Simulator/README.md) |
| **FT891.Demo** | Console app | A keyboard-driven playground — live front panel, band scanner, and a spectrum/waterfall — driving the virtual radio over CAT. | [FT891.Demo/README.md](FT891.Demo/README.md) |
| **FT891.Tests** | xUnit tests | Spec checks, protocol-format spot-checks, and full loopback round-trips against the in-process simulator. | [FT891.Tests/README.md](FT891.Tests/README.md) |

---

## Architecture

```
            ┌──────────────────────────────────────────────┐
            │                Your application               │
            └───────────────────────┬──────────────────────┘
                                     │  ICatInterface  (async API)
                          ┌──────────▼──────────┐
                          │       FT891Cat       │  builds + parses CAT frames
                          └──────────┬──────────┘   (every method a one-liner)
                                     │  TransceiveAsync(command, expectedBytes)
                          ┌──────────▼──────────┐
                          │    CatSerialEngine   │  count-driven I/O, one lock
                          └──────────┬──────────┘
                                     │  ICatTransport
                   ┌─────────────────┴─────────────────┐
        ┌──────────▼───────────┐            ┌───────────▼──────────┐
        │  SerialPortTransport  │            │     TcpCatTransport   │
        │      (real radio)     │            │  (simulator / tests)  │
        └──────────┬───────────┘            └───────────┬──────────┘
                   │ RS-232 / USB (8-N-2)                │ TCP loopback
        ┌──────────▼───────────┐            ┌───────────▼──────────┐
        │      Yaesu FT-891     │            │    FT891.Simulator    │
        └──────────────────────┘            └──────────────────────┘
```

Because the client only depends on `ICatTransport`, the *same* `FT891Cat` code
drives a physical radio over a serial port **or** the simulator over a TCP
socket — which is exactly what the integration tests exploit.

---

## The CAT protocol in 30 seconds

* Frames are plain **ASCII**, terminated by a semicolon `;`.
* A frame starts with a **2-letter uppercase command** followed by optional parameters.
* **Read** a value with the short form, **set** it with the long form:

| Intent | Frame sent | Reply |
|---|---|---|
| Read VFO-A | `FA;` | `FA014250000;` |
| Set VFO-A to 14.250 MHz | `FA014250000;` | *(none)* |
| Read mode | `MD0;` | `MD02;` (2 = USB) |
| Set mode to CW | `MD03;` | *(none)* |

A real radio silently ignores anything malformed — and so does the simulator.

---

## Quick start

### Against a real radio

```csharp
using FT891.Core;

using var radio = new FT891Cat("COM3");   // 38400 baud, 8-N-2, 2000 ms timeout
radio.Connect();

await radio.SetVfoAFrequencyAsync(14_250_000);
await radio.SetModeAsync(OperatingMode.USB);

long  hz   = await radio.GetVfoAFrequencyAsync();   // 14250000
var   mode = await radio.GetModeAsync();            // OperatingMode.USB
```

### Against the simulator (no hardware)

```bash
# Terminal 1 — start the virtual radio
dotnet run --project FT891.Simulator -- 4000
```

```csharp
// Terminal 2 — your app
using FT891.Core;

using var radio = new FT891Cat(new TcpCatTransport("127.0.0.1", 4000));
radio.Connect();

await radio.SetTxPowerAsync(25);
int watts = await radio.GetTxPowerAsync();          // 25
```

---

## Build & test

Requires the **.NET SDK** on Windows with **.NET Framework 4.8** targeting
support. (The projects are SDK-style and pull in
`Microsoft.NETFramework.ReferenceAssemblies`, so `dotnet build` works without a
full Visual Studio install.)

```bash
dotnet build FT891.sln          # builds all three projects
dotnet test  FT891.sln          # 132 tests, all green
```

---

## Repository layout

```
FT891.sln
├── FT891.Core/                 class library
│   ├── Enums/                  OperatingMode, AgcMode, MeterType, …
│   ├── Models/                 RadioInfo, MeterReading (records)
│   ├── Protocol/               CatSpec, CatSerialEngine, FT891Cat, transports
│   ├── Interface/              ICatInterface
│   └── Properties/             IsExternalInit polyfill (records on net48)
├── FT891.Simulator/            console app
│   ├── RadioState.cs           the virtual radio's complete state
│   ├── SimulatorServer.cs      TCP listener + validate/dispatch/log
│   └── Program.cs              entry point (port arg, default 4000)
├── FT891.Tests/                xUnit
│   ├── CatSpecTests.cs
│   ├── ProtocolFormatTests.cs
│   ├── SimulatorIntegrationTests.cs
│   └── CapturingTransport.cs   in-memory ICatTransport for format tests
└── FT891Cat.cs                 original single-file source (kept for reference)
```

---

## Notable design points

* **One method, byte-count driven.** `CatSerialEngine.TransceiveAsync` is the
  only place that does I/O. It looks up the expected reply length in `CatSpec`
  and reads exactly that many bytes — no fragile delimiter scanning.
* **`CatSpec` is the single source of truth.** 58 commands, each mapped to its
  exact reply length (prefix + payload + `;`). The lengths were reconciled
  against the actual frame formats so the count-driven reader always lines up.
* **Self-pacing engine.** The library is faster than the radio: command bursts
  (polling loops) can outrun it and trigger races. The engine enforces a
  minimum gap between consecutive commands — `InterCommandDelayMs`, default
  10 ms (0 disables). Configure it three ways: pass it to any constructor for
  the edge cases (`new FT891Cat("COM8", interCommandDelayMs: 25)`), tune the
  property at runtime, or call `InitializeLibraryAsync()` to measure the
  attached radio and set it automatically.
* **Transport abstraction.** `ICatTransport` (serial **or** TCP) is what makes
  the radio testable over loopback.
* **net48 without compromise.** Modern C# (records, target-typed `new`) compiles
  on .NET Framework 4.8 via a tiny `IsExternalInit` shim and a couple of helpers.

---

## License

Released under the **GNU General Public License v3.0 (or later)** — see
[LICENSE](LICENSE). You're free to use, study, share, and modify it; works that
build on it should be shared under the same license.

---

*READMEs written by Claude Code Opus 4.8m Context - From CodeBase - TSGBMPPT*
