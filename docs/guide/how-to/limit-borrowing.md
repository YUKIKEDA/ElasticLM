---
sidebar_position: 11
---

# Limit borrowing

This guide is for a customer's administrator who runs `elm-server` and wants borrows to be shorter than the server license allows, or to keep seats free for normal leases.

A borrow is a lease that an app takes away from the network until it expires. [Borrowing](../explanation/floating-licenses.md#borrowing) explains it.

The guide starts where you have finished [Run a license server and lease a floating license in a .NET app](../tutorials/use-a-floating-license.md). You have:

- `elm-server` with a server license that allows borrowing
- that tutorial's app

<!-- steps:after page=docs/guide/tutorials/use-a-floating-license.md -->

## Before you start

Type the commands in the folder of the tutorial, with its `tools` folder on your `PATH`.

The steps below use:

- the server's settings file `server.json`
- its data folder `server-data`
- the root public key `root.pub.pem`
- the tutorial's app in `app`, with its data folder `client-data`

If the server is stopped, start it again in a second terminal, as in [Start the server](../tutorials/use-a-floating-license.md#start-the-server).

The app takes a normal lease before it borrows, so one of the two seats must be free.

- **If you ran the app twice in the last hour:** both seats are borrowed, and the app prints `ELM_NO_SEATS`. Then do one of these:
  - Wait until the borrows expire, an hour after they were made.
  - Start the tutorial again, as in [Start again from the beginning](../tutorials/use-a-floating-license.md#start-again-from-the-beginning).

The examples use the values of the tutorial:

- the product `acme-cad`
- the feature `pro` with two seats
- a server license that allows borrows of up to one day

Replace them with your own.

## Know the limits

Two parties limit borrows:

| Limit | Set by | Where |
| --- | --- | --- |
| The longest borrow | The vendor | The server license: `--borrow-days` of `elm license issue`. `0`, the default, turns borrowing off. |
| How often one installation may return a borrow early | The vendor | The server license: `--borrow-returns`, 2 in 30 days by default. |
| How many early returns the server takes from all installations | The vendor | The server license: `--server-borrow-returns`, 10,000 in 30 days by default. |
| A shorter longest borrow | You | `borrow.maxDuration` in the server's settings. The server uses the shorter of this and the server license's limit. |
| Seats kept for normal leases | You | `borrow.reserve` in the server's settings, 0 by default. A borrow that would leave fewer free seats than this is refused. |

When the server reaches the limit of `--server-borrow-returns`:

- Every early return is refused with `ELM_RETURN_NOT_ALLOWED` until enough of the counted ones are 30 days old.
- The borrows stay until they expire ([Early return](../explanation/floating-licenses.md#early-return)).

You can make borrowing stricter than the vendor allows, never looser:

- A longer `borrow.maxDuration` than the server license's limit has no effect.
- The app's `LicenseClient` refuses a borrowed lease longer than the server license allows, with `ELM_LEASE_OUT_OF_BOUNDS`, even if a server lends one.

To change the vendor's limits, the vendor issues a new server license, as in [Renew a server license](renew-a-server-license.md).

## Set the longest borrow

Add `borrow` to `server.json`, with `maxDuration` in the form `d.hh:mm:ss`. For example:

| Value | Duration |
| --- | --- |
| `00:30:00` | 30 minutes |
| `7.00:00:00` | 7 days |

Keep every other setting as it is. With the settings of the tutorial, the file becomes:

<!-- steps:file path=server.json -->
```json
{
  "product": "acme-cad",
  "listen": "https://127.0.0.1:7070",
  "license": "server.elmlic",
  "dataDirectory": "server-data",
  "trust": {
    "rootKeys": ["root.pub.pem"]
  },
  "borrow": {
    "maxDuration": "00:30:00"
  }
}
```

The server reads its settings only when it starts, so restart it:

1. In the second terminal, press Ctrl+C to stop the server.
2. Start it again:

<!-- steps:background ready=https://127.0.0.1:7070/v1/server/license -->
```shell
elm-server --config server.json
```

The borrows that the server lent before stay as they are. The limit applies to new borrows.

A value that is not a duration, or is out of its range (1 second to 100 years), stops the server:

- with exit code 2
- with a line that starts with `error:`

## See a longer borrow refused

Run the tutorial's app again. It asks to borrow for one hour, longer than the new limit:

<!-- steps:run exit=1 -->
```shell
dotnet run --project app -- root.pub.pem client-data
```

What the app does:

1. The server has just started, so the app first waits, as in the tutorial:
   - Before it waits, it prints a line such as `waiting 48 s: the server is reclaiming leases after its start`.
   - It waits for what is left of the minute after the server's start, so for about a minute at most.
   - When that minute is already over, it neither waits nor prints the line.
2. It takes and returns a normal lease.
3. The borrow is refused.

It ends with exit code 1 and prints:

<!-- steps:expect -->
```text
leased: pro
ELM_BORROW_NOT_ALLOWED: The borrow period is longer than allowed.
```

An app that borrows for 30 minutes or less gets its borrow. Ask the server what it holds:

<!-- steps:run -->
```shell
elm server status --data server-data
```

<!-- steps:expect -->
```text
  pro: 1 of 2 seats in use (2 with overage, 1 borrowed)
```

The one borrow is the tutorial's, which the server kept across the restart. The refused borrow took no seat.

This line holds within an hour of the tutorial's borrow. After that hour, the tutorial's borrow has expired, and the line reads:

```text
  pro: 0 of 2 seats in use (2 with overage, 0 borrowed)
```

## Keep seats for normal leases

This section shows a setting; the steps of this guide do not apply it. To try it, replace `borrow` in `server.json` with it and restart the server as in [Set the longest borrow](#set-the-longest-borrow).

To keep seats from being borrowed, set `reserve` in `borrow`. For example, one seat of each feature:

```json
  "borrow": {
    "maxDuration": "00:30:00",
    "reserve": 1
  }
```

After a restart, a borrow that would leave fewer free seats than `reserve` is refused with:

```text
ELM_NO_SEATS: No seats are free to borrow for the feature.
```

- With two seats and one of them borrowed, as here, every new borrow is refused. The free seat stays for normal leases.
- `reserve` counts the seats of each feature separately.

The server checks the length of a borrow first, then the seats that `reserve` keeps. The figure shows only these two checks; the server makes others too:

```mermaid
flowchart TD
    B["A borrow request"] --> L{"Is it longer than the shorter of borrow.maxDuration and the server license's limit?"}
    L -- "Yes" --> NA["Refused: ELM_BORROW_NOT_ALLOWED"]
    L -- "No" --> R{"Would it leave fewer free seats of the feature than borrow.reserve?"}
    R -- "Yes" --> NS["Refused: ELM_NO_SEATS"]
    R -- "No" --> OK["The server goes on with the borrow"]
```

So the tutorial's app, which asks for one hour, still gets `ELM_BORROW_NOT_ALLOWED` with the `maxDuration` above. To see `ELM_NO_SEATS`, set `reserve` without `maxDuration`.

To lift the limits, take `borrow` out of `server.json` and restart the server.

## See also

- [Borrowing](../explanation/floating-licenses.md#borrowing): the limits, early returns, and borrows across restarts.
- [`borrow`](../reference/server-configuration.md#borrow) in the `elm-server` configuration.
- [`ELM_BORROW_NOT_ALLOWED` and `ELM_NO_SEATS`](../reference/error-codes.md) and the other error codes.
