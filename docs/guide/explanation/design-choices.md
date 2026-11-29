---
sidebar_position: 8
---

# Design choices

This page is for readers who want to know why ElasticLM is built the way it is:

- vendors weighing it against other licensing products,
- app developers who wonder why an API looks as it does,
- administrators who want to know what a default protects.

Read the [overview](overview.md) first. For each main choice, the page gives the reason, the rejected alternative, and the cost to you. The other explanation pages explain the mechanisms.

## The requirements behind the choices

A few requirements shape most choices:

- **No shared or vendor secret on the customer's side.** The app carries only public keys. A secret that every copy of the app carries is a secret that any one customer can take out. The private keys on customers' machines, the installation keys, are made on each machine and differ for each.
- **Work offline.** An app must keep running without a network for a known time: until its token, its grace period, or its lease ends.
- **Single binaries.** `elm`, `elm-server`, and `elm-service` are NativeAOT executables that run with no files beside them. The client libraries must not stop an app from being published the same way.
- **No outside cryptography.** Only the .NET base class library's `System.Security.Cryptography`.

The figure shows how these requirements lead to the main choices.

```mermaid
flowchart LR
    R1["No shared secret in the app"] --> C1["Signed licenses, not encrypted"]
    R1 --> C2["A key pair per device, not a shared secret"]
    R1 --> C3["Root key offline, signing keys certified"]
    R2["Work offline"] --> C1
    R2 --> C4["Short-lived tokens, not revocation lists"]
    R2 --> C5["Leases signed by the server, checked by the client"]
    R3["Single binaries"] --> C6["NativeAOT, net10.0 only"]
    R3 --> C7["elm-server keeps leases in memory"]
    R3 --> C8["SQLite built into elm-service"]
    R4["No outside cryptography"] --> C9["ES256 with the base class library"]
    C9 --> C10["Narrowed JWS as the token format"]
```

## Licenses are signed, not encrypted

**Choice.** A license file is signed with ECDSA P-256 and is not encrypted.

**Reason.**

- Encryption would need a decryption key on the customer's machine, where the customer can read it. So it would hide almost nothing.
- What matters is that nobody can change the license, and a signature gives that.
- Binding to a device does not need secrecy either. The signed token names the device's installation key and machine fingerprints, and an edited token fails signature verification.

**Rejected.** Encrypting the file under a key derived from the license key and the machine fingerprint, as some licensing products do.

**Cost.** Anyone who holds a license file can read its contents: product, features, dates, and the vendor's free-form `meta` values. Do not put anything in `meta` that the customer may not see.

## Tokens are a narrowed JWS, verified over the bytes that travel

**Choice.**

- Every token is a JWS in compact form, signed with ES256.
- The header has exactly three members, `alg`, `kid`, and `typ`. Any other member is refused.
- Each verifying function accepts exactly one `typ`.
- The signature is checked over the bytes as received. The payload is not read as JSON until the signature has passed.

**Reason.**

- JWS can be built from the base class library alone, works under NativeAOT, and existing tools can show what is inside a token.
- Refusing extra header members closes the known JWS key-injection attacks (a header that carries its own key).
- One `typ` per function stops a lease from being accepted as a license.
- Checking the exact bytes means nobody rebuilds the JSON. If it were rebuilt, a change in how a serializer wrote indentation or dates would make valid licenses fail.

**Rejected.**

- COSE_Sign1, whose .NET packages are outside the base class library.
- PASETO v4.public, which needs Ed25519, missing from .NET 10's base class library.
- A custom format, about 5% smaller at the cost of every existing tool.

**Room for other algorithms.** The `alg` field and the 16 KiB token size limit leave room for post-quantum ML-DSA signatures. .NET 10 does not support them on every platform.

## A root key that only certifies signing keys

**Choice.**

- The vendor's root key is kept offline and signs only key certificates.
- A key certificate allows a signing key to sign licenses, leases, or logs for a period (by default one year, at most two).
- The app's trust store holds only root public keys.

**Reason.** The signing key must be on a running server (`elm-service`), where it is more exposed. With a certificate in between, the vendor can replace a signing key, or recover from a leaked one, without shipping a new app.

**Rejected.** Building the signing key's public key into the app. Every key change would then need an app update.

See the [trust chain](trust-chain.md) for how rotation works.

## Certificates are judged at the time a token was issued

**Choice.** A key certificate counts as valid for a token if the token's issue time (`iat`) falls inside the certificate's validity period, not if the current time does.

**Reason.**

- A perpetual license must keep working after the certificate of the key that signed it has expired.
- If certificates were judged at the current time, every perpetual license would stop within two years.
- Code signing time stamps work the same way.

**Rejected.** Judging at the current time, and re-issuing perpetual licenses before their certificates expire.

**Cost.**

- A thief who holds a leaked signing key can write an old `iat`. They can make tokens that look as if they were signed while the certificate was valid.
- The defense is the trust store's list of revoked key IDs, which reaches devices only in a new version of the app.
- A vendor whose signing key leaks must:
  - rotate the key,
  - ship an app update with the revoked key ID,
  - re-issue licenses with the new key.

## Short-lived tokens instead of revocation lists

**Choice.** ElasticLM publishes no list of revoked licenses. Revocation reaches a device because its token expires. The defaults:

| Setting | Default | What it sets |
| --- | --- | --- |
| `tokenLifetime` | 30 days | How long the token lives |
| `refreshWindow` | 20 days | The client starts refreshing this long before expiry |
| `gracePeriod` | 7 days | The token still works this long after expiry |

A suspended or revoked license gets no new token.

**Reason.**

- A list would have to be fetched, so it does not help a device that is offline.
- Other licensing products also rely on short token lifetimes and online refresh.
- The vendor can shorten the lifetime in the policy where faster revocation matters.

**Cost.**

- A token is valid until its expiry plus its grace period, whatever happens to the license afterwards.
- A token without an expiry cannot be revoked, except by revoking the key that signed it.

The [security model](security-model.md) explains this caveat.

## A key pair per device, and a signed proof on every request

**Choice.** On first use, the client creates an ECDSA P-256 key pair for the device, the **installation key**, and keeps the private key on the device.

Every request that changes state carries a **proof**: a small JWS signed by that key, in the shape of DPoP (RFC 9449). The proof names:

- the HTTP method,
- the URL,
- a hash of the body,
- a recent server nonce,
- a one-time ID (`jti`).

See [devices and proofs](devices-and-proofs.md).

**Reason.**

- A request can be forged only by someone who holds that device's private key.
- The body hash closes a gap in DPoP, which does not cover the body.
- The nonce and the one-time ID stop a captured request from being sent again.
- Freshness does not depend on the device's clock, because the server judges it by its own nonce.

**Rejected.**

- A secret shared by every client, used for an HMAC over the request. One customer could take it out of the app and sign requests for anyone.
- HTTP Message Signatures (RFC 9421). Building its signature base (structured fields, RFC 8941) correctly with the base class library alone is much harder. The proxy interoperability it offers is not a requirement.

**Cost.** The installation key is the device's identity. A device administrator (or, with the default user scope, the device's user) who copies the key and the state files to another machine copies the identity. ElasticLM notices only when both copies talk to a server (see the next sections).

## Machine IDs are hints, not identities

**Choice.** The operating system's machine ID is never sent as it is. The client sends a **machine fingerprint**: a hash that mixes the machine ID with the product ID. It is a secondary check; the installation key is the identity.

**Reason.**

- Machine IDs repeat in cloned virtual machines and in images that were not cleared.
- An administrator can rewrite them.
- The raw value would also let anyone who sees it follow one machine across products. Mixing in the product gives each product a different value.

**Rejected.** Using the raw machine ID as the device's identity.

**Cost.** A trial is allowed once per product and machine fingerprint, so someone who rewrites the machine ID can start another trial. ElasticLM accepts this.

## Clones are found by sequence numbers

**Choice.**

- Every activation and every lease carries a sequence number (`seq`).
- Each refresh or renewal sends the last `seq` the client received, and the server raises it by one.
- If a request arrives with an older `seq`, another copy has moved ahead, and the server treats it as a clone.
- The policy's `cloneStrategy` decides what follows: `deny` stops the activation or the lease, and `flag` only records it.

OAuth refresh token rotation uses the same idea.

**Reason.**

- A cloned virtual machine has the same installation key, so the key alone cannot tell the copies apart. But the copies cannot both keep the latest `seq`.
- A client whose answer was lost in the network can prove it is retrying, so a lost answer does not count as a clone. A clone cannot make that proof.

**Rejected.**

- Finding clones by simultaneous use, because several processes on one machine may lawfully share one installation key.
- Allowing any request one `seq` behind, because two clones that refresh at the same moment would then share one seat unnoticed.

**Cost.** A copy that runs only offline is never seen; see the [security model](security-model.md). Details are on the [activation](activation.md) page.

## elm-server keeps leases in memory

**Choice.**

- `elm-server` has no database. It keeps leases in memory.
- After a restart it refuses new leases during a reclaim window of one lease time (10 minutes by default). During the window, clients hand their still-valid lease tokens back.
- After a restart that follows a replacement of the server license by one with a shorter lease time, the window stays open until the leases of the earlier license have ended.

See [floating licenses](floating-licenses.md).

**Reason.**

- A server with no database is one file to install and nothing to back up or repair.
- The lease tokens are signed by the server's installation key, so the clients hold everything needed to rebuild the state.
- Refusing new leases during the window stops the server from lending again seats that are still in use.

**Rejected.** Accepting new leases right after a restart: together with the old leases, they would go over the seat count.

**Cost.**

- For up to one lease time after a restart, a new user may have to wait. The response says how long.
- After a restart that follows a replacement of the server license by one with a shorter lease time, the wait can last until the earlier license's leases have ended, at most that license's lease time.
- A longer lease time makes the server easier to restart without users noticing, and makes that wait longer by the same amount.

## Borrowed seats on elm-server are written to a signed record

**Choice.**

- Borrowed leases, which leave the network, are the one thing `elm-server` writes to disk.
- They go to an append-only record where each line is signed with the server's installation key.
- On start, the server checks the record and restores the borrows that have not ended.

**Reason.** A borrowing device is away from the network and cannot reclaim. Without a record, every restart would free its seat, and the server could lend it twice.

**Rejected.** Dropping borrowing on premises.

**Cost.** The customer's administrator owns the machine and can delete the record or set the clock forward. ElasticLM accepts this: the damage ends when the borrow would have ended, and the usage log keeps a trace.

For the record's files, lines, and how to verify it, see [Logs](../reference/logs.md).

## No high-availability pair for elm-server

**Choice.** ElasticLM has no redundant `elm-server` setup. The operating system's service manager restarts the server.

**Reason.**

- Clients renew every third of the lease time. So when the server stops, every lease has from two thirds to all of its length left: from about 6 minutes 40 seconds to 10 minutes with the default 10 minutes.
- `elm-server` aims to listen within 1 second of starting. On GitHub Actions' Linux runner (`ubuntu-latest`) it took from about 0.1 to 0.35 seconds.
- Reclaim then restores the state.
- A failed renewal is retried at most every 60 seconds, so a machine that stays down for more than about 5 minutes 40 seconds can stop apps.
- One that stays down for more than 10 minutes stops every app that holds only normal leases. Borrowed leases last until their own end.

**Rejected.** A cluster of servers that must agree, or independent servers that split the seats between them. Both are heavy to build and to run.

## Limiting what a server's own key can do

**Choice.** The customer's administrator controls the machine `elm-server` runs on and can take out its installation key. So ElasticLM does not trust that key beyond what the vendor signed:

- The client checks every lease against the server license:
  - the right product and server;
  - a feature and seat count within the license;
  - a length no longer than the license allows;
  - an end that comes neither after the server license's own end plus its grace period, nor after the feature's own end.
- The server license expires (by default after 30 days) and is refreshed from `elm-service`. Each refresh checks the server's `seq`, so a copied server is found.
- The client accepts the server's TLS certificate when the operating system trusts it, or when its key matches the key the server license names. The server's administrator decides which kind of certificate the server uses, not the app developer.
- The app developer cannot know which kind each customer's server uses, so the client takes either.

**Reason.**

- A server whose key has been taken can sign leases only inside the server license's bounds.
- A copied server is found once both copies have refreshed.
- The bounds hold for each lease, not for their number. With the key, leases can be signed for more seats than the server license grants. This lasts until the vendor stops renewing the server license and its expiry plus grace period pass ([the security model](security-model.md#on-the-customers-license-server)).

**Rejected.** A long-lived server license, which would let a taken key or a copied server be used for good.

**Cost.**

- A server that cannot refresh stops lending when its server license's grace period ends.
- A copied server is found only when both copies have refreshed since the copy was made.
- With online refresh and the defaults, that is from soon after the copy up to about 10 days later ([the security model](security-model.md#on-the-customers-license-server)).
- A server license issued by hand with `elm` is never refreshed. Only its expiry, or the revocation of the signing key that signed it, ends a copy's use.

## The administration API of elm-server listens on a socket file, not a port

**Choice.** The local administration API of `elm-server`, which the `elm server` commands use, listens only on a socket file in the server's data folder. This is a Unix domain socket: a file that programs on the same machine connect through. It is the same on Windows, Linux, and macOS, and the API has no TCP port.

**Reason.**

- The commands send the administrator token only to a file in the folder that also holds the token. Only the users that the folder admits can create a file there.
- A loopback TCP port can be taken by any local user's program while the server is stopped. That program would then receive the token.
- A web page in a browser on the machine can also send requests to a loopback port.

**Rejected.** A loopback TCP port.

**Cost.**

- On Windows, `elm-server` and the `elm server` commands need Windows 10 version 1803 or Windows Server 2019, or later.
- The path of the data folder has a limit on its length ([Data folder](../reference/server-configuration.md#data-folder)).
- As with a loopback port, the `elm server` commands run only on the server's machine.

## HTTPS and JSON, not gRPC

**Choice.** Clients and servers talk JSON over HTTPS under `/v1/`, with errors in RFC 9457 problem form.

**Reason.** HTTPS and JSON pass through proxies and company networks, need no heavy dependency, and work under NativeAOT. gRPC was rejected for the dependency it adds and for passing less easily through company networks.

## NativeAOT single binaries, net10.0 only

**Choice.**

- Everything is written in C# for `net10.0` and published with NativeAOT.
- `libelasticlm` is the .NET client published as a NativeAOT shared library with a C ABI.
- The SQLite engine is built into `elm-service`.

**Reason.** A single binary is easy to install, copy, and check against its published hash. The sizes of the `linux-x64` builds, measured on GitHub Actions' Linux runner (`ubuntu-latest`), are about:

| Binary | Size |
| --- | --- |
| `elm-service` | 27 MB |
| `elm-server` | 13 MB |
| `elm` | 8 MB |
| `libelasticlm` | 7 MB |

On the same runner, verifying one license file took from about 0.09 to 0.11 ms.

**Rejected.**

- Targeting .NET 8 as well: its support period ends two years before that of .NET 10, and NativeAOT support in .NET 10 is further along.
- Writing parts in another language, such as a client or a key library in Rust:
  - a server that loads a library written in another language cannot be a single binary;
  - every string and buffer that crosses the boundary needs agreed rules for termination and freeing.

  Native callers get `libelasticlm` instead, which is .NET code published as a NativeAOT shared library.
- SQLite as a separate library beside `elm-service`: that breaks the single binary.

**Cost.**

- The Linux builds need glibc 2.28 or later, and the macOS builds macOS 12.0 or later.
- On Windows, `elm-server` and the `elm server` commands need Windows 10 version 1803 or Windows Server 2019, or later, because of [the socket file of the administration API](#the-administration-api-of-elm-server-listens-on-a-socket-file-not-a-port).
- The executables and `libelasticlm` carry no Authenticode or Developer ID signature (the `osx-arm64` files carry only the ad-hoc signature that the linker adds). You check them with the published `SHA256SUMS` and the build provenance attestations instead.

## Cryptography from the base class library only

**Choice.** All cryptography comes from `System.Security.Cryptography`. The parts that ship in the app (`ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`) have no outside package at all.

**Reason.** Every cryptography package is code and a supply chain that the vendor's app must trust. The base class library is maintained with the runtime and is already in every .NET app.

**Cost.** Algorithms the base class library lacks are out of reach: that rules out Ed25519, and ML-DSA where .NET 10 does not support it.

## elm-service storage: SQLite or PostgreSQL

**Choice.** `elm-service` runs on SQLite (one node) or PostgreSQL (one or more nodes). Seat and activation counts are made under a lock:

- on PostgreSQL, an `UPDATE` of the license row locks it for the transaction;
- on SQLite, the transaction takes the write lock at once (`BEGIN IMMEDIATE`).

**Reason.**

- Counting without a lock lets two concurrent requests both see a free seat and go over the count.
- SQLite needs nothing beside the binary.
- PostgreSQL lets several nodes share one database.

**Cost.** SQLite runs on one node only; for more than one node, run PostgreSQL.

## The admin UI: a backend-for-frontend login and a small SPA

**Choice.**

- The admin UI is a static single-page app built with Preact and embedded in `elm-service`.
- Login goes through the service (a backend for frontend). The service runs the OIDC authorization code flow with PKCE and gives the browser only an `HttpOnly` session cookie, `__Host-elm-session`.

How a sign-in goes:

```mermaid
sequenceDiagram
    participant B as Browser
    participant S as elm-service
    participant I as Identity provider
    B->>S: Sign in to the admin UI
    S-->>B: Send to the identity provider<br/>(authorization code flow with PKCE)
    B->>I: The administrator signs in
    I-->>B: Send back to the service with a code
    B->>S: The code
    S->>I: Exchange the code for tokens
    I-->>S: Tokens
    Note over S: The service checks the ID token, decides the role, and makes a session
    S-->>B: Only the session cookie __Host-elm-session<br/>(HttpOnly, Secure, SameSite=Lax)
    B->>S: A request that changes state:<br/>the session cookie and a custom header
```

**Reason.**

- No token is in the browser, so script injected into the page has nothing to steal.
- RFC 10017 strongly recommends this pattern for business apps.
- Preact is small, and it saves writing state handling and rendering by hand.

**Rejected.**

- A single-page app that holds the access token itself.
- `SameSite=Strict` cookies, which are not sent on the first page after the identity provider sends the user back. The service uses `SameSite=Lax` and requires a custom header on every request that changes state.

## What these choices ask of you

| Choice | What it costs | What you must do |
| --- | --- | --- |
| Signed, not encrypted | License contents are readable. | Keep private data out of `meta`. |
| Certificates judged at `iat` | A leaked signing key can backdate tokens. | Keep the revoked key list in the trust store current, and ship app updates when a key leaks. |
| Short-lived tokens | Revocation waits for the token's end; tokens without an expiry cannot be revoked. | Choose `tokenLifetime` and `gracePeriod` for how fast revocation must work; avoid tokens without an expiry. |
| Installation key as identity | A copy made by a device administrator (or, with the default user scope, the device's user) is the same device. | Use `deny` where copying matters; know that offline-only copies are not found. |
| Leases in memory on `elm-server` | New users can wait up to one lease time after a restart, or, after a restart that follows a replacement by a server license with a shorter lease time, until the earlier license's leases have ended. | Run the server under a service manager; pick `leaseDuration` with both waits in mind. |
| Server license with an expiry | A server that cannot refresh stops lending. | Let the server refresh online, or carry refresh files in time. |
| No Authenticode or Developer ID signature | The operating system cannot name the publisher. | Check downloads against `SHA256SUMS` and their attestations. |

The [security model](security-model.md) lists every accepted threat in one place.
