---
title: Local status API
description: Read the SRS client's state from your own overlay or tool, on the same PC.
---

The SRS client answers `GET http://127.0.0.1:4350/status` with its current state as JSON. Overlays and other tools on the same PC can poll it to show who is connected, who is talking and what you are transmitting on, without reading the SRS window. Because of that, they don't need to run as administrator.

- **Local only:** SRS listens on `127.0.0.1` only, so other computers can't reach it. It answers only requests whose `Host` is `127.0.0.1` or `localhost`.
- **Read-only:** there is one address, `/status`, and it only answers `GET`.
- **Address:** use `127.0.0.1`, not `localhost`. SRS listens on IPv4 only, and Windows may try `localhost` over IPv6 first, which slows each request.
- **Polling:** poll a few times a second. Each request is cheap, and the connection closes after each answer.
- **Port:** change it with `LocalStatusApiPort` under `[Network Settings]` in `global.cfg`, then restart SRS. Set it to `0` to turn the API off. If the port is in use, SRS logs a warning in `clientlog.txt` and runs without the API.

## Who appears in the response?

Updated clients show only your coalition's players and transmissions. While you are in the neutral lobby, spectating without a side, disconnected from SRS, or missing current IL-2 telemetry, you still get your own radio status, but `clients` and `receiving` are empty. SRS treats telemetry as stale after 10 seconds. An active RCI controller uses the coalition assigned by their access code without needing IL-2 running.

Server owners can turn off **Allow Local Status API** (`ALLOW_LOCAL_STATUS_API=false`) to keep both lists empty for everyone, including controllers. Older servers that omit this setting use friendly-only sharing on updated clients. Tools should replace their lists on every poll, including when a list is empty.

The original 1.0.6.0-beta.2 client does not apply these restrictions. This setting controls what updated clients export locally, not which data the server sends over the SRS connection.

## Example

```json
{
  "version": 1,
  "connected": true,
  "self": {
    "guid": "59lLIrJXEUCMsxPd25uJSw",
    "name": "=TBAS=Haluter",
    "coalition": 2,
    "selectedRadio": 1,
    "transmitting": { "radio": 1, "freq": 251000000.0, "channel": 1, "modulation": "AM" },
    "radios": [
      { "radio": 0, "freq": 10000.0, "channel": 0, "modulation": "INTERCOM" },
      { "radio": 1, "freq": 251000000.0, "channel": 1, "modulation": "AM" },
      { "radio": 2, "freq": 252000000.0, "channel": 2, "modulation": "AM" }
    ]
  },
  "receiving": [
    { "radio": 2, "freq": 252000000.0, "channel": 2, "modulation": "AM", "sentBy": "BROADWAY" }
  ],
  "clients": [
    {
      "guid": "Hq3kQe0sZ0yX4b9m1c2d3e",
      "name": "BROADWAY",
      "coalition": 2,
      "roster": { "callsign": "PALADIN-1", "vehicle": "FW 190 A-6", "field": "ARN", "fieldName": "Arnhem" },
      "radios": [
        { "radio": 1, "freq": 251000000.0, "channel": 1, "modulation": "AM" },
        { "radio": 2, "freq": 252000000.0, "channel": 2, "modulation": "AM" }
      ]
    }
  ]
}
```

## Fields

| Field | Meaning |
|---|---|
| `version` | Format version, now `1`. It goes up only if a field changes meaning or is removed; new fields can appear at any time. |
| `connected` | `true` while SRS is connected to a server. |
| `self.guid`, `self.name` | Your SRS client ID and pilot name. |
| `self.coalition` | `0` none or spectator, `1` Allies, `2` Axis. |
| `self.selectedRadio` | The radio push-to-talk transmits on: `0` intercom, `1` Radio 1, `2` Radio 2. |
| `self.transmitting` | The radio you are transmitting on right now, or `null`. |
| `self.radios` | Your radios that are switched on. |
| `receiving` | Transmissions received in the last 0.35 s from identified friendly players. `sentBy` is the speaker's name or `null` if SRS hides it. Unknown and opposing speakers are omitted entirely. |
| `clients` | Connected players on your side, sorted by name, including you when listed. |
| `clients[].roster` | The friendly player's Pilot Roster details. See below. |

Each radio has:

| Field | Meaning |
|---|---|
| `radio` | `0` intercom, `1` Radio 1, `2` Radio 2. |
| `freq` | Frequency in Hz. Channel *n* is 250 MHz + *n* MHz. |
| `channel` | The SRS channel number, or `0` for intercom. |
| `modulation` | `AM`, `FM` or `INTERCOM`. |


### `roster`

The same details the Pilot Roster window shows. The server assigns them; any of them is `null` when it hasn't.

| Field | Meaning |
|---|---|
| `callsign` | Assigned callsign, such as `PALADIN-1`. `null` while the player still has to request one (the roster shows "Req. Callsign"). |
| `vehicle` | The aircraft, such as `FW 190 A-6`. |
| `field` | The airfield's short code, as in the roster's FLD column, such as `ARN`. `null` when SRS has no code for that airfield. |
| `fieldName` | The airfield's full name, as the server sends it. |

The pilot is `name`, one level up.

## Limits

- **Who is talking:** SRS only knows about transmissions it receives, which are the ones you can hear. `receiving` doesn't show other players talking on channels you're not tuned to.
- **Your transmissions:** your own appear in `self.transmitting`, not in `receiving`.
- **Before you join a server:** `clients` and `receiving` are empty until SRS is connected.
