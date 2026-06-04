# FT891.Demo

A small, fun console playground that shows off what the library can do — a virtual
"shack" you can drive from the keyboard. It spins up the [virtual radio](../FT891.Simulator/README.md)
in-process, gives it a made-up 20 m band full of signals, and drives it through the
real [CAT client](../FT891.Core/README.md). **Everything on screen is a genuine
library call** — there's no hardware and no faked control path.

> Target framework: **net48** (console app) · References FT891.Core + FT891.Simulator

---

## Run it

```bash
dotnet run --project FT891.Demo
```

Non-interactive smoke test (prints the band plan, a CAT scan, a text waterfall,
and a Morse encode→decode round-trip):

```bash
dotnet run --project FT891.Demo -- --selftest
```

Feed the CW beacon your own text (looped). By default it transmits the bundled
Clarke & Dawe script (`Resources/clarke_dawe_the_inertia_inquiry.md`, embedded):

```bash
dotnet run --project FT891.Demo -- --cw-source "C:\path\to\some.md"
```

---

## What's in the menu

**1 · Radio control** — a live front panel. Tune, change mode, set power, change
band — each key is a real CAT command, and the readouts (frequency, mode, power, a
live S-meter) are read straight back from the radio.

```
←/→ 1 kHz    ↑/↓ 10 kHz    PgUp/PgDn band    M mode    [ / ] power    Esc back
```

**2 · Band scanner** — steps the VFO across the band, reading the S-meter at each
channel over CAT, then shows a cold→hot band map and lists the active channels.
This is the classic "tune-and-measure" loop you'd use to find traffic or a clear
frequency.

**3 · Listen + waterfall** — a live spectrum across the tuned frequency ±12 kHz
with a scrolling waterfall underneath: the familiar SDR view, in the console.
Signals pulse on and off like real traffic.

**4 · Morse decoder** — tunes to the CW beacon and decodes it live by watching the
S-meter rise and fall with the keying (all over CAT). The screen is split down the
middle: **right** shows the raw decode exactly as keyed (prosigns, abbreviations
and all), **left** shows the same with the CW shorthand expanded into plain English
(`CQ DE … 73 K` → `calling any station this is … best regards over`). The beacon's
source text is the bundled Clarke & Dawe script, or whatever you pass to `--cw-source`.

**5 · Spectrum heatmap** — sweeps the whole band as fast as CAT allows (tune, read
S-meter, repeat) and stacks each sweep into a scrolling heatmap: frequency across,
time down, colour = strength, with a max-hold persistence line on top. Built
entirely from real CAT reads — what you'd get pointing a scanner at the band.

---

## How it's wired

```
 keyboard ─► menu ─► ICatInterface (FT891Cat) ─► TCP ─► SimulatorServer ─► RadioState
                                                              ▲
                                  BandModel (made-up signals) ┘  via SignalSource:
                                  the radio's S-meter follows the band, so tuning
                                  around actually finds something.
```

The [`BandModel`](BandModel.cs) is plugged into the simulator's `SignalSource`
hook, which makes `SM`/`BY` reads depend on the tuned frequency. The scanner reads
those over CAT; the waterfall reads the same model directly to paint the spectrum,
so the two views agree.

---

## License

Released under the **GNU General Public License v3.0 (or later)** — see
[LICENSE](../LICENSE), same as the rest of the solution.
