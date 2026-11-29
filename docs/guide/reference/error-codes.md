---
sidebar_position: 4
---

# Error codes

This page lists every ElasticLM error code: what it means, which part returns it, the HTTP status the servers send with it, and what to do. It is for app developers who handle a failed check or request, and for administrators who read an error from `elm`, `elm-server`, or `elm-service`. The order in which a license file is checked, and so which code comes first, is in [License files and verification](../explanation/license-files-and-verification.md).

## Where codes appear

The same code reaches you in four ways:

- In .NET, a failed check or request carries a `LicenseError`. Its `Code` is an `ErrorCode` value, and its `WireName` is the name in the tables.
- In libelasticlm, a function that returns a number returns the code's number. `elasticlm.h` defines a macro with the code's name for each one (`ELM_NO_SEATS` is `40`). `elm_last_error_message` gives this thread's message.
- The HTTP APIs of `elm-server` and `elm-service` answer an error with a problem response (RFC 9457, `application/problem+json`). Its `code` member, and also `title`, hold the name.
- `elm` writes the name in its output. For example, `elm license verify` writes:

  ```text
  invalid: ELM_EXPIRED: The license has expired.
  ```

A code's name and number never change once published; a new code takes a free number.

The "Returned by" column names the programs and libraries that return the code themselves:

- `ElasticLM.Licensing`: the .NET library that checks a license file, a lease token, and a server license.
- `ElasticLM.Client`: the .NET client for activation and leases. It runs the checks of `ElasticLM.Licensing` on every license and lease it receives or keeps, so it also returns their codes.
- `libelasticlm`: the C library. It offers the functions of both .NET libraries and returns their codes, and adds codes for how it is called.
- `elm-server`: the on-premises license server, in its answers to clients and in its local administration API.
- `elm-service`: the hosted activation service, in its answers to devices and in its administration API.
- `elm`: the command line tool, for the checks it runs itself, such as `elm license verify`. `elm` also prints any code that `elm-server` or `elm-service` answers it with.

The "HTTP status" column:

- An HTTP status is given when a server answers a request with the code.
- A dash means one of these:
  - The code is only returned locally.
  - `elm-server` returns the code only for one lease inside the answer to a reclaim (`POST /v1/leases/reclaim`), which itself answers `200`.
- The license reload of `elm-server` (`POST /admin/v1/license/reload`) answers `409` with the code of the check that the new server license failed, whatever status the code has elsewhere. The rows of those codes say so.

## What the client retries on its own

`ElasticLM.Client` and `libelasticlm` handle a few codes without the app:

- `ELM_NONCE_REQUIRED`: the client sends the request once more with the new nonce from the answer. The app sees the code only when the second request gets it too.
- A lease renewal runs in the background. When it fails, what the client does depends on the code:
  - `ELM_UNKNOWN_LEASE` from `elm-server`: the client reclaims its leases once, then renews the lease again.
  - `ELM_UNKNOWN_LEASE` from `elm-server` in the renewal after that reclaim: the client does not reclaim again. It tries again as for any other code.
  - `ELM_UNKNOWN_LEASE` from `elm-service`: the lease is lost.
  - `ELM_CLONE_DETECTED`: the lease is lost.
  - Any other code: the client tries again after 15 seconds, then 30, then every 60 seconds until the lease expires.

  [Floating licenses](../explanation/floating-licenses.md#renewal-and-retries) explains the states.
- A refresh of a kept activation also runs in the background. When it fails, what the client does depends on the code:
  - `ELM_PROOF_INVALID` or `ELM_CLONE_DETECTED`: the client does not try again.
  - `ELM_ACTIVATION_NOT_FOUND`: the client removes the kept activation and does not try again.
  - Any other code: the client tries again an hour later, or after the `Retry-After` time when that is longer, but at most a day later.

  [Activation](../explanation/activation.md#refresh) explains refresh.

The figure shows what the client does when a lease renewal fails:

```mermaid
flowchart TD
    F["A lease renewal fails"] --> C{"Which code?"}
    C -->|"ELM_UNKNOWN_LEASE from elm-server"| R["The client reclaims its leases"]
    C -->|"ELM_UNKNOWN_LEASE from elm-service"| L["The lease is lost"]
    C -->|"ELM_CLONE_DETECTED"| L
    C -->|"Any other code"| T["The client tries again after 15 s, then 30 s, then every 60 s until the lease expires"]
    R -->|"The server refuses to reclaim this lease"| L
    R -->|"The reclaim request fails"| T
    R -->|"The server reclaims the lease"| N["The client renews the lease once more"]
    N -->|"It succeeds"| H["The lease is held"]
    N -->|"ELM_CLONE_DETECTED"| L
    N -->|"Any other code, ELM_UNKNOWN_LEASE included"| T
```

Every other failure goes back to the app, including those of an acquire, a borrow, an activation, and a trial.

When the server sent `Retry-After` (with `ELM_SERVER_RECOVERING` or `ELM_RATE_LIMITED`), the result carries the time:

- In .NET: `RetryAfter` of `LeaseResult.Failed` or `ActivationResult.Failed`.
- In C: the `retry_after_seconds` output.

## Success, checks, and signed requests (0 to 24)

| Code | Number | HTTP status | Returned by | Meaning | What to do |
| --- | --- | --- | --- | --- | --- |
| `ELM_OK` | 0 | 2xx | All | Success. | Nothing. |
| `ELM_INVALID_ARGUMENT` | 1 | 400 | `elm-server`, `elm-service`, `libelasticlm` | An argument is invalid. [Details](#elm_invalid_argument) | Fix the call; the message points to the wrong argument or value, by its C name or by what is wrong with it. |
| `ELM_MALFORMED` | 2 | 400; 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm-service`, `elm` | The input has the wrong format or size. `elm-server` also gives it per lease in a reclaim answer. [Details](#elm_malformed) | Check that the file or body is the one expected and complete. |
| `ELM_UNTRUSTED_KEY` | 3 | 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm` | No certificate in the license or lease certifies its signing key with a root key in the trust store. | Check that the app trusts the issuer's root key and that the file comes from that issuer. |
| `ELM_BAD_SIGNATURE` | 4 | 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm` | A signature does not verify, or a license token or a lease token is not signed with ES256. `elm-server` gives it per lease in a reclaim answer. | Treat the file as edited or damaged; get a new one from the issuer. |
| `ELM_CERTIFICATE_EXPIRED` | 5 | 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm` | The token was issued outside the validity period of its key certificate. | Ask the issuer for a file signed under a valid certificate. |
| `ELM_CLOCK_TAMPERED` | 6 | 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm` | The clock was set back, or the token is issued in the future. `elm-server` also gives it per lease in a reclaim answer. | Correct the system clock. |
| `ELM_WRONG_PRODUCT` | 7 | 400; 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm-service`, `elm` | The license or lease is for another product. In `elm-service`, the license key is not for the product in the request. `elm-server` also gives it per lease in a reclaim answer. | Use the license or key of this product. |
| `ELM_WRONG_INSTALLATION` | 8 | 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm` | The license or lease is bound to another installation key. `elm-server` also gives it per lease in a reclaim answer. | Activate this installation, or use its own license. When `elm-server` refuses its server license, see [Details](#elm_wrong_installation). |
| `ELM_FINGERPRINT_MISMATCH` | 9 | 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm` | The machine fingerprints do not match the license. | Run on the licensed machine, or have the license reissued for this one. |
| `ELM_EXPIRED` | 10 | 403; 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm-service`, `elm` | The license or lease is past its expiry and grace period. `elm-server` also gives it per lease in a reclaim answer. [Details](#elm_expired) | Renew or extend the license. |
| `ELM_FEATURE_NOT_LICENSED` | 11 | 403 | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm-service`, `elm` | The feature is not in the license. | Ask for a license with the feature. |
| `ELM_FEATURE_VERSION_NOT_LICENSED` | 12 | 403 | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm-service`, `elm` | The feature version is outside the licensed range. [Details](#elm_feature_version_not_licensed) | Ask for a license that covers this version. |
| `ELM_FEATURE_EXPIRED` | 13 | 403 | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm-service`, `elm` | The feature is past its own expiry. | Renew the feature. |
| `ELM_FINGERPRINT_UNAVAILABLE` | 14 | 400; 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm-service`, `elm` | No machine fingerprint can be computed, or a request that needs fingerprints (a trial, a borrow, an activation under a policy that compares them) has none. | Run where a fingerprint is available, or use a license that is not node-locked. |
| `ELM_INSTALLATION_KEY_UNREADABLE` | 15 | — | `ElasticLM.Client`, `libelasticlm` | The installation key cannot be read or created, or, in the machine scope, its folder is not safe. [Details](#elm_installation_key_unreadable) | Check the permissions of the key folder for the chosen scope. |
| `ELM_WRONG_KIND` | 16 | 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm` | The license has another kind than the one required, such as a trial used as a server license. | Use a license of the required kind. |
| `ELM_KEY_REVOKED` | 17 | 409 for an `elm-server` license reload | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm` | The license or lease was signed by a key revoked in the trust store. | Get a file signed with a current key. |
| `ELM_LEASE_OUT_OF_BOUNDS` | 18 | — | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm`, `elm-server` | The lease is outside its server license. `elm-server` gives it per lease in a reclaim answer. [Details](#elm_lease_out_of_bounds) | Fetch the server license again; if it repeats, tell the server's administrator. |
| `ELM_INVALID_STATE` | 19 | — | `ElasticLM.Client`, `libelasticlm`, `elm` | The call is not allowed now. [Details](#elm_invalid_state) | Follow the message: deactivate first, wait, or call from outside the callback. |
| `ELM_PROOF_INVALID` | 20 | 401; 400 for an offline request file | `elm-server`, `elm-service` | The request proof is not valid, or an offline request file's signature does not verify. [Details](#elm_proof_invalid) | Send the request again from the same installation; for an offline file, make a new one. |
| `ELM_NONCE_REQUIRED` | 21 | 401 | `elm-server`, `elm-service` | The proof's nonce is empty, unknown to the server, or expired. A proof without the `nonce` claim gets `ELM_PROOF_INVALID` instead. The answer carries a new nonce in `ELM-Nonce`. | Nothing: the client sends the request again with the new nonce. |
| `ELM_REPLAYED` | 22 | 401; 409 for an offline request file | `elm-server`, `elm-service` | The proof was already used, or another offline request used this request's nonce. | Make a new request or request file. |
| `ELM_SERVER_PIN_MISMATCH` | 23 | — | `ElasticLM.Licensing`, `ElasticLM.Client`, `libelasticlm` | The on-premises server is not the one the client is pinned to. [Details](#elm_server_pin_mismatch) | Check that the client reaches the right server. |
| `ELM_PAYLOAD_TOO_LARGE` | 24 | 413 | `elm-server`, `elm-service` | The request body is larger than 64 KiB. | Send a smaller body. |

### `ELM_INVALID_ARGUMENT`

The invalid argument is one of these:

- A bad query value or body member of the administration API.
- A feature version that is not `major.minor[.patch]`.
- A seat count outside 1 to the feature's seats.
- A borrow period shorter than one second.
- A request to renew a borrow. A borrow lasts its whole period and is not renewed; see [Borrowing](../explanation/floating-licenses.md#borrowing).
- A `NULL` output or a wrong `struct_size` in C.

### `ELM_MALFORMED`

The input is one of these:

- A license file or token that is not valid.
- A file over its size limit.
- A request body that does not parse.
- A damaged kept activation file.
- A server answer that is not valid.
- An answer whose body is larger than the client or `elm` reads:
  - 256 KiB from a server, `elm-service`, or (for `elm admin`) the identity provider.
  - 64 MiB from the administration socket of `elm-server`.

What to do besides checking the file or body:

| Case | What to do |
| --- | --- |
| A damaged kept activation | Have an administrator deactivate it, and activate again. |
| An answer that is too large | Check that the URL is that of the server or service, and check any proxy on the path. |

The client retries a lease renewal on its own. After a success answer that was too large, the next renewal, activation, or refresh names that request, so the server does not take it for a clone.

### `ELM_WRONG_INSTALLATION`

When `elm-server` refuses its server license, at start or at a license reload:

- If the vendor gave you a license key, activate the server license on this server: see [Activate a server license with elm-service](../how-to/activate-a-server-license-with-elm-service.md).
- Otherwise, ask the vendor for one bound to the installation key that the message names: see [Renew a server license](../how-to/renew-a-server-license.md).

### `ELM_EXPIRED`

The servers also return it in these cases:

- `elm-server` returns it for every lease request once its own server license's expiry plus grace period has passed.
- `elm-service` returns it when the license's term in the service has ended.
- Both servers return it for a lease request in the very second that its feature expires, when less than a second of the lease would be left. The message then names the feature. From `elm-server` it is:

  ```text
  The feature of the server license has expired.
  ```

  From `elm-service` it is:

  ```text
  The feature of the license has expired.
  ```

  The same request a second later gets `ELM_FEATURE_EXPIRED`.

What to do besides renewing or extending the license:

- When the message names the feature, renew the feature.
- For `elm-server`, get a new server license.

### `ELM_FEATURE_VERSION_NOT_LICENSED`

From an on-premises server, `ElasticLM.Client` and `libelasticlm` also return it when the version the app asked for is outside the version range (`ver`) that the server license gives the feature. They do so even if the server lent the lease.

### `ELM_INSTALLATION_KEY_UNREADABLE`

In the machine scope, the folder is not safe when another user could read or replace the key. The message then starts with:

```text
The folder '<folder>' is not safe for secrets
```

What to do:

- Check the permissions of the key folder for the chosen scope.
- For an unsafe folder, correct its owner or permissions, or run as the user that owns it.
- When the message names a folder above it (its parent folder or one further up) or a network location, use a folder elsewhere: the app's `directory`, or `dataDirectory` for `elm-server`.

See [where the key is stored](../explanation/devices-and-proofs.md#where-the-key-is-stored).

### `ELM_LEASE_OUT_OF_BOUNDS`

The lease is outside its server license in one of these ways:

- It was issued under another server license file than the one the client uses now. Only the client checks this: a reclaim on `elm-server` takes a lease issued under an earlier server license file, as long as the lease fits the current one.
- It was issued under another license ID than the server license's. Both the client and a reclaim on `elm-server` refuse it.
- It has a feature or a seat count that the server license does not have.
- It is too long.
- It is past the end of the server license or the feature's own end.

When the server went back to an earlier server license file, see [What a new file cannot take back](../how-to/renew-a-server-license.md#what-a-new-file-cannot-take-back).

### `ELM_INVALID_STATE`

The call is not allowed now for one of these causes:

| Cause | What to do |
| --- | --- |
| There is no service URL. | Use the offline requests. |
| An activation is already kept. | Deactivate first. |
| No activation is kept. | Activate first. |
| A deactivation proof is still kept. | Pass the deactivation proof to the service, then forget it. |
| A refresh is not due. | Wait. |
| Another process holds the activation lock. | Wait. |
| 16 requests got no answer. | An administrator deactivates the installation before it activates again. |
| The call is made inside a callback of the same handle. | Call from outside the callback. |
| `elm-server` or an `elm server` command finds that the activation kept in its data folder is not a server license. | Give the server its own `dataDirectory`, as the message says. |
| `elm server activate-request` or `elm server refresh-request` runs while the running `elm-server` refreshes its license online on its own. | Use `elm server refresh`, as the message says. |

### `ELM_PROOF_INVALID`

The request proof is one of these:

- A proof that is missing.
- A proof that is not a valid `elm-proof+jws`.
- A proof that does not verify.
- A proof for another method, URI, body, or key.

An offline request file gets the code when its signature does not verify.

The answer's `detail` is always:

```text
The request proof is not valid.
```

The exception is `POST /v1/admin/offline`, which gives the reason. The operational log of `elm-server` or `elm-service` says which check failed, at the `Information` level ([Logs](logs.md#operational-log)).

If it repeats, have that log line read by:

- For `elm-server`: the server's administrator.
- For `elm-service`: the vendor.

See [Handle errors](../how-to/handle-errors.md).

### `ELM_SERVER_PIN_MISMATCH`

The client returns the code in these cases:

- The server's key or TLS key is not the key of its server license.
- The saved pin is damaged.
- The server has a TLS certificate of its own (`tls.certificate`), and the client's operating system does not accept that certificate:
  - its CA is not trusted,
  - the server's name or address is not in it, or
  - it has expired.

What to do:

- Check that the client reaches the right server.
- If the server was replaced on purpose, reset the pin.
- For a server with its own TLS certificate, make the client's operating system trust the CA that issued it, and check the certificate's names and expiry.

## Licenses, activations, and leases (30 to 44)

| Code | Number | HTTP status | Returned by | Meaning | What to do |
| --- | --- | --- | --- | --- | --- |
| `ELM_LICENSE_NOT_FOUND` | 30 | 404; 409 for an `elm-server` license reload | `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm-service` | The license key or the license does not exist. [Details](#elm_license_not_found) | Check the license key or ID; activate first; give `elm-server` its license file. |
| `ELM_LICENSE_SUSPENDED` | 31 | 403 | `elm-service` | The license is suspended. | Ask the vendor; an administrator can resume it. |
| `ELM_LICENSE_REVOKED` | 32 | 403 | `elm-service` | The license is revoked. | Ask the vendor for a new license. |
| `ELM_ACTIVATION_LIMIT` | 33 | 409 | `elm-service` | The license has reached its activation limit. | Deactivate another device, or ask for more activations. |
| `ELM_DEACTIVATION_LIMIT` | 34 | 409 | `elm-service` | The license has reached its deactivation limit. | Ask the vendor; an administrator can deactivate for you. |
| `ELM_TRIAL_USED` | 35 | 409 | `elm-service` | A fingerprint of this installation already had a trial of the product. | Buy a license; an administrator can delete the trial record. |
| `ELM_CLONE_DETECTED` | 36 | 409 | `ElasticLM.Client`, `libelasticlm`, `elm-server`, `elm-service` | A copy of the installation was detected; with the `deny` strategy, the activation or lease is stopped. `elm-server` also gives it per lease in a reclaim answer. | Have an administrator deactivate the activation, then activate again. A stopped lease ends at its expiry. |
| `ELM_REQUEST_EXPIRED` | 37 | 400 | `elm-service` | The offline request file has expired. | Make a new request file. |
| `ELM_REQUEST_MISMATCH` | 38 | — | `ElasticLM.Client`, `libelasticlm` | An answer is not the answer to the request the client made or is waiting for. [Details](#elm_request_mismatch) | Depends on the answer. |
| `ELM_TRIAL_NOT_OFFERED` | 39 | 404 | `elm-service` | The product does not offer a trial: no product has the product ID that the app passes (the product's `code`), or the product names no trial policy. | Check the product ID that the app passes. If it is right, ask the vendor; the product needs a trial policy. |
| `ELM_NO_SEATS` | 40 | 409 | `elm-server`, `elm-service` | No seat of the feature is free, or the license now allows fewer seats than are held. `elm-server` also gives it per lease in a reclaim answer. | Wait for a seat, or ask for more seats. |
| `ELM_UNKNOWN_LEASE` | 41 | 404 | `elm-server`, `elm-service` | The server does not know the lease. | Depends on who gets it. [Details](#elm_unknown_lease) |
| `ELM_BORROW_NOT_ALLOWED` | 42 | 403 | `elm-server`, `elm-service` | Borrowing is not allowed, or the period exceeds the limit. `elm-server` also gives it per lease in a reclaim answer. [Details](#elm_borrow_not_allowed) | Borrow for a shorter period, or ask for borrowing to be allowed. |
| `ELM_SERVER_RECOVERING` | 43 | 503 | `elm-server` | The server is reclaiming leases after a restart. The answer has `Retry-After`. | Depends on the request. [Details](#elm_server_recovering) |
| `ELM_RETURN_NOT_ALLOWED` | 44 | 409 | `elm-server`, `elm-service` | The early return of a borrow is not allowed now. [Details](#elm_return_not_allowed) | Let the borrow end at its expiry. |

### `ELM_LICENSE_NOT_FOUND`

- The client returns it when no activation is kept.
- `elm-server` refuses a license reload with it when its server license file is missing.
- At start, a missing file stops `elm-server` with a message that has no code. The message begins:

  ```text
  error: The server license '<file>' does not exist.
  ```

  See [Command line and exit codes](server-configuration.md#command-line-and-exit-codes).

### `ELM_REQUEST_MISMATCH`

The answer that does not match, and what to do:

| Answer | What to do |
| --- | --- |
| An offline answer that does not match the request the client is waiting for. | Import the answer to the latest request, or make a new request. |
| The license file in the service's answer to an activation or a trial, when it is not the answer to the client's request. | Send the request again. |
| The license file in the service's answer to a refresh, when it is not the answer to the client's request. | Nothing: the client retries a refresh by itself. |
| The lease in a server's answer to an acquire or a borrow, when it is not the answer to the client's request (the cases are below). | Acquire or borrow again. |
| The lease in a server's answer to a renewal, when it is not the answer to the client's request (the cases are below). | Nothing: the client retries a renewal by itself. |

Notes on sending again:

- An activation or a trial sent again names the refused request in `retry`, so a file the service issued for it is not taken for a clone.
- For a lease that the client refused, the client has already asked the server to release what it issued for the refused request (see [When an answer is lost](../explanation/floating-licenses.md#when-an-answer-is-lost)).

A lease in a server's answer is not the answer to the client's request in these cases:

- Another feature, seat count, or lease.
- A borrow where a lease was asked for, or the reverse.
- A borrow longer than the period asked for.
- A renewal whose `seq` is not greater than the one held.
- A token that names another request.

### `ELM_UNKNOWN_LEASE`

What to do depends on who gets the code:

| Case | What to do |
| --- | --- |
| A client gets it from `elm-server` | Nothing: the client reclaims its leases after a server restart. |
| A client gets it from `elm-service` | The lease is lost; acquire a new one. |
| An administrator gets it | Check the lease ID. |

### `ELM_BORROW_NOT_ALLOWED`

In a reclaim answer, `elm-server` gives the code for the token of a borrow.

After a restart, borrows come back from the server's borrow record, not by reclaim.

### `ELM_SERVER_RECOVERING`

What to do:

- For an acquire or a borrow, wait for the `Retry-After` time and try again.
- Show the time to the user.
- Nothing for a lease renewal: the client retries it.

### `ELM_RETURN_NOT_ALLOWED`

The early return of a borrow is not allowed now for one of these reasons:

- The early returns of 30 days are used up: of the installation or its machine, or, on `elm-server`, of the whole server.
- The license changed for the worse since the borrow: another license, fewer seats of the feature, or a shorter borrow limit.

An administrator of `elm-server` cannot release a borrow.

## Authentication, limits, and administration (50 to 56)

| Code | Number | HTTP status | Returned by | Meaning | What to do |
| --- | --- | --- | --- | --- | --- |
| `ELM_UNAUTHORIZED` | 50 | 401 | `elm-server`, `elm-service` | Administrator authentication failed: a missing or wrong administrator token, API key, access token, or session. | Check the token, API key, or sign-in. For the `elm server` commands, see [Details](#elm_unauthorized). |
| `ELM_FORBIDDEN` | 51 | 403 | `elm-server`, `elm-service` | The administrator or the client is not allowed to make the request. [Details](#elm_forbidden) | Use a key or role with the permission named in the message, or change the server's access settings. |
| `ELM_RATE_LIMITED` | 52 | 429 | `elm-server`, `elm-service` | Too many requests from this address, installation key, API key, or administrator. The answer has `Retry-After`. [Details](#elm_rate_limited) | Wait for the `Retry-After` time and try again. |
| `ELM_SERVER_BUSY` | 53 | 503 | `elm-server` | The server holds as many used proof IDs (`jti`) as it can, 100,000, and refuses requests with a proof until some of them expire. | Try again later. |
| `ELM_NOT_FOUND` | 54 | 404 | `elm-service` | An administration API call names an entity that does not exist, such as an API key, a trial, or a usage log file. | Check the ID or name. |
| `ELM_CONFLICT` | 55 | 409 | `elm-service` | The request conflicts with an entity's state or a unique value. [Details](#elm_conflict) | Follow the message; for an unbound license, use the license file instead of activating. |
| `ELM_ACTIVATION_NOT_FOUND` | 56 | 404 | `elm-service` | No activation has the ID: an administrator removed it, or it was deactivated. | Activate again. |

### `ELM_UNAUTHORIZED`

For the `elm server` commands, the code means that the administrator token that `elm` read is not the running server's. Then:

1. Run the command again.
2. If the code comes again, restart the server ([When the token is refused](elm-cli.md#when-the-token-is-refused)).

### `ELM_FORBIDDEN`

The code means one of these:

- The administrator lacks the permission.
- The access token maps to no role.
- The CSRF header is missing.
- `elm-server`'s `allow` / `deny` settings refuse the address, host, or user.

### `ELM_RATE_LIMITED`

The code can also mean:

- For a trial: the product has given all its trials of the last 24 hours. Then `Retry-After` is from 1 second to 1 day.
- For `POST /v1/admin/audit/verify` of `elm-service`: another check of the audit log runs on the same node.

### `ELM_CONFLICT`

The kinds of license that this section names:

- An unbound license is one whose policy has `binding`: `unbound`. It is not tied to a device, is never activated, and its license file comes from the administration API.
- A node-locked license (`binding`: `nodeLocked`) is activated on each device instead.
- A cloud-floating license is one whose policy has `floating`: `cloud`: `elm-service` lends its seats as leases.

[Activation](../explanation/activation.md#policy-settings) lists the policy settings.

The request is one of these:

- A request that uses a code in use.
- A change the entity's state does not allow, such as disabling the caller, the bootstrap owner, or the last enabled owner.
- A request for the license file of:
  - a node-locked or cloud-floating license (only an unbound license has a license file), or
  - a suspended, revoked, or expired license.
- An activation of an unbound or cloud-floating license.
- A lease of a license that is not cloud-floating.
- A usage log request to a node that writes no usage log.

## Network and internal errors (90 and 99)

| Code | Number | HTTP status | Returned by | Meaning | What to do |
| --- | --- | --- | --- | --- | --- |
| `ELM_NETWORK_ERROR` | 90 | — | `ElasticLM.Client`, `libelasticlm`, `elm`; `elm-service` and `elm-server` write it as a `result` in their logs | The server or service cannot be reached, or its answer did not come whole. [Details](#elm_network_error) | Check the URL, the network, and that the server is running. |
| `ELM_INTERNAL_ERROR` | 99 | 500; 409 for an `elm-server` license reload | All | An internal error: the database failed, a file cannot be written, or an unexpected failure. [Details](#elm_internal_error) | Read the message. |

### `ELM_NETWORK_ERROR`

From `ElasticLM.Client`, `libelasticlm`, and `elm`, the code means one of these:

- The server or service cannot be reached.
- Its whole answer, the body included, did not come within 30 seconds of the request.
- It broke off its answer.
- The app cancelled the request.

In the audit log of `elm-service` and in an `admin.action` line of `elm-server`, the code means that the connection was closed before the answer ended. No answer carries this code.

### `ELM_INTERNAL_ERROR`

Besides an internal error, the code has these meanings:

- `elm-server` refuses a license reload with it when its borrow record cannot record the new license.
- `elm-server` refuses a license reload with it when the server is stopping.
- `ElasticLM.Client` and `libelasticlm` also return it when a server's answer to a failed request:
  - is a redirect,
  - has a body that is not JSON,
  - has no `code`, or
  - has a `code` that the client does not know or that a server never sends to a client, such as `ELM_OK` or `ELM_NETWORK_ERROR`.

  The message is then like this, with the answer's status:

  ```text
  The server answered 400 without a known error code.
  ```

- They return it too for a lease whose `code`, in the answer to reclaiming leases, is not one that a server gives a lease there.
- In the audit log of `elm-service` and in an `admin.action` line of `elm-server`, it is also the `result` of a call whose operation failed inside the program before the answer ended.

What to do:

- Read the message.
- When `elm-server` or `elm-service` returned it, read that program's operational log, described in [Logs](logs.md), for the cause.
- Report it if it repeats.
- When the message ends with "without a known error code", the client chose the code, not the server: see [The three cases of `ELM_INTERNAL_ERROR`](../how-to/handle-errors.md#the-three-cases-of-elm_internal_error).
- A lease lost in a reclaim has this message, whatever its code:

  ```text
  The server refused to reclaim the lease.
  ```
