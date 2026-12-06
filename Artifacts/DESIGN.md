# Design: EarShare

## 1. Principles

1. **One main action.** The Start button is always the most obvious thing.
2. **Plain words.** Say "Main output", not "loopback anchor".
3. **Honest.** Never promise zero delay or support a device cannot give.
4. **Safe for ears.** New outputs start quiet.
5. **Recoverable.** Every error says what happened and what to do next.

## 2. Terms shown to users

| In code | In the UI |
|---|---|
| anchor | Main output |
| extra output / sink | Shared with |
| delay offset | Sync |
| Listen Along | Listen Along |
| degraded | One device disconnected |

## 3. Visual style

### Colour tokens

| Token | Dark | Light | Use |
|---|---|---|---|
| `bg` | #0F1117 | #F7F8FB | Window background |
| `surface` | #1A1D27 | #FFFFFF | Cards |
| `text` | #F2F4F8 | #151823 | Main text |
| `text-muted` | #A7AEC1 | #545C70 | Hints |
| `primary` | #7C98FF | #3451C7 | Buttons, sliders |
| `on-primary` | #0F1117 | #FFFFFF | Text on buttons |
| `success` | #3DD68C | #11663F | Sharing |
| `warning` | #FFC857 | #7A5200 | Needs attention |
| `danger` | #FF7A7A | #B3261E | Errors |

### Type, spacing, shape

- Windows: Segoe UI Variable (fallback Segoe UI). Android: system font.
- Sizes: title 24, section 18, body 14, hint 12.
- Spacing steps: 4, 8, 12, 16, 24, 32.
- Corner radius: cards 12, buttons 8.
- Icons: one outline set, always paired with a text label for device status.

## 4. User flow

```mermaid
flowchart TD
  A[Open app] --> B{Two or more outputs?}
  B -- No --> C[Help: connect a second device]
  C --> B
  B -- Yes --> D[Pick who to share with]
  D --> E{Main output is the slowest?}
  E -- No --> F[Suggest changing main output]
  F --> G[Start sharing]
  E -- Yes --> G
  G --> H{Sounds in sync?}
  H -- No --> I[Adjust Sync]
  I --> H
  H -- Yes --> J[Enjoy]
```

## 5. Windows screens

### Home (ready)

```text
+--------------------------------------------------+
| EarShare                                    [⚙]  |
|                                                  |
| MAIN OUTPUT                                      |
| [BT]  My earbuds              [Change in Windows]|
|                                                  |
| SHARE WITH                                       |
| [x] [Wired] Headphones (jack)                    |
| [ ] [USB]   USB headset                          |
|                                                  |
|            [      Start sharing      ]           |
|            Listen Along on a phone  >            |
+--------------------------------------------------+
```

### Home (sharing)

```text
+--------------------------------------------------+
| ● Sharing to 2 outputs                           |
|                                                  |
| My earbuds (main)        Volume: use Windows     |
|                                                  |
| Headphones (jack)                          [Mute]|
|   Volume  ---o----------   30%                   |
|   Sync    -------o------   140 ms    [Test click]|
|                                                  |
|            [      Stop sharing       ]           |
+--------------------------------------------------+
```

### Sync helper

```text
| Both of you, listen to the click.                |
| Drag until you hear one click, not an echo.      |
|   [ -10 ]  ------o------  [ +10 ]    140 ms      |
|   [ Save ]                      [ Reset ]        |
```

The click plays on the main output and is copied like any other sound. Because each person wears their own earphones, the helper also suggests that one person briefly wears one bud from each pair, one in each ear, to compare.

### Listen Along (host)

```text
| Listen Along                              [ON]   |
|   [ QR CODE ]     Same Wi-Fi only                |
|                   Use a network you trust        |
| Waiting:  Rahul's phone     [Allow] [Deny]       |
| Listening (0 of 3)                               |
```

## 6. Phone listener page

```text
+------------------------+
| EarShare               |
| Connected to ASUS-PC   |
|                        |
|      ( ▶ Listen )      |
|                        |
| Volume  ---o------     |
| Connection: Good       |
| Tip: wired earphones   |
| give the least delay   |
+------------------------+
```

("ASUS-PC" and "Rahul's phone" are sample names.)

## 7. Android app screens

1. **Check my phone:** a list with a result for each method: Built-in sharing, Wired + Bluetooth, Listen Along. Each shows Works, Not supported, or Unknown, with one sentence why.
2. **Share:** only enabled for methods that passed.
3. **Join:** scan a QR code.

## 8. States and messages

| Situation | Message | Action |
|---|---|---|
| Only one output | "Connect a second pair of earphones to start sharing." | Open Bluetooth settings |
| Wired is main, Bluetooth is shared | "For better sync, make the Bluetooth device your main output." | Open Sound settings |
| Device lost | "Headphones disconnected. The others are still playing." | Waits and rejoins |
| Stutter detected | "The Bluetooth connection is struggling. Move closer or use one wired device." | Dismiss |
| Silent capture | "No audio detected. Some protected apps cannot be shared." | Help |
| Wi-Fi blocks devices | "Your phone can't reach this laptop. Try a phone hotspot." | Retry |
| Phone unsupported | "This phone can't play to both devices. Try Listen Along." | Open Listen Along |

## 9. Accessibility

- Every control reachable by keyboard, with a visible focus ring.
- Screen-reader names include the device: "Volume, Headphones".
- Status uses icon and text, never colour alone.
- Text contrast of at least 4.5:1.
- Support system text scaling and reduced motion.
- Touch targets at least 48 dp on Android.

## 10. Hearing safety

- A new output starts at 30% app volume.
- Volume changes ramp smoothly.
- The test click is quiet by default and stops after 30 seconds.
- A reconnected device returns at its saved volume, never louder.
