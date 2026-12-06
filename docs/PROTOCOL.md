# KLIM Blaze Pro battery protocol

The KLIM Blaze Pro ships with a **Compx 2.4G Wireless Receiver** (USB VID `0x260D`, PID `0x1026`).
The receiver does not publish the battery level on its own: reading its reports passively always returns the same
bytes whatever the charge. The level has to be **requested**.

## HID collections of the receiver

| Collection (usage page : usage) | Role |
|---|---|
| `0001:0002` | mouse |
| `0001:0006` | keyboard (macro keys) |
| `000C:0001` | consumer (media keys) |
| `0001:0080` | system control |
| `FF01:0000` | vendor, input report `0x09`, 17 bytes — **answers** |
| `FF02:0002` | vendor, feature report `0x08`, 17 bytes — **requests** |
| `FF03:0000`, `FF04:0002` | vendor, unused here |

## Battery request

17 bytes, sent as a **feature report** on `FF02:0002` (as an output report on receivers whose `FF02` collection has one):

```
08 04 00 00 00 00 00 00 00 00 00 00 00 00 00 00 49
│  │                                            └─ checksum: all 17 bytes sum to 0x55 (mod 256)
│  └─ command 0x04 = battery
└─ report ID 0x08
```

## Battery answer

Input report on `FF01:0000` (report ID `0x09`; `0x08` on some variants, possibly on `FF02`):

```
09 04 00 00 00 02 07 00 00 00 … CS
      offset 6 ──┘  │  └──┴─ offsets 8-9: battery voltage in mV, big endian (0 on the Blaze Pro)
                    └─ offset 7: charging flag
```

On the Blaze Pro, offset 6 is the level **in tens**: `07` = 70 %. The app multiplies it by `Multiplier`
(`config.ini`, default `10`). Other Compx mice report percent directly (`Multiplier = 1`).

Windows only queues input reports received **after** a handle is opened, so the app opens `FF01:0000`
(overlapped) and flushes it *before* sending the request, then waits up to `TimeoutMs` (700 ms) for the answer.
A sleeping mouse does not answer; the app then keeps the last known level for `StaleMinutes`.

## References

- [HaloBattery PR #212](https://github.com/HeyOkay/HaloBattery/pull/212) — DAREU A950 on a Compx `260D` receiver (same layout).
- [vgn-batt](https://github.com/SurfRid3r/vgn-batt) — Compx battery command, checksum rule.
