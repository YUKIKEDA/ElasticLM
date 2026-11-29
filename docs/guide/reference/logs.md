---
sidebar_position: 5
---

# Logs

This page lists what ElasticLM's logs hold:

- the signed usage log of `elm-server` and `elm-service`;
- the signed borrow record of `elm-server`;
- the hash-chained audit log of `elm-service`;
- the operational log of both programs, which is not signed. It comes first.

For each log it gives the files, the line and row formats, every event and action, and how to verify the log.

It is for administrators who read, keep, or hand over these logs, and for anyone who checks them for tampering. What the signatures protect against, and what they do not, is in the [Security model](../explanation/security-model.md).

## Operational log

While they run, `elm-server` and `elm-service` write messages about their own work to standard output, with the .NET console logger.

- This log is not signed.
- The programs do not keep it in a file. To keep it, capture standard output, for example with the service manager or the container runtime that starts the program.
- As a Windows service, `elm-server` writes to the Windows event log instead ([`elm-server` as a Windows service](#elm-server-as-a-windows-service)).

Each message takes two lines: the level (`dbug`, `info`, `warn`, `fail`, or `crit`), the category, and the event number, then the message, indented. For example:

```text
info: elm-server[2]
      server.stopped: 0 leases were not returned
```

| Category | Messages |
| --- | --- |
| `elm-server` | The server's own work: its start and stop, leases, clones, refused proofs, request bodies it could not read, administration requests, license reloads and renewals, and problems of the usage log and the borrow record. Every message is listed in [Messages of `elm-server` and `elm-service`](#messages-of-elm-server-and-elm-service). |
| `elm-service` | The service's own work: its start and stop, the database, signing key certificates, the usage log, the admin UI's sign-in, trials, refused proofs, and request bodies it could not read. Every message is listed in [Messages of `elm-server` and `elm-service`](#messages-of-elm-server-and-elm-service). |
| `Microsoft.Hosting.Lifetime` | The web host's start and stop: each address and socket file it listens on (`Now listening on: …`), `Application started. Press Ctrl+C to shut down.`, the hosting environment, the content root path, and `Application is shutting down...`. |
| `Microsoft.Extensions.Hosting.Internal.Host` | The error `Hosting failed to start`, with the exception, when the program cannot listen. |
| `Microsoft.AspNetCore.Routing.EndpointMiddleware` | For each request that reaches an endpoint, its method and route pattern, before and after it runs: for example `Executing endpoint 'HTTP: GET /v1/nonce'` and `Executed endpoint 'HTTP: GET /v1/nonce'`. A value in the path stays a placeholder, such as `{id}` in `HTTP: DELETE /admin/v1/leases/{id}`. |
| `Microsoft.AspNetCore.Server.Kestrel` | The error `An unhandled exception was thrown by the application.`, with the IDs of the connection and the request and the exception, when a request fails inside the program. When it is not written is in [Entries that are not written](#entries-that-are-not-written). |
| `Microsoft.AspNetCore.DataProtection.KeyManagement.XmlKeyManager` | `elm-service` with the admin UI's sign-in only, at the start that makes a key for it: `Creating key {…} …` and the warning `No XML encryptor configured. Key {…} may be persisted to storage in unencrypted form.` The service encrypts these keys itself before it stores them, as [Sign in with OIDC](../how-to/sign-in-with-oidc.md) explains. |

### Log level

The level is `Information` by default. To change it, set the environment variable `Logging__LogLevel__Default` to `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, or `None`: for example, `Logging__LogLevel__Default=Warning` writes only warnings and errors.

At the default level, no entry holds the path, the query string, or a header of a request. At `Debug`, two more categories quote requests:

- `Microsoft.AspNetCore.Routing.Matching.DfaMatcher` writes the path of each request, as in `No candidates found for the request path '…'`.
- `Microsoft.AspNetCore.Server.Kestrel.BadRequests` writes the part of a request that Kestrel refused, such as `Invalid request line: '…'` or `Invalid request header: '…'`, with control characters written as `\x0D`.

### Messages of `elm-server` and `elm-service`

Messages of `elm-server`:

- The start and the stop. The start gives the port, the public URLs, the key ID, the server license ID, and the end of the reclaim window.
- Each lease acquired, released, or reclaimed.
- Detected clones.
- A refused request proof, with the check that failed:

  ```text
  A request proof was refused (<route>): <reason>
  ```

  - The route is the method and the route's pattern, such as `POST /v1/leases/{id}/renew`.
  - The reason is one of the server's own sentences, such as `The request proof is for another body.`
  - The answer to the client does not say which check failed.
- A request to a lease route whose body could not be read, because of a bad chunk or because it came too slowly:

  ```text
  A device request (<route>) could not be read (<status>); the connection was closed.
  ```

  - `<status>` is `400` for a bad chunk and `408` for a body that came too slowly.
  - After it, the connection is closed and the client gets no answer.
- Administration requests.
- License reloads and failed license renewals.
- A new server license that the borrow record cannot record, as this error with its exception, whether the reload was asked for or came from an automatic renewal:

  ```text
  The borrow record cannot record the new server license; the old license stays.
  ```

- A usage log that cannot be written, or whose chain could not continue at the start.
- A file with the name of a usage log file or a borrow record but no real date and time.
- A borrow record that cannot be written.
- A borrow record set aside.
- An unfinished borrow record file removed at the start.
- The server's limit of early returns in 30 days reached:

  ```text
  The server reached its limit of <N> early returns in 30 days; early returns are refused at least until <time>.
  ```

  - `<time>` is in UTC, with seven digits after the seconds and the offset `+00:00`, such as `2026-12-14T09:30:00.0000000+00:00`.
  - It is written at the first refusal, then at the first refusal 30 days or more after the last warning.
  - The server keeps the time of the last warning in memory only. So after a restart, while the limit still holds, the first refusal writes the warning again.
- A failed cleanup.

Messages of `elm-service`:

- The start and the stop. The start gives the address, the database, the signing key, and the end of its certificates.
- The database schema versions applied.
- Signing key certificates that end within 30 days.
- Where the usage log is.
- Audit log rows and admin UI sessions removed.
- Failed periodic tasks and database requests.
- A license file or lease that could not be signed.
- A usage log that cannot be written, or whose chain could not continue at the start.
- A file with the name of a usage log file but no real date and time.
- The keys of the admin UI's sign-in made or skipped.
- Refused API keys of inactive administrators.
- A product that reached its limit of trials in 24 hours, as this warning (event 22):

  ```text
  The product <code> (<product ID>) reached its limit of <N> trials in 24 hours; new trials are refused at least until <time>.
  ```

  - The time is UTC, as `MM/dd/yyyy HH:mm:ss +00:00`.
  - Each node writes it at the first refusal, and then once 24 hours have passed since that node's last warning about the product.
  - So a second time the product reaches its limit within those 24 hours writes nothing, and refusals can go on past the time it gives.
- Refused admin UI sign-ins and an identity provider that cannot be reached, as warnings (see [Admin UI sign-in failures](#admin-ui-sign-in-failures)).
- Administration requests whose body could not be read. After it, the connection is closed without an answer:

  ```text
  The request of an administration call (<action>) could not be read (<status>); the connection was closed.
  ```

- A refused request proof, with the check that failed, as on `elm-server` (`A request proof was refused (<route>): <reason>`), for the routes of devices, `POST /v1/offline`, and `POST /v1/admin/offline`.
- A request to a route of devices or to `POST /v1/offline` whose body could not be read, as on `elm-server` (`A device request (<route>) could not be read (<status>); the connection was closed.`).
- At the `Debug` level, why an access token was refused, as `An access token was refused: <reason>` (see [Refused access tokens](#refused-access-tokens)).
- Keys of the identity provider that cannot be read when the service checks an access token, as this warning (event 13):

  ```text
  The identity provider's keys cannot be read: <reason>
  ```

### Entries that are not written

`Microsoft.AspNetCore.Server.Kestrel` does not write the error `An unhandled exception was thrown by the application.` in these cases:

- A request body that came as a bad chunk or too slowly. The program writes `A device request (<route>) could not be read …` or `The request of an administration call … could not be read …` instead (see the messages of `elm-server` and `elm-service` above).
- A caller that resets the connection in the middle of a request body.

The web host's own entries for each request, `Request starting …` and `Request finished …`, are not written. They hold the request's path, query string, and `Host` header, so the programs never write their category, `Microsoft.AspNetCore.Hosting.Diagnostics`, below `Warning`.

- No setting under `Logging` lowers that, whether it names the category, a pattern with `*` that covers it, the provider `Console` or `EventLog`, or `Default`.
- A setting that asks for a level above `Warning`, such as `None`, still applies to it.

The admin UI's sign-in is run by the OpenID Connect handler, a component of ASP.NET Core, whose entries have the category `Microsoft.AspNetCore.Authentication.OpenIdConnect.OpenIdConnectHandler`. `elm-service` does not write these entries at any level: they quote the `error`, `error_description`, and `error_uri` of a return to `/auth/callback`, line breaks included, and the value of a cookie that the request sent. No setting under `Logging` brings them back, in any of the forms above.

The administration API's OIDC access tokens are checked by the JwtBearer handler of ASP.NET Core, whose entries have the category `Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerHandler`. `elm-service` does not write these entries at any level either: their reasons quote the `kid` and the `iss` of a token that anyone who reaches the administration API can send.

### Admin UI sign-in failures

Why a sign-in failed is in two warnings of `elm-service`, in place of the entries of the OpenID Connect handler:

```text
An admin UI sign-in was refused: <reason>
The identity provider cannot be reached for the admin UI's sign-in: <reason>
```

Apart from the identity provider's own answers, described below, a reason holds no text of the request. The reason is one of these:

- When the identity provider comes back to `/auth/callback` with an `error`:
  - `the identity provider answered <code>`, if the code is one of the 16 error codes of an authorization response that RFC 6749 and OpenID Connect Core define, such as `login_required`, matched case-sensitively;
  - `the identity provider answered an error code that is not registered`, for any other code.

  The service writes the code from its own list, not the text it received.
- Any other reason is a fixed sentence or the message of the failure, followed by the messages of its inner exceptions, each after ` ---> `.

When the identity provider's token endpoint refuses the service, for example, the reason reads:

```text
Message contains error: 'invalid_client', error_description: 'error_description is null', error_uri: 'error_uri is null'.
```

The error and its description there are the identity provider's answer, written as it came. So a value of the request that the identity provider quotes in its answer, such as the code sent to `/auth/callback`, appears there too.

No entry holds these; look for them in the identity provider's own log:

- the `error_description` or the `error_uri` of a return to `/auth/callback`;
- the HTTP status code of an error that the token endpoint answered in JSON.

### Refused access tokens

Why a token was refused is in this `Debug` entry of `elm-service`, in place of the entries of the JwtBearer handler:

```text
An access token was refused: <reason>
```

The reason is one of these:

- the code of the library's message, such as `IDX10503` for a key that is not found, `IDX10205` for another issuer, or `IDX10230` for a token past its lifetime;
- the service's own sentence, such as `The token's typ is not at+jwt or JWT.`;
- `no token`;
- `the access token is not valid`.

It never holds a value of the token, so the `kid` or the `iss` that a refused token named is no longer in the log. To find out why a token of your own was refused:

1. Decode its header and payload (they are base64url JSON).
2. Compare the `kid` with the keys of the identity provider, and the `iss` with `oidc.issuer`.

### Errors at start

The error that stops a program before it starts is not part of this log:

- `elm-server` writes `error:` and the reason to standard error (as a Windows service, to the event log too).
- `elm-service` writes the reason to standard error.

The exit codes are in [elm-server configuration](server-configuration.md#command-line-and-exit-codes) and [elm-service configuration](service-configuration.md#command-line-and-exit-codes).

### `elm-server` as a Windows service

When `elm-server` runs as a Windows service, its standard output and standard error reach nobody, so it writes to the Application log of Windows instead, with the source `elm-server`:

- The operational log: each message becomes an entry whose event ID is the message's event number, such as 2 for `server.stopped: 0 leases were not returned`.
  - By default only the entries from `Warning` up are written, because the `Information` entries of each request would fill the Application log. So the start and the stop of the server (`server.started: …` and `server.stopped: …`) are not there by default.
  - To change the level of the event log, set it for the provider `EventLog`:
    - `Logging__EventLog__LogLevel__Default=Information` changes every category except `Microsoft.AspNetCore.Hosting.Diagnostics`, which stays as described above.
    - `Logging__EventLog__LogLevel__elm-server=Information` changes only the server's own, leaving the others at `Warning`.
  - A setting for all providers, such as `Logging__LogLevel__Default`, does not change the event log.
- The line of a start that fails: the `error:` line that ends with exit code 1 or 2 is also written as an error with event ID 50. When the server license is missing, this line gives the installation key's thumbprint and the machine fingerprints.

The first entry registers the source `elm-server`, which needs an administrator's rights; LocalSystem has them.

- Where the source cannot be registered, nothing is written to the event log. .NET then tries to write the one entry `Unable to log .NET application events.` with the source `Application`.
- For a service that runs as a normal user account, an administrator registers the source first.

On Windows 11, every user who signs in to the machine can read the Application log, while standard output and standard error reach only the program that starts the server.

## Usage log

The usage log records leases, borrows, refusals, and events of the program that writes it, such as its starts and stops. It is a record for audits and billing questions: the seat count does not depend on it, and a failure to write it goes to the operational log without failing the request.

### Who writes it and where

| Program | When | Files | Setting |
| --- | --- | --- | --- |
| `elm-server` | Always | `<name>-<UTC time>.jsonl` beside the path in `log.usage` | `log.usage` (`ELM_LOG_USAGE`) |
| `elm-service` | Only on a node with `usageLog.directory` set | `usage-<node>-<UTC time>.jsonl` in that folder | `usageLog.directory` (`ELM_USAGELOG_DIRECTORY`) |

- On `elm-server`, `<name>` is the file name of `log.usage` without its extension. The default `usage.jsonl` gives `usage-<UTC time>.jsonl`.
- A relative path in `log.usage` is under the server's data folder (`dataDirectory`).
- On `elm-service`, `<node>` is the node name, `node.name` (`ELM_NODE_NAME`).
- On `elm-service`, each node has one chain. The node also holds `usage-<node>.lock` while it writes.
- The UTC time in a name has the form `yyyyMMddTHHmmssfffZ`, for example `usage-20270125T093000123Z.jsonl`. Names sort in time order: a new file is never named before the newest one, even when the clock went back.
- A new file starts at each start and at each new UTC day.
- A file whose name has this form but whose digits are not a real date and time, such as month 13 in `usage-20271301T000000000Z.jsonl`, is not a file of the log.
  - The program does not read it, and its name does not decide the name of the next file.
  - At each start, and once in each UTC day while it runs, the program writes this warning to the operational log:

    ```text
    The file <name> has the name of a usage log file but no real date and time; it is not read as one.
    ```

  - The program leaves the file where it is. To stop the warning, move the file out of the folder or delete it.
  - `elm log verify` does not verify such a file in a folder. It names the file in a warning:

    ```text
    warning: <name>:0: The file's name has the form of a log file's name but no real date and time; the file was not verified.
    ```

    It still verifies the file when the file's own path is given.
  - A file of the log renamed to such a name goes unverified in a folder, as a deleted file would.
    - Renaming hides no more than deleting does: only the newest files can drop out this way, as when they are deleted.
    - A file renamed in the middle breaks the link of the file after it, which `elm log verify` reports as an error.
- No file name comes after the time `99991231T235959999Z`. When the newest file has that time in its name, the program does not start. The error says that the usage log cannot be written, and ends with:

  ```text
  No file name comes after <name>, the newest file of the log.
  ```

  Move that file out of the folder, and start the program again.
- A node of `elm-service` does not start when another node of the same name already writes in the folder. Each node writes only its own files; collecting the files of every node is the operator's job.
- A new file is written as `<name>-<UTC time>.jsonl.partial` and takes its name once its first line and its signature are on the disk.
  - A start removes such a file of this log that a stop left behind: it holds no event line.
  - Only a file whose name without `.partial` is a file name of this log is removed. So a node of `elm-service` leaves the files of another node whose name starts the same way.
- Old files stay until the operator deletes them.
- `elm-server` also keeps the borrow record, `borrows-<UTC time>.jsonl` in its data folder. It is a separate log, described in [Borrow record (elm-server)](#borrow-record-elm-server).

The life of one file of the usage log:

```mermaid
stateDiagram-v2
    [*] --> Partial: a start or a new UTC day
    Partial: name-UTC time.jsonl.partial
    Partial --> Named: first line and its signature on the disk
    Partial --> Removed: a stop left it, the next start removes it
    Partial --> Removed: a write failed while it was started
    Named: name-UTC time.jsonl
    Named --> Closed: a new UTC day or a normal stop, after an auth line
    Named --> Closed: a write failed, the next write starts a file with chain.reset
    Closed --> [*]: the operator deletes it
    Removed --> [*]
```

A program that ends without a normal stop writes no last `auth` line: the lines after the last signature stay in the file, and `elm log verify` warns about them (see [Verifying the usage log](#verifying-the-usage-log)).

### Line format

Each line is one JSON object followed by a line feed (JSON Lines). Every line starts with these members:

| Member | Value |
| --- | --- |
| `type` | The event or line type. |
| `ts` | The time, in Unix seconds. |

The other members depend on the type. For example, a lease granted by `elm-server` (fake values):

```json
{"type":"lease.acquired","ts":1800000000,"lic":"LIC-0042","feat":"pro","n":1,"key":"q3V9xYc0lJm2nRtA8sKdE4fGhUiOpWzX1bN5vC7eY6M","lease":"Xk2bQ9rT4mVn8sLp0wZa1g","host":"ws-12","user":"alice","app":"2.1.0"}
```

### Signed lines and the chain

How the first lines and the `auth` lines link the files of one chain:

```mermaid
flowchart LR
    subgraph F1["A file"]
        S1["chain.start or chain.reset<br/>with the key members"] --> A1["first auth line"]
        A1 --> E1["event lines"]
        E1 --> L1["last auth line<br/>prev: SHA-256 of the auth line before it"]
    end
    subgraph F2["The next file: the chain continues"]
        S2["chain.start<br/>prev: file and auth"] --> A2["first auth line"]
        A2 --> E2["event lines"]
    end
    subgraph F3["A later file: the chain cannot continue"]
        R3["chain.reset<br/>prev: file and first, reason"] --> A3["first auth line<br/>n = 1, prev empty"]
    end
    L1 -- "prev.auth: SHA-256 of the last auth line" --> S2
    A2 -. "prev.first: SHA-256 of the first auth line" .-> R3
```

| Type | Where | Members |
| --- | --- | --- |
| `chain.start` | First line of a file that continues the chain of the previous file | `stream` (`usage`); `prev`: `file` (the previous file's name: the newest file of the log before this one) and `auth` (the SHA-256 of its last `auth` line, base64url); `prev` is left out when there is no previous file; then the key members below. |
| `chain.reset` | First line of a file whose chain cannot continue: the previous file cannot be read, has no signature in its last 1 MiB, or a write failed | `stream` (`usage`); `prev` (see the notes below the table); `reason`; then the key members below. |
| `key.changed` | `elm-server` only, when the server license changes while it runs | `license` (the new server license file), `key` (the new public key, as a JWK). The next signature is still made with the old key; later ones use the new key. |
| `auth` | At six points; see the notes below the table | `sig`: an `elm-log+jws` token. |

Notes on `chain.reset`:

- `prev` holds `file` (the previous file's name, as for `chain.start`) and `first` (the SHA-256 of the previous file's first `auth` line, base64url).
  - `first` is empty when the previous file's head holds no `auth` line, and left out when the file cannot be read.
  - `prev` is left out when there is no previous file.
  - `prev` has no `auth`: the chain does not continue.
- Signature numbering starts again at 1.
- The previous file can differ from the file that `reason` names. In these two cases, the previous file is the file before the one that `reason` names:
  - after a write failed on a new file that could not be created;
  - after `--set-aside-broken-records`.

Notes on `auth`: an `auth` line is written

- after the first lines of each file;
- right after a `key.changed` line;
- after every 100 lines;
- every 60 seconds when lines are pending;
- before a file is closed;
- on an administrator's order.

At a start, the program reads the last 1 MiB of the previous file from its end and continues the chain from the first `auth` line it finds. It passes over the lines after that one, whatever they hold: a line cut in the middle, text that is not JSON, or JSON that is not an `auth` line. When it has to start with `chain.reset`, it also writes a warning with the reason to the operational log.

The `reason` of a `chain.reset` names a file by its name, without its folder. That file is the previous file, except after a write failed on a new file that could not be created, and after `--set-aside-broken-records` (see the notes on `chain.reset` above):

| `reason` | When |
| --- | --- |
| `the previous file <name> cannot be read` | The previous file cannot be opened or read. |
| `no signature was found at the end of the previous file <name>` | The last 1 MiB of the previous file holds no `auth` line. |
| `a write to <name> failed` | A line or a signature could not be written to the file `<name>`; the next write started this file. See the notes below the table. |
| `the broken record <name> was set aside by the operator` | Borrow record only: the server was started with `--set-aside-broken-records` and set the file `<name>` aside. |

Notes on `a write to <name> failed`:

- When the failure came while a new file was being started, that file was removed. Then:
  - if the file before it had been closed with its last signature, the next file continues the chain from it with `chain.start` instead;
  - if the new file was itself a `chain.reset` after a failed write, the next file keeps that earlier reason.
- The operational log has the cause. When a license reload could not be written to the borrow record, the answer to the reload has it.

The key members of the first line say which key signs the file:

| Program | Members |
| --- | --- |
| `elm-server` | `license` (the server license file) and `key` (here the server's public key as a JWK, not a [thumbprint](../explanation/devices-and-proofs.md#the-installation-key)). The server signs with its installation key. |
| `elm-service` | `node` (the node name) and `certificates` (one to four `elm-cert+jws` certificates of the service's signing key for logs). |

The payload of an `auth` token:

| Member | Value |
| --- | --- |
| `ver` | `1`. |
| `iat` | The time of signing, in Unix seconds. |
| `jti` | A unique ID of the signature. |
| `stream` | `usage` or `borrows`. |
| `n` | Here the number of this signature in the chain, from 1, not a seat count. |
| `prev` | The SHA-256 of the previous `auth` line, line feed included, base64url; empty at the start of a new chain. |
| `digest` | The SHA-256 of the lines this signature covers, line feeds included, base64url. |
| `lines` | The number of lines covered. |

The administrator's order to sign now: `elm server seal` or `POST /admin/v1/log/seal` on `elm-server`, and `POST /v1/admin/usage-log/seal` on `elm-service`.

### Events of `elm-server`

Lease lines carry `lic` (the server license ID), `feat` (the feature), `n` (the seats), `key` (the thumbprint of the client's installation key), and `lease` (the lease ID), where the event knows them. `code` and `result` hold an error code name, such as `ELM_NO_SEATS`; the codes are listed in [Error codes](error-codes.md).

| Type | Written when | Members |
| --- | --- | --- |
| `lease.acquired` | A lease is granted | `lic`, `feat`, `n`, `key`, `lease`; `host` and `user` when the client sent them; `app` when sent |
| `borrow.started` | A borrow is granted | As `lease.acquired` |
| `overage` | A grant puts the seats in use above the licensed seats | `lic`, `feat`, `n`, `key`, `lease`, `inUse` |
| `lease.renewed` | A lease is renewed | `lic`, `key`, `lease`, `cloneFlagged` |
| `lease.released` | The client releases a lease, or an administrator force-releases one | `lic`, `feat`, `n`, `key`, `lease` |
| `borrow.returned` | The client returns a borrow early | `lic`, `feat`, `n`, `key`, `lease` |
| `lease.expired` | A lease expires without renewal | `lic`, `feat`, `n`, `key`, `lease` |
| `borrow.expired` | A borrow reaches its end | `lic`, `feat`, `n`, `key`, `lease` |
| `lease.reclaimed` | A client reclaims a lease after a server restart | `lic`, `key`, `lease`, `cloneFlagged` |
| `lease.denied` | Refused acquisitions, renewals, reclaims, and early returns, and refused releases of leases stopped as clones, counted every 60 seconds and at stop | `feat` (see the notes below the table), `code`, `count` |
| `admin.denied` | Administration requests without the right token, counted every 60 seconds and at stop | `code` (`ELM_UNAUTHORIZED`), `count` |
| `admin.action` | An administration request with the right token | `action`, `target`, `result` (see the notes below the table) |
| `server.started` | The server starts | `lic`, `key` (here the server's key ID: the thumbprint of the server's own installation key, not a client's), `borrows` (the borrows restored) |
| `server.stopped` | The server stops | `leases` (the leases not returned) |
| `records.set_aside` | The server, run with `--set-aside-broken-records`, moved a broken borrow record aside at start, before it listens; the line is there also when the start then fails to listen | `file` |
| `license.refreshed` | The server license was renewed from `elm-service` | `lic`, `token` (the token ID), `seq` |
| `license.refresh_failed` | Renewing the server license failed | `stage` (`start`, `write`, `reload`, or `service`), `code` |

Notes on the members:

- `feat` of `lease.denied`:
  - for an early return, or a release refused with `ELM_CLONE_DETECTED`, the feature of the lease;
  - for an acquisition, the feature asked for when the server license grants it.
- `admin.action`:
  - `action` is `status`, `leases`, `release`, `reload`, or `seal`.
  - `target` is the lease ID of `release`. It is absent when the request's ID does not have the form of a lease ID.
  - `result` is an error code name. It is `ELM_NETWORK_ERROR` when the connection was closed before the answer ended, and `ELM_INTERNAL_ERROR` when the operation failed inside the server.

A refusal line counts one kind (feature and code) for the period. Up to 100 kinds are counted in one period; beyond that, refusals are counted without their feature. A feature name that a request asks for and the server license does not grant is not written, so such refusals share one kind for each code.

### Events of `elm-service`

Lease lines carry these members:

- `lic`: the license ID.
- `prd`: the product's `code`, the product ID that apps and license files use, such as `acme-cad`. It is not the product's `id` in the administration API.
- `feat`: the feature.
- `n`: the seats.
- `key`: the thumbprint of the device's installation key.
- `lease`: the lease ID.
- `exp`: the lease's expiry in Unix seconds.

`code` holds an error code name; see [Error codes](error-codes.md). License keys are never written. Activations, administration, and clone detection are in the audit log, not here.

| Type | Written when | Members |
| --- | --- | --- |
| `lease.acquired` | A lease is granted | `lic`, `prd`, `feat`, `n`, `key`, `lease`, `exp`; `host` and `user` when the policy keeps them; `app` when sent |
| `borrow.started` | A borrow is granted | As `lease.acquired` |
| `lease.renewed` | A lease is renewed (a retry that returns the last token again is not written) | `lic`, `prd`, `feat`, `n`, `key`, `lease`, `exp` |
| `lease.released` | A lease is released | `lic`, `prd`, `feat`, `n`, `key`, `lease`, `by` (`device` or `admin`) |
| `borrow.returned` | A borrow is returned early, or released by an administrator | As `lease.released` |
| `lease.expired` | The cleanup removes an expired lease | `lic`, `prd`, `feat`, `n`, `key`, `lease` |
| `borrow.expired` | The cleanup removes an ended borrow | `lic`, `prd`, `feat`, `n`, `key`, `lease` |
| `lease.denied` | Acquisitions, renewals, and releases refused by the lease rules, counted every 60 seconds, at stop, and on a seal order; refusals for a bad proof, the rate limit (`429`), or the body size (`413`) are not counted | `feat` (the feature of the lease, or the feature asked for when the license grants it), `code`, `count` |
| `service.started` | The node starts, before it accepts requests | `node` |
| `service.stopped` | The node stops, or a start fails after `service.started` was written (for example, the node cannot listen) | `node` |

A line is written after the request's change is committed. An expired lease is written once, by the node whose cleanup removed it.

### Verifying the usage log

```text
elm log verify <files or folders>... [--product <ID>] [--node <name>] [--stream usage|borrows] [--trust <file>]... [--revoked <kid>]... [--license <ID>] [--json]
```

Every option is listed in [`elm log verify`](elm-cli.md#elm-log-verify). For the usage log:

- Give the log files, or folders of them. Files are verified in name order, oldest first.
- A folder stands for the files named `usage-<UTC time>.jsonl` in it, or with `--node`, `usage-<node>-<UTC time>.jsonl`. A folder does not find these files:
  - The files of `elm-service` without `--node`. When the folder holds no other usage log file, the error is `No usage log file was found; for elm-service's files, add --node <name>.`
  - The files of an `elm-server` whose `log.usage` has another name than `usage`, such as `server-<UTC time>.jsonl` for `server.jsonl`. Give the paths of those files instead.
- `--product` is needed for the log of `elm-server`, not for that of `elm-service`.
- `--node` picks a node's `usage-<node>-<UTC time>.jsonl` files in folders of `elm-service`'s usage logs. It is not allowed with file paths.
- `--license` names the server license that must have signed each file.
  - A file passes only when every server license whose key signed its lines is that one.
  - A server that reloads a server license with another ID while it runs goes on in the same file with the new key. So such a file holds two IDs and passes with neither.
  - A file that does not pass is an error, with one of these messages:
    - A file that holds one ID, another than the one given:

      ```text
      The file is signed by the key of server license <ID>, not of <expected ID> (--license).
      ```

    - A file that holds several IDs, also when one of them is the ID given:

      ```text
      The file is signed by the keys of server licenses <ID>, <ID>, not only of <expected ID> (--license).
      ```

    - A file of `elm-service`:

      ```text
      The file is a log of elm-service, not of server license <expected ID> (--license).
      ```

- `--json` writes `intact`, `files`, `entries`, `issues` (each with `file`, `line`, `severity`, `message`), and `licenses` (each with `file` and, for a server's log, `licenseIds`: an array of every server license that signed the file, in the order they first signed).

The command checks, in this order:

1. The key material of each first line, against the trust store at the time of that line: a server license for `elm-server`, certificates for logs for `elm-service`.
2. Every `auth` line, the chain inside each file, and the chain from file to file.

The text output gives, in this order:

- one line per issue, `error: <file>:<line>: <message>` or `warning: ...`;
- one line per file whose first line verified, `file: <file>: server license <ID>` or `file: <file>: elm-service`;
- `intact: <files> file(s), <lines> event line(s)` or `NOT INTACT: ...`.

The `file:` line names every server license that signed the file, in the order they first signed, separated by a comma and a space, such as:

```text
file: usage-20260115T093000000Z.jsonl: server license lic-a, lic-b
```

A file whose first line does not verify has an error and gets no `file:` line and no item in `licenses`.

When every file of the stream in a folder has a name with no real date and time, there is no file to verify. The command then writes their warnings to standard error, then this error, and exits with 2:

```text
No usage log file was found.
```

With `--stream borrows`, the error is `No borrows log file was found.`

| Exit code | Meaning |
| --- | --- |
| 0 | Intact: no errors. Warnings may be present. |
| 1 | Not intact: at least one error. |
| 2 | Invalid input, such as a path that is not a file or folder, or no log file found. |

Errors:

- A file that cannot be read, or is empty.
- A line that is not a JSON object (text that is not JSON, or JSON such as `[]` or `123`), or is longer than 1 MiB.
- A string that is not valid Unicode in a line's `type`, in a first line, in an `auth` line, or in a `key.changed` line (for example the escape `\ud800` without its pair).
- A first line that is not `chain.start` or `chain.reset`, or a chain line after the first line.
- Another stream, key material that does not verify, or a signature that is not by the file's key.
- A `digest` or line count that does not match, a break in `prev` or `n`, or no old-key signature after `key.changed`.
- A missing or cut file between files.
  - Before a file that starts with `chain.reset`, this covers a previous file that was deleted, or another file renamed to its name: the `chain.reset` line names the previous file and the hash of its first `auth` line.
  - For a file that starts with `chain.start` or `chain.reset`, when the first line names another file than the one before it. `<name>` is the file that the first line names, or `nothing` when it names none:

    ```text
    The file follows '<name>', not '<previous file>': a file is missing.
    ```

  - For a file that starts with `chain.reset`, when the previous file's first `auth` line is not the one the `chain.reset` line names:

    ```text
    The file follows another file named '<previous file>': that file was replaced or cut.
    ```

  - For a file that starts with `chain.start`, when the previous file's last `auth` line is not the one that the `chain.start` line names, or the previous file cannot be read or does not start with a chain line:

    ```text
    The link to '<previous file>' does not match its last signature: that file was cut or changed.
    ```

- A file that continues with another key than the previous file's last key, under another license.
- Files of a server and of `elm-service` mixed in one chain.
- For `elm-service`: a file that names another node, a first line without `node` (an error even without `--node`), or a `key.changed` line.

Warnings:

- `chain.reset` with its reason.
- Lines after the last signature.
- A last line cut in the middle, reported only when the file was read to its end, without an earlier error.
- A server that moved (another key of the same server license).
- An `elm-service` signing key that was replaced.
- A file in a folder whose name has the form of a log file's name but no real date and time, which is not verified.

These are not detected:

- Deleting or cutting the newest file, which has no next file.
- Deleting the oldest files: the first file given is taken as the start of the chain.
- Deleting the newest files, or cutting the newest one right after a signature line, while the program is stopped: its next start continues the chain from the newest file that is left.
- Cutting the file before a `chain.reset` at one of its signatures: a `chain.reset` does not name the previous file's last signature.
- When the `chain.reset` could not read the previous file (its `prev` has no `first`), another file renamed to that file's name.

## Borrow record (elm-server)

A borrowed client is away from the network and cannot reclaim its lease after a server restart. So `elm-server` writes every borrow and every early return to the borrow record, and reads it back at start: borrows that have not ended keep their seats across a restart. The record holds nothing else; the server keeps no database.

### Files

- `borrows-<UTC time>.jsonl` in the server's data folder (`dataDirectory`), with the same time form as the usage log, for example `borrows-20270125T093000123Z.jsonl`. Unlike the usage log, it has no setting of its own.
- A new file starts:
  - at each start;
  - when the server's timer, which runs once a minute, first runs on a new UTC day;
  - when that timer first runs after the file holds 1,000 event lines written as they happened: `borrow.started`, `borrow.returned`, and `leases.until`. The lines a file copied when it started are not counted.

- Because of these triggers, the borrows and returns of up to the first minute of a day can be in the file of the day before, and a day can have several files.
- After the chain line and its signature, a new file copies the borrows that have not expired and the early returns of the last 30 days. So the newest file alone holds the whole state.
- A copied line has the `ts` of the copy.
- A new file is written as `borrows-<UTC time>.jsonl.partial` and takes its name only when its first lines are signed and on the disk. A server that stops before that leaves the `.partial` file. The next start:
  - removes it;
  - reads the file before it, which holds every borrow and return;
  - writes this warning to the operational log:

    ```text
    The borrow record file <name> was left unfinished by a stop while it was started; it was removed, and the record was read from the file before it.
    ```

- Old files stay until the operator deletes them. The server reads only the newest one.
- As in the usage log, a file whose name has this form but no real date and time is not a file of the record. The warning in the operational log calls it `a borrow record file`.
- When the newest file has the time `99991231T235959999Z` in its name, the server does not start: the error says that the borrow record cannot be read or written. Move that file out of the data folder, and start the server again.
- A file set aside with `--set-aside-broken-records` is named `borrows-broken-<UTC time>.jsonl`, where the time has the form `yyyyMMddTHHmmssZ`. The server does not read it again.

### Line format and signatures

The lines are JSON Lines, and every line starts with `type` and `ts` (Unix seconds), as in the usage log. The record is signed with the same chain as the usage log of `elm-server`, with these differences:

- The stream is `borrows`, in the first line and in every `auth` token.
- The chain line is signed alone, so the first `auth` line is always the second line of a file.
- One `auth` line covers the copied lines that follow, and the borrows and returns written while the new file was being prepared.
- After them, an `auth` line follows every event line.
- Each `auth` line is flushed to the disk before the borrow or the return takes effect.
- The first line is `chain.start` or `chain.reset` with `license` and `key`, and the server signs with its installation key. When the server license changes while it runs, a `key.changed` line is written as in the usage log; when that line cannot be written, the record keeps the old license.
- When a line cannot be written, the borrow is refused with `ELM_INTERNAL_ERROR`, or the early return with `ELM_RETURN_NOT_ALLOWED`. The operational log has this error with the cause:

  ```text
  The borrow record cannot be written; the borrow or the early return is refused.
  ```

  The next line starts a new file with `chain.reset`.
- After `--set-aside-broken-records`, the next file starts with `chain.reset` whose `reason` names the file that was set aside: `the broken record <name> was set aside by the operator`.

#### Lines after the last `auth` line

A stop right after a write can leave event lines after the last `auth` line. At start, the server reads such a line when it is `borrow.started`, but not when it is `borrow.returned`: the client of such a return was not told that it succeeded.

### Events

| Type | Written when | Members |
| --- | --- | --- |
| `borrow.started` | Before a borrow is granted, and when a new file copies a borrow that has not expired | `lease`, `lic`, `seats`, `borrow`, `fp` |
| `borrow.returned` | Before an early return takes effect, and when a new file copies a return of the last 30 days | `id`, `key`, `fp`, `at` |
| `leases.until` | When a new file starts and leases that an earlier license or run issued can still be valid, and before a reloaded server license takes effect | `until` |
| `server.stopped` | Last, when the server stops normally (Ctrl+C, SIGTERM, or a stop by the service manager), after it stopped serving requests. It is not the usage log's `server.stopped`, which has `leases` | `at` |

| Member | Value |
| --- | --- |
| `lease` | The whole lease token of the borrow. |
| `lic` | The server license ID at the time of the borrow. |
| `seats` | The seats of the borrowed feature in the server license at the time of the borrow. |
| `borrow` | The server license's borrow limit at the time of the borrow, in seconds. |
| `fp` | The machine fingerprints that the client sent: an array of at most 8 strings. Anything else is read as no fingerprints. |
| `id` | The lease ID of the returned borrow. |
| `key` | The thumbprint of the client's installation key that borrowed it. |
| `at` | The time of the return, or of the stop, in Unix seconds. |
| `until` | The latest time at which a lease issued so far under an earlier license or by an earlier run can be valid, in Unix seconds. See the note below the table. |

The reclaim window after the next start does not end before `until`, unless every feature's seats are taken again earlier. [At start](#at-start) gives when it ends.

For example, an early return (fake values):

```json
{"type":"borrow.returned","ts":1800003600,"id":"Xk2bQ9rT4mVn8sLp0wZa1g","key":"q3V9xYc0lJm2nRtA8sKdE4fGhUiOpWzX1bN5vC7eY6M","fp":["3f2a9c4e1b7d40a8b6e5c2d9f0a1b3c4"],"at":1800003600}
```

`lic`, `seats`, and `borrow` let the server refuse an early return after the server license changed. The returns of the last 30 days count against the early returns that an installation key and each fingerprint may make (the server license's `brl`), and against those the whole server may take (its `sbrl`). The usage log has events of the same names with other members; the two logs are separate.

### At start

1. The server verifies the newest file as `elm log verify` does. The file's last key must be the server's own key, or a key of the same server license (the server moved to another machine). A record of another server counts as broken.
2. A broken record stops the start with exit code 1, and the message names the problem. With `--set-aside-broken-records`, the server renames the file, starts without its borrows, and writes `records.set_aside` with the file name to the usage log.
3. From an intact file, the server restores the borrows whose lease token it signed and that have not expired, less the returned ones.
   - It also takes two times:
     - the latest signed `leases.until`;
     - one lease time of the license that signed the end of the file, counted from the `at` of the file's last line when that is a signed `server.stopped`, and from this start otherwise.
   - The reclaim window lasts until the later of the two, when that is later than one lease time of the current license after this start.
   - It skips a `borrow.started` or `borrow.returned` line whose members are not as the table above gives them, or that holds a string that is not valid Unicode.

```mermaid
flowchart TD
    V["Verify the newest file as elm log verify does"] --> K{"Intact, and its last key is the server's own key<br/>or a key of the same server license?"}
    K -- "yes" --> R["Restore the borrows whose lease token it signed<br/>and that have not expired, less the returned ones"]
    R --> W["Reclaim window: until the later of the two times of step 3,<br/>when that is later than one lease time of the current license after this start"]
    K -- "no: a broken record" --> S{"--set-aside-broken-records?"}
    S -- "no" --> X["The start stops with exit code 1"]
    S -- "yes" --> A["Rename the file, start without its borrows,<br/>write records.set_aside to the usage log"]
```

The borrows in a file that was set aside, deleted, or edited are not counted until they end. An administrator who can write to the data folder can free borrowed seats this way; the traces are `records.set_aside` and `chain.reset` in the logs, or a missing file.

### Verifying the borrow record

```text
elm log verify <files or folders>... --product <ID> --stream borrows [--trust <file>]... [--revoked <kid>]... [--json]
```

The options, the output, the exit codes, and the errors and warnings are those of [Verifying the usage log](#verifying-the-usage-log). `--product` is needed: without it, the first line of each file is an error. `--node` is not allowed. A folder stands for the `borrows-<UTC time>.jsonl` files in it, not for the files set aside or for a `.partial` file a stop left behind; to check one of those, give its path.

## Audit log

`elm-service` records administration and device operations in an append-only table of its database. Each row is chained to the previous one by SHA-256.

### What is recorded

- Every authenticated call of the administration API, reads and refusals included, with the action of the call, also when the call ends without a whole answer.
  - A successful `GET /v1/admin/me` writes no row.
  - Neither does a request that the web server refuses before the service reads it, such as a path with a percent-encoded NUL character (see [Paths and methods](administration-api.md#paths-and-methods)).
- Calls without valid authentication, counted and written as one `auth.failed` row a minute. A call with an access token whose role claim maps to no role is counted there too, besides its own row.
- Admin UI sign-ins, sign-outs, and session changes.
- From devices: activations, deactivations, trials, and detected clones. Token refreshes and refused device requests are not recorded.

Secrets, such as API keys, are never written.

### Row fields

| Field | Value |
| --- | --- |
| `n` | Here the row number, not a seat count. |
| `ts` | The time. Stored as Unix seconds; the administration API returns it as `yyyy-MM-ddTHH:mm:ssZ`. |
| `actorType` | `apikey`, `oidc`, `system`, or `installation`. |
| `actorId` | For `apikey`, the API key ID. For `oidc`, the administrator's ID. For `system`, `setup` or `auth`. For `installation`, the thumbprint of the device's installation key. |
| `action` | The action, from the table below. |
| `target` | What the action acted on, or `null`. See the notes below the table. |
| `result` | `ELM_OK`, or the error code name of the refusal (see [Error codes](error-codes.md)). For a call that ended without a whole answer, see the notes below the table. |
| `ip` | The source address, or `null`. |
| `detail` | A JSON object with the action's details, or `null`. |
| `prev` | The hash of the previous row (32 bytes). |
| `hash` | The hash of this row (32 bytes). The administration API returns `prev` and `hash` in base64url. |

Notes on `target`:

- It is the ID of what the action acted on, such as a license, activation, lease, or session ID, or a usage log file name.
- For a successful `usagelog.list` or `usagelog.seal`, it is the name of the node that answered (`node.name`).
- An ID is written as the service parsed it, not as the path spelled it: a UUID in lowercase.
- An ID in the path that is not in the form of an ID, and a usage log file name that the node does not have, give `null`.

Notes on `result`:

- A call that ended without a whole answer has:
  - `ELM_NETWORK_ERROR` when the connection was closed or reset before the answer ended, also in the middle of the request body;
  - `ELM_MALFORMED` when the request body could not be read because of its form (for example, a bad chunk) on a connection that stayed open;
  - `ELM_NETWORK_ERROR` when the request body came too slowly;
  - `ELM_INTERNAL_ERROR` when the operation failed inside the service.
- A change that was already stored keeps its row with `ELM_OK`.
- The service can tell that the connection was closed only until it has handed over the whole answer. When the caller closes it after that, without reading the answer, the row has the operation's own result.

### Actions

| Action | Records |
| --- | --- |
| `admin.create` | An administrator was created at the first sign-in with OIDC; `detail` has `issuer`, `subject` (the value of the claim that `oidc.subjectClaim` names), `role`. |
| `admin.role` | An administrator's role changed at sign-in; `detail` has `from`, `to`. |
| `admin.list` | `GET /v1/admin/admins`. |
| `admin.disable` | `POST /v1/admin/admins/{id}/disable`. |
| `admin.enable` | `POST /v1/admin/admins/{id}/enable`. |
| `admin.me` | A refused `GET /v1/admin/me`. |
| `session.create` | An admin UI sign-in; `detail` has `replaced` and `evicted` sessions. A refused sign-in is `ELM_FORBIDDEN` with `issuer` and `subject` (the value of the claim that `oidc.subjectClaim` names). |
| `session.list` | `GET /v1/admin/sessions`; `detail` has `adminId`. |
| `session.revoke` | `DELETE /v1/admin/sessions/{id}`. |
| `session.logout` | An admin UI sign-out. |
| `apikey.create` | `POST /v1/admin/api-keys`, and the first key at setup (`actorType` `system`, `actorId` `setup`); `detail` has `name`, `permissions`, `expiresAt`, and at setup `owner`. |
| `apikey.list` | `GET /v1/admin/api-keys`. |
| `apikey.revoke` | `DELETE /v1/admin/api-keys/{id}`. |
| `audit.list` | `GET /v1/admin/audit`. |
| `audit.verify` | `POST /v1/admin/audit/verify`; `detail` has `intact`, `checked`. A call refused because another check runs has `result` `ELM_RATE_LIMITED` and no `detail`. |
| `auth.failed` | Failed authentications of the last minute (`actorType` `system`, `actorId` `auth`, `result` `ELM_UNAUTHORIZED`); `detail` has `count`. |
| `product.create` | `POST /v1/admin/products`. |
| `product.list` | `GET /v1/admin/products`. |
| `product.get` | `GET /v1/admin/products/{id}`. |
| `product.update` | `PATCH /v1/admin/products/{id}`. |
| `feature.create` | `POST /v1/admin/products/{id}/features`. |
| `feature.list` | `GET /v1/admin/products/{id}/features`. |
| `feature.update` | `PATCH /v1/admin/products/{id}/features/{featureId}`. |
| `policy.create` | `POST /v1/admin/policies`. |
| `policy.list` | `GET /v1/admin/policies`. |
| `policy.get` | `GET /v1/admin/policies/{id}`. |
| `policy.update` | `PATCH /v1/admin/policies/{id}`. |
| `signingkey.get` | `GET /v1/admin/signing-key`. |
| `license.create` | `POST /v1/admin/licenses`. |
| `license.list` | `GET /v1/admin/licenses`. |
| `license.get` | `GET /v1/admin/licenses/{id}`. |
| `license.update` | `PATCH /v1/admin/licenses/{id}`. |
| `license.suspend` | `POST /v1/admin/licenses/{id}/suspend`. |
| `license.resume` | `POST /v1/admin/licenses/{id}/resume`. |
| `license.revoke` | `POST /v1/admin/licenses/{id}/revoke`. |
| `license.extend` | `POST /v1/admin/licenses/{id}/extend`. |
| `license.file` | `POST /v1/admin/licenses/{id}/file`. |
| `activation.activate` | A device activated or reactivated (`actorType` `installation`); `detail` has `licenseId`, `seq`, `reactivated`, and `channel` `offline` for an offline file. |
| `activation.deactivate` | A device deactivated (`detail` has `licenseId`, `deactivations`), or `POST /v1/admin/activations/{id}/deactivate` (`detail` has `licenseId`, `keyId`). |
| `activation.clone` | A clone of an activation was detected; `result` is `ELM_CLONE_DETECTED` with `deny` and `ELM_OK` with `flag`; `detail` has `licenseId`, `operation`, `seq`, `lastSeq`, `strategy`. |
| `activation.offline` | `POST /v1/admin/offline`, refused files included; `detail` has `operation` and `channel` `offline`. |
| `activation.list` | `GET /v1/admin/licenses/{id}/activations`. |
| `activation.get` | `GET /v1/admin/activations/{id}`. |
| `trial.create` | A device started a trial (`actorType` `installation`); `detail` has `productId`, `activationId`, `expiresAt`. |
| `trial.list` | `GET /v1/admin/trials`. |
| `trial.delete` | `DELETE /v1/admin/trials/{id}`. |
| `lease.clone` | A clone of a lease was detected; `result` as for `activation.clone`; `detail` has `licenseId`, `feature`, `seq`, `lastSeq`, `strategy`. |
| `lease.list` | `GET /v1/admin/licenses/{id}/leases`. |
| `lease.release` | `DELETE /v1/admin/leases/{id}`; `detail` has `licenseId`, `feature`, `seats`. |
| `usagelog.list` | `GET /v1/admin/usage-log/files`. |
| `usagelog.get` | `GET /v1/admin/usage-log/files/{name}`. For a download that began, `detail` is `{"sent": ..., "size": ...}`; see the notes below the table. |
| `usagelog.seal` | `POST /v1/admin/usage-log/seal`. |

`detail` of `usagelog.get`:

- `sent` is the bytes handed to the answer.
- `size` is the length the file had when the download began.
- `sent` equals `size` for a whole download. For one that ended early, `sent` is the most that the caller can have received.

A call refused for a missing permission is recorded with its action, `result` `ELM_FORBIDDEN`, and `detail` `{"permission": ...}`. When the connection was closed before that answer could be written, `result` is `ELM_NETWORK_ERROR`, with the same `detail`.

A call refused while the caller is authenticated is recorded the same way. These are:

- an access token whose claims map to no role: `detail` has `issuer` and `subject`; `actorId` is `null` for a user who is not an administrator;
- an admin UI request without the CSRF header or from another site: `detail` `{"reason": "csrf"}`;
- a refused admin UI sign-in (`session.create`).

Each has `result` `ELM_FORBIDDEN`, or `ELM_NETWORK_ERROR` with the same `detail` when the connection was closed before the answer could be written.

`target` and `detail` in some cases:

- A call that ended without a whole answer can have `target` and `detail` `null`: the operation was stopped before the service knew them.
- A call refused for a missing permission has `target` `null`, whatever ID its path names, because the service refuses it before it reads the path. Its `detail` is always `{"permission": ...}`.
- A download of `usagelog.get` that began, and `license.file` and `activation.offline` once the file was issued or processed, always keep the `target` and `detail` of their action.

### The hash chain

Each row holds the hash of the previous row (`prev`) and its own hash (`hash`), so a changed, removed, or inserted row breaks the chain. The service checks the chain on request; see [Verifying the audit log](#verifying-the-audit-log).

```mermaid
flowchart LR
    R1["Row 1<br/>prev: 32 zero bytes<br/>hash"] -- "hash" --> R2["Row 2<br/>prev: hash of row 1<br/>hash"]
    R2 -- "hash" --> R3["Row 3<br/>prev: hash of row 2<br/>hash"]
```

#### Checking the chain yourself

To check the rows without the service, compute each row's hash as the SHA-256 of its columns in this order: `n`, `ts`, `actorType`, `actorId`, `action`, `target`, `result`, `ip`, `detail`, `prev`.

- Each column is a 4-byte big-endian length followed by its UTF-8 bytes.
- Numbers are decimal text, `ts` in Unix seconds.
- `prev` is its 32 raw bytes after the length `0x00000020`.
- `NULL` is the length `0xFFFFFFFF` with no bytes, so it differs from an empty string.
- The first row's `prev` is 32 zero bytes.

### Retention

| Setting | Environment variable | Value | Default |
| --- | --- | --- | --- |
| `audit.retentionDays` | `ELM_AUDIT_RETENTIONDAYS` | 1 to 36600 days | Left out: every row is kept. |

With a retention period, the service removes old rows every hour: the rows before the first row inside the period. The hash of the last removed row stays as the start of the chain, so the chain still verifies.

### Verifying the audit log

| Call | Permission | Answer |
| --- | --- | --- |
| `POST /v1/admin/audit/verify` | `audit.read` | `intact` (true or false), `checked` (the rows read), `firstBroken` (the number of the first row that does not follow, or `null`). |
| `GET /v1/admin/audit` | `audit.read` | `items` (rows with the fields above) and `next`. Query: `limit` (1 to 200, default 50), `after` (a row number), `order` (`asc`, the default, or `desc`). |

The check reads the rows from the chain's start in one snapshot, and checks that:

- the numbers follow;
- each `prev` is the previous row's hash;
- each hash matches its row;
- the number and hash of the last row are those that the service stores apart from the rows at each append, so a removed last row or a row added after it is found.

Someone who can write to the database can rewrite the rows and their hashes; the chain does not detect that.
