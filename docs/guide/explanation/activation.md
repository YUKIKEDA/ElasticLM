---
sidebar_position: 5
---

# Activation

This page is for two groups of readers:

- Vendors who run the hosted activation service (`elm-service`), choose policies, and connect a sales or billing system to it.
- App developers who embed `ActivationClient` from `ElasticLM.Client` or the `elm_activation_*` functions of `libelasticlm` (see [.NET API](../reference/dotnet-api.md#activationclient) and [C API](../reference/c-api.md#activation)).

It explains:

- What the service keeps about products and licenses.
- How a license key becomes a license file bound to one device.
- How that file is renewed and given back.
- How devices without a network take part.
- How cloned virtual machines are caught.

Read [Devices and proofs](devices-and-proofs.md) first: activation is built on the installation key and on signed requests.

## What activation is for

A vendor sells a license with a limit, for example "this customer may use the product on three devices". The customer gets a license key, a secret string such as `ELM-FAKE0-FAKE1-FAKE2-FAKE3`. Activation turns that key into a license file the app can verify offline, and counts the device against the limit:

- An **activation** is the link between a license and one installation key. It uses one of the license's activations.
- The **license file** the service returns is bound to that installation key and to the device's machine fingerprints. So it verifies only on that device.
- The file has a short expiry (by default 30 days), so the app goes back to the service now and then to **refresh** it.
- A refresh is how revocation, suspension, and policy changes reach the device.
- A refresh is also how the service notices cloned devices.
- **Deactivation** gives the activation back, so the customer can move the license to another device.

## How the service sees products, policies, and licenses

`elm-service` keeps a small model. A vendor's sales or billing system, or a person in the admin UI, builds it through the [administration API](../reference/administration-api.md).

```mermaid
flowchart LR
    Product["Product (code)"] -- "has several" --> Feature["Feature (code)"]
    Product -- "has several" --> Policy["Policy: the rules"]
    License["License: what a customer bought"] -- "follows one" --> Policy
    License -- "grants some" --> Feature
    Key["License key: the service keeps only its SHA-256 hash"] -- "names one" --> License
    Activation["Activation: one device, by its installation key's thumbprint"] -- "holds one" --> License
```

- A **product** is something the vendor sells. Its `code` (lowercase letters, digits, and `-`) is what the app names when it activates, and what the license token carries.
- A **feature** is a part of a product that a license can grant on its own, also named by a `code`. An app checks for a feature by that code.
- A **policy** is a set of rules for licenses of one product. It decides:
  - what kind of license it is,
  - how many devices may use it,
  - how long a license file lasts,
  - how it is bound to a device,
  - and whether its seats float.

  One product usually has a few policies, for example "standard, one device", "site, ten devices", and "trial".
- A **license** is what a customer bought. It follows one policy and lists the features it grants, each with an optional version range and expiry. It also has:
  - a name (for example the customer's),
  - an optional expiry,
  - an optional `maxActivations` that overrides the policy's,
  - and optional `meta` values that are copied into the token.

  The service has no customer records of its own. The billing system keeps the link between its customer and the license ID.
- An **activation** is one device that holds the license, named by its installation key's [thumbprint](devices-and-proofs.md#the-installation-key). Floating seats are lent as leases instead (see [Floating licenses](floating-licenses.md)).

### The license key

When a license is created, the answer carries its license key once.

The service stores only the key's SHA-256 and cannot show the key again. So the billing system must hand it to the customer at that moment, for example in the order email.

The key has 100 random bits, so the hash cannot be reversed by trying keys. The client does not store the key either.

### License states

```mermaid
stateDiagram-v2
    [*] --> active: create
    active --> suspended: suspend
    suspended --> active: resume
    active --> expired: expiry passes
    expired --> active: extend
    expired --> suspended: suspend
    suspended --> expired: resume after the expiry
    active --> revoked: revoke
    suspended --> revoked: revoke
    expired --> revoked: revoke
    revoked --> [*]
```

A license is `active`, `suspended`, `expired`, or `revoked`.

- When several apply, the first of revoked, suspended, expired wins.
- Suspension can be undone with resume; revocation cannot.
- `expired` is not stored. A license whose expiry has passed is expired, and extending the expiry makes it active again.
- A suspended or revoked license gets no new license file and no lease.
- A file already on a device stays valid until it expires (see [Security model](security-model.md)).

### What a sales or billing system does

Through the administration API, a sales or billing system can:

- Create products, features, and policies once, and create a license for each order. The answer to the create carries the license key.
- Find a license by state, by name, or by the hash of a license key a customer quotes.
- Change a license over its life:
  - Change its name, features, `meta`, or `maxActivations`.
  - Extend its expiry when a subscription renews.
  - Suspend it when a payment fails, and resume it when it is paid.
  - Revoke it when a contract ends or a refund is given.
- Read a license's activations and deactivate a device as an administrator, for example when a customer has lost a device.
- Hand in an offline request file for a customer (below), and read and delete trial records.
- Create a license file for an `unbound` license, which is not activated.

Every change takes effect from the next file the service issues. Files already on devices keep their values until they expire.

The billing system calls the API with an API key that carries only the permissions it needs, and people log in with a role. Both are explained, with the threats against them, in [Security model](security-model.md). Each route, with its permission, request, and answer, is in [Administration API](../reference/administration-api.md).

### Policy settings

A vendor chooses these settings per policy. The names and values are as the administration API spells them.

| Setting | Values | Default | What it decides |
| --- | --- | --- | --- |
| `licenseKind` | `standard`, `trial`, `server` | `standard` | The kind of token; `server` is for `elm-server` (see [Floating licenses](floating-licenses.md)) |
| `binding` | `unbound`, `nodeLocked` | `nodeLocked` | Whether the license is bound to a device (note 1) |
| `maxActivations` | 1 to 100,000 | 1 | How many devices may hold an activation at once. A license can set its own value |
| `deactivationLimit` | 0 to 100,000, or none | none (unlimited) | How many times devices may deactivate this license, in total |
| `expirationBasis` | `fromIssue`, `fromFirstActivation` | `fromIssue` | Whether the license's `duration` starts when it is created or at its first activation |
| `duration` | seconds, or none | none (perpetual) | How long the license lasts |
| `tokenLifetime` | seconds | 30 days | How long one license file is valid |
| `refreshWindow` | seconds | 20 days | When fewer than this remain before the file's expiry, the app refreshes |
| `gracePeriod` | seconds | 7 days | How long the app keeps working after the file's expiry |
| `fingerprintMatching` | `ignore`, `any`, `all` | `any` | How machine fingerprints are matched (see [Devices and proofs](devices-and-proofs.md)) |
| `cloneStrategy` | `deny`, `flag` | `deny` | What happens when a clone is detected (below; note 2) |
| `floating` | `none`, `onPremises`, `cloud` | `none` | Whether seats are lent as leases, by the customer's `elm-server` or by `elm-service` |
| `leaseDuration` | 2 minutes to 24 hours, in seconds | 10 minutes | How long one lease lasts before it must be renewed |
| `overage` | percent, or none | none | How many seats above the bought number may be lent |
| `borrowLimit` | seconds, or none | none (no borrowing) | The longest time a lease may be borrowed for use away from the network |
| `borrowReturnLimit` | 0 to 1,000 | 2 | How many borrows may be returned early in 30 days |
| `serverBorrowReturnLimit` | 1 to 10,000 | 10,000 | How many early returns of borrows a customer's `elm-server` takes in 30 days, from all installations together; written into the server license |
| `clientInfoStrategy` | `none`, `hostAndUser` | `none` | Whether the service keeps the host name and OS user name the app sends |
| `trialDuration` | seconds | 14 days | The length of a trial, for a `trial` policy |
| `trialDailyLimit` | 1 to 100,000 | 1,000 | How many trials the product gives in any 24 hours; used only while the policy is the product's trial policy |

Notes:

1. An `unbound` license is not activated: its file comes from the administration API ([`POST /v1/admin/licenses/{id}/file`](../reference/administration-api.md#post-v1adminlicensesidfile)).
2. `cloneStrategy` outside activations ([Retries and clones](floating-licenses.md#retries-and-clones)):
   - A policy for cloud floating applies it to a cloned lease too.
   - A policy for server licenses also writes it into the server license.

The floating settings are explained in [Floating licenses](floating-licenses.md). A product offers trials by naming one `trial` policy in its `trialPolicyId` (see Trials below).

A policy can be changed after licenses were issued, except `licenseKind` and `binding`. Changing those would change the form of tokens already issued.

## Online activation

```mermaid
sequenceDiagram
    participant A as App (ActivationClient)
    participant S as elm-service
    A->>A: Make the installation key if there is none
    A->>S: GET /v1/nonce
    S-->>A: 200 {"nonce"}
    A->>S: POST /v1/activations<br/>{licenseKey, product, fingerprints}<br/>ELM-Proof with jwk
    Note over S: Check the proof and store its jti.<br/>Find the license by the key's hash.<br/>Check product, policy, and fingerprints.<br/>Lock the license row.<br/>Check its state and the activation limit.
    S->>S: Write the activation (seq = 1) and the audit log row
    S-->>A: 201 {"activationId", "license"}
    A->>A: Verify the file with this device's key and fingerprints
    A->>A: Write activation.json beside the key
```

The app calls `ActivateAsync` with the key the user typed. The request carries:

- the product's code,
- all the device's fingerprints,
- and a proof that includes the public key (`jwk`).

It may also carry two optional members:

- `client`: the host name and OS user name. It is sent only when the app sets `SendClientInfo`, and kept only when the policy is `hostAndUser`.
- `app`: the app's version, for the logs.

### What the service checks

The service checks, in this order:

1. Rate limits per source address (`rateLimit.clientPerIp`, default 20 requests per second) and, after the proof, per installation key (`rateLimit.clientPerKey`, default 2 per second).
2. The proof (see [Devices and proofs](devices-and-proofs.md)).
3. The license.
   - A key in the wrong form and an unknown key both get `404` and `ELM_LICENSE_NOT_FOUND`.
   - A key for another product gets `ELM_WRONG_PRODUCT` before any activation is made. So a key typed into the wrong app does not use an activation that app could never give back.
4. The policy.
   - An `unbound` license, or a policy whose `floating` is `cloud`, gets `409` and `ELM_CONFLICT`.
   - A policy that matches fingerprints, with no fingerprint sent, gets `ELM_FINGERPRINT_UNAVAILABLE`.
5. The license's state, under a lock on the license row: `ELM_LICENSE_REVOKED`, `ELM_LICENSE_SUSPENDED`, or `ELM_EXPIRED`.
6. Whether this key already has an activation of this license. If it has, the request is a reactivation: it does not count again, and its `seq` is checked as described in Clone detection below.
7. The limit: when the license already has `maxActivations` activations, `409` and `ELM_ACTIVATION_LIMIT`. Lowering `maxActivations` later does not remove existing activations.
8. For a `fromFirstActivation` license without an expiry yet, the expiry is set to now plus `duration`.

### The file the service issues

The service then signs a license file. Its token names the key's thumbprint, the fingerprints, and the sequence number (`seq` = 1).

Its expiry is now plus `tokenLifetime`, or the license's own expiry if that comes first.

Activations are counted under the row lock. So two devices racing for the last activation cannot both get it.

The client verifies the file with this device's key and fingerprints before it keeps it. So a broken or tampered response never replaces a good file.

### The activation file the app keeps

The client keeps `activation.json` in the installation key's folder. It holds:

- the activation ID,
- the last `seq`,
- the license file,
- and the bookkeeping for retries and offline requests.

It does not hold the license key.

`Check` reads it and verifies it offline with the key, the current fingerprints, and the clock guard. If there is no activation, it returns `ELM_LICENSE_NOT_FOUND`.

Several processes of the same app on one device share the file. A lock file beside it, `activation.lock`, lets only one of them activate, refresh, or deactivate at a time. Each reads the newest `seq` after taking the lock. On file systems where locking does not work (some network file systems), concurrent refreshes can be mistaken for a clone.

An app with a kept activation that is not a trial cannot activate another license until it deactivates: `ActivateAsync` returns `ELM_INVALID_STATE`. An app with a trial can activate a purchased license, which replaces the trial on the device.

## Refresh

The client sets a timer for the file's expiry minus its refresh window. With the defaults, that is 10 days after the file was issued.

When the timer fires, the client sends [`POST /v1/activations/{id}/refresh`](../reference/device-protocol.md#post-v1activationsidrefresh) with `{seq}` in the body and a proof. The app can also call `RefreshAsync`.

```mermaid
sequenceDiagram
    participant A as App (ActivationClient)
    participant S as elm-service
    Note over A: The timer fires at the file's expiry minus its refresh window,<br/>or the app calls RefreshAsync
    A->>S: POST /v1/activations/{id}/refresh {seq}<br/>ELM-Proof
    Note over S: The proof's key is the activation's key.<br/>Check the license's state and seq.
    S-->>A: 200 {"activationId", "license"}, seq + 1
    A->>A: Verify and keep the file, give its iat to the clock guard
```

The service checks:

1. That the proof's key is the activation's key (`ELM_PROOF_INVALID` otherwise).
2. The license's state.
3. `seq`, for clones (below).

If all is well, it returns a new file with `seq` one higher. This is where a policy change, an extended expiry, a suspension, or a revocation reaches the device.

When the client accepts a new file, it also gives the token's `iat` to the clock guard. So a user who moved the clock forward and back again gets unstuck.

## Deactivation

The app calls `DeactivateAsync`, which sends [`POST /v1/activations/{id}/deactivate`](../reference/device-protocol.md#post-v1activationsiddeactivate) with `{seq}` and a proof. The service checks the key and `seq`, frees the activation, and answers `204`.

The client then deletes `activation.json`. It does not delete the installation key, because other files in the same folder depend on it: borrowed leases, server pins, and the clock guard's state.

```mermaid
sequenceDiagram
    participant A as App (ActivationClient)
    participant S as elm-service
    A->>S: POST /v1/activations/{id}/deactivate {seq}<br/>ELM-Proof
    Note over S: Check the key and seq, free the activation
    S-->>A: 204
    A->>A: Delete activation.json, keep the installation key
```

A vendor's administrator can also deactivate any activation from the admin UI or the administration API ([`POST /v1/admin/activations/{id}/deactivate`](../reference/administration-api.md#post-v1adminactivationsiddeactivate)), without a proof. This is the way back for:

- a lost device,
- a damaged `activation.json`,
- or a device stopped by clone detection.

`deactivationLimit` counts deactivations made by devices, online and offline, over the life of the license.

- Deactivations by an administrator are not counted, so operational moves are not limited.
- When the limit is reached, a device gets `409` and `ELM_DEACTIVATION_LIMIT`.

## Offline activation by file exchange

Some devices never reach the internet. For them, a person carries files between the device and a computer that can reach the service.

```mermaid
sequenceDiagram
    participant A as App on the offline device
    participant U as User
    participant C as Connected computer
    participant S as elm-service
    A->>A: CreateActivationRequestAsync(licenseKey)
    A-->>U: Request file (.elmreq), elm-actreq+jws
    U->>C: Carry the file
    C->>S: POST /v1/offline (customer, no credentials)<br/>or POST /v1/admin/offline (vendor's admin credentials)
    Note over S: Verify the signature with jwk.<br/>Check iat and exp (7 days).<br/>Same checks as online activation.
    S->>S: Keep the response for this kid and nonce
    S-->>C: 200 {"activationId", "license"} with areq = request nonce
    C-->>U: Response file (.elmresp)
    U->>A: Carry the file back
    A->>A: ImportResponseAsync: verify, match areq to the pending request
    A->>A: Write activation.json
```

The request file is a JWS of type `elm-actreq+jws`, signed with the installation key in place of a proof. It holds:

- the license key,
- the product,
- the fingerprints,
- the public key,
- a random 128-bit `nonce`,
- and an expiry 7 days after it was made.

Because it contains the license key, it should not be left where others can read it.

### Handing the file in

There are two ways to hand the file in:

- **The customer** runs `elm offline process --url <service URL> --in <request file> --out <response file>` on the connected computer. Without credentials, the command uses the public endpoint [`POST /v1/offline`](../reference/device-protocol.md#post-v1offline).
- **A vendor's administrator** hands it in on the customer's behalf, in one of these ways:
  - through the admin UI's offline page,
  - with `elm offline process` and an API key (`ELM_API_KEY`),
  - or with `elm offline process` after `elm admin login`.

  All of them use [`POST /v1/admin/offline`](../reference/administration-api.md#post-v1adminoffline), which writes an audit log row for each file.

The public endpoint needs no credentials because the file proves as much as an online request:

- An activation request is signed by the installation key and contains the license key.
- A refresh request must be signed by the key the activation remembers.

### Why the exchange is safe to repeat

Some rules make the exchange safe to repeat:

- The service keeps the response it gave for each request, found by key thumbprint and `nonce`.
  - A user who loses the response hands in the same request file again and gets the same response.
  - A different request with the same `nonce` from the same key gets `ELM_REPLAYED`.
- The response is bound to the key that signed the request, so it fails on another device. Importing it twice on the same device is harmless.
- The app imports a response only if both of these hold; otherwise `ELM_REQUEST_MISMATCH`:
  - the token's `act` claim equals the response's `activationId`,
  - and its `areq` claim equals the `nonce` of the request it is waiting for.
- Until a response is imported, the app hands out the same pending request again instead of making a new one.
  - When the pending request is older than 7 days by the device's clock, the app makes a new request that names the old one in `retry`, the list of earlier requests whose answer the app did not get (see [Why a lost response does not look like a clone](#why-a-lost-response-does-not-look-like-a-clone)). So a request the service did process is not mistaken for a clone.
  - If the device's clock is behind and the service refuses the request with `ELM_REQUEST_EXPIRED`, the app can pass `renew` to make a new one at once.

### Offline refresh

**Offline refresh** works the same way: `CreateRefreshRequestAsync` writes a request with the activation ID and the last `seq`.

With the defaults (30-day files, 7-day grace), a device that never goes online keeps working if someone carries a refresh request and its response at least every 37 days. Vendors can give offline customers a policy with a longer `tokenLifetime`.

For `elm-server`, the customer's administrator does the same with `elm server refresh-request`.

### Offline deactivation

**Offline deactivation**: `CreateDeactivationProofAsync` signs an `elm-deact+jws` with the activation ID and the last `seq`. It then deletes the kept license file and keeps the proof. The service frees the activation when the proof is handed in.

The app cannot know when that happened. Activating again while the service still holds the old activation would look like a clone. So the app refuses a new activation until the user says the proof was handed in and the app calls `ForgetDeactivationProofAsync`.

```mermaid
sequenceDiagram
    participant A as App on the offline device
    participant U as User
    participant S as elm-service
    A->>A: CreateDeactivationProofAsync: sign elm-deact+jws<br/>(activation ID, last seq)
    A->>A: Delete the kept license file, keep the proof
    A-->>U: The proof
    U->>S: Hand the proof in from a connected computer
    Note over S: Free the activation
    Note over A: Refuses a new activation until the app calls<br/>ForgetDeactivationProofAsync
    U->>A: Says the proof was handed in
    A->>A: ForgetDeactivationProofAsync
```

### A client without a service URL

A client created without a service URL works only offline and sets no refresh timer. The app decides when to ask for a refresh request from the license's `ExpiresAt` and `RefreshWindow`.

For the options of `elm offline process` and `elm admin login`, see the [elm command reference](../reference/elm-cli.md).

## Trials

A trial lets a device use the product for a limited time without a key. Trials are online only.

The app calls `StartTrialAsync`, which sends [`POST /v1/trials`](../reference/device-protocol.md#post-v1trials) with:

- the product's code,
- the fingerprints,
- and a proof with the public key.

```mermaid
flowchart TD
    T["POST /v1/trials"] --> FP{"Does the request carry any fingerprint?"}
    FP -- no --> FPU["400 ELM_FINGERPRINT_UNAVAILABLE"]
    FP -- yes --> N{"Does the product name a trial policy (trialPolicyId)?"}
    N -- "no, or unknown product" --> NO["404 ELM_TRIAL_NOT_OFFERED"]
    N -- yes --> RT{"Does retry name an earlier trial request<br/>of this installation key for this product?"}
    RT -- yes --> AGAIN["200 with the file issued for that request,<br/>unless the trial's license or activation was stopped since"]
    RT -- no --> U{"Does any of the device's fingerprints<br/>already have a trial of this product?"}
    U -- yes --> USED["409 ELM_TRIAL_USED"]
    U -- no --> L{"Has the product given trialDailyLimit trials<br/>in the last 24 hours?"}
    L -- yes --> RL["429 ELM_RATE_LIMITED with Retry-After;<br/>nothing is written"]
    L -- no --> OK["Create a license named trial without a key<br/>and activate it for this key"]
```

The service answers as follows:

- The request must carry at least one fingerprint. Without one, the answer is `400` and `ELM_FINGERPRINT_UNAVAILABLE`.
- The product must name a trial policy (`trialPolicyId`). Without one, or for an unknown product, the answer is `404` and `ELM_TRIAL_NOT_OFFERED`.
- A trial whose answer was lost is sent again with the first request's `jti` in `retry` (see [Why a lost response does not look like a clone](#why-a-lost-response-does-not-look-like-a-clone)). When `retry` names an earlier trial request of the same installation key for this product, the answer is `200` with the file issued for that request. It is refused instead when the trial's license is suspended, revoked, or expired, or when its activation was stopped as a clone.
- The service records each trial by product and fingerprint. If any of the device's fingerprints already has a trial of this product, the answer is `409` and `ELM_TRIAL_USED`, even from the same installation key, unless the request is such a retry.
- If the product has already given its trial policy's `trialDailyLimit` trials in the last 24 hours, the answer is `429` and `ELM_RATE_LIMITED`.
  - The `Retry-After` gives the seconds until one place frees, at most 24 hours.
  - Nothing is written.
  - Only one place frees then, and while someone keeps asking, it is taken at once.
  - The limit keeps anyone who can reach the service from filling its database with trials. [Offer a trial](../how-to/offer-a-trial.md#set-how-many-trials-the-product-gives-in-24-hours) shows how to set it.
- Otherwise the service creates a license without a key and activates it for this key. The license:
  - is named `trial`,
  - lasts `trialDuration`,
  - and has all of the product's current features.

  The file has no grace period.

### Rules for trial policies and trial licenses

- A trial policy must be `nodeLocked`, must match fingerprints (`any` or `all`), and has a `gracePeriod` of 0. A device that cannot make any fingerprint gets no trial.
- A trial is refreshed and checked for clones like any activation.
- Once a trial is deactivated or stopped by `deny`, it is over, because a trial license has no key to activate again with. Only an administrator who deletes the trial record lets the device start a new one.

Rewriting the OS machine ID gives the device new fingerprints and so a new trial; [Security model](security-model.md) explains why this is accepted.

## Clone detection with the sequence number

Copying a virtual machine copies its installation key, its machine ID, and its `activation.json`. So both copies hold the same activation.

Instead of the machine ID, the service watches the sequence number (`seq`), in the same way as refresh token rotation in OAuth (RFC 9700):

- Every new file carries `seq` one higher.
- The service remembers the last value and the request that got it.
- Every refresh, deactivation, and reactivation sends the last `seq` the device received.

Only one copy can move forward. When copy A refreshes from 5 to 6, copy B still holds 5. B's next request shows that another copy moved ahead.

```mermaid
sequenceDiagram
    participant CA as Copy A
    participant S as elm-service
    participant CB as Copy B
    Note over CA,CB: Both copies hold the same activation, seq 5
    CA->>S: POST /v1/activations/{id}/refresh {seq: 5}
    S-->>CA: 200 new file, seq 6
    CB->>S: POST /v1/activations/{id}/refresh {seq: 5}<br/>retry does not name A's request
    Note over S: seq is behind the last issued: clone detected
```

For each refresh, deactivation, or reactivation, the service compares the `seq` it receives with the last one it issued.

Each request carries an ID of its own, its `jti`. The request's `retry` list names the `jti` of earlier requests whose answer did not arrive (see [Why a lost response does not look like a clone](#why-a-lost-response-does-not-look-like-a-clone)).

For a refresh or a reactivation, the service decides as follows:

```mermaid
flowchart TD
    R[Refresh or reactivation] --> B{Has deny stopped the activation?}
    B -- yes --> BL[Answer ELM_CLONE_DETECTED]
    B -- no --> E{seq equals the last issued?}
    E -- yes --> OK[Normal: issue the next file, seq + 1]
    E -- no --> O{seq is one lower, and retry names<br/>the jti of the request that got the last file?}
    O -- yes --> RT[Lost answer: return the last file again]
    O -- no --> CL[Clone detected]
    CL --> P{cloneStrategy}
    P -- deny --> D[Write activation.clone to the audit log,<br/>stop the activation, answer ELM_CLONE_DETECTED]
    P -- flag --> F[Write activation.clone to the audit log,<br/>answer as usual]
```

1. If the two are equal, the request is normal: the service issues the next file with `seq` one higher.
2. If the received `seq` is one lower and `retry` names the `jti` of the request that got the last file, the answer to that request was lost. The service returns the last file again. When this happens with an offline request file, the service issues the next file instead of the last one.
3. Otherwise a clone is detected, and the policy's `cloneStrategy` decides what happens next (below).

A deactivation goes through the same checks.

- When its `seq` is the last one, or one lower with `retry`, the service removes the activation instead of issuing a file.
- Once `deny` has stopped an activation, the only request that passes is a deactivation with the last issued `seq` (below).

### Why a lost response does not look like a clone

A lost response must not look like a clone. If the answer to a refresh never arrived, the service has moved to the next `seq` while the device still holds the old one.

So the client sends the `jti` of each request whose answer it did not get in the body's `retry` list (up to 16). The service treats "one lower" as a retry only if `retry` names the exact request that got the last file.

A cloned copy cannot pass this test, because it cannot know the `jti` of the other copy's request.

A `seq` two or more lower, higher, or missing is always a clone.

### What happens after a clone is detected

The policy's `cloneStrategy` decides what happens next:

- **`deny`** (the default) stops the activation.
  - Every later refresh or reactivation gets `ELM_CLONE_DETECTED`. The client changes its state to `CloneDetected` and stops refreshing.
  - Only one kind of request is accepted: a device deactivation with the last issued `seq`, from the copy that moved ahead. It counts toward `deactivationLimit` like any device deactivation.
  - The other copy can be removed only by an administrator. Otherwise the stale copy could free the activation, activate again, and stop the other copy in turn, and the two would share one activation forever.
- **`flag`** writes the audit log row (`activation.clone`) and answers as usual. The vendor sees the clone and decides what to do.

## When the network is down

The app keeps working from the file it has; `Check` needs no network.

A failed refresh changes the client's state to `RefreshFailing`. The client tries again every hour, or after the service's `Retry-After`, at most 24 hours.

With the defaults:

1. The first refresh is due on day 10.
2. The file is valid until day 30.
3. The grace period lasts until day 37. During it, the verification result says `InGracePeriod`, so the app can warn the user.
4. After that, `Check` returns `ELM_EXPIRED` until a refresh succeeds.

Other answers change the state differently:

| Answer to a refresh | Kept file | State |
| --- | --- | --- |
| `ELM_ACTIVATION_NOT_FOUND` (an administrator removed it) | deleted | `None` |
| `ELM_CLONE_DETECTED` | kept | `CloneDetected`, no more automatic refresh |
| `ELM_LICENSE_REVOKED`, `ELM_LICENSE_SUSPENDED`, `ELM_EXPIRED` | kept | `Refused` |
| `ELM_PROOF_INVALID` (the key changed) | kept | `RefreshFailing`, no more automatic refresh |
| Network errors, `5xx`, `429` | kept | `RefreshFailing` |
| A successful answer that cannot be saved (it does not verify or cannot be written) | kept; the request's `jti` stays in `retry` | `RefreshFailing` |
| A successful answer whose license file is not the answer to this request (`ELM_REQUEST_MISMATCH`) | kept; the request's `jti` stays in `retry` | `RefreshFailing` |

In the last two rows the service may already have moved `seq` forward for the request. So the next request must name that `jti` to be taken as a retry rather than a clone.

In the last row, the license file is not the answer to the request when it is one of these:

- a file of another activation;
- a file with no later `seq`;
- a file that names another request in `areq`.

A kept file is usable until its expiry plus grace period. The app learns of state changes from the `StateChanged` event.

## What can go wrong and what to do

- **Revocation and suspension are not instant.**
  - A file on a device stays valid until it expires plus its grace period (by default 37 days).
  - Vendors who need a faster stop choose a shorter `tokenLifetime` and `gracePeriod`. See [Security model](security-model.md).
- **Some copies are not detected:** a copied device that stays offline, and a saved copy of a license file restored after deactivation.
  - A short `tokenLifetime` and a `deactivationLimit` (none by default) limit the harm. See [Security model](security-model.md).
- **An old offline request file handed in after a newer one looks like a clone.**
  - The service keeps only the latest offline response per activation. So an old request is taken as two steps behind, and with `deny` the activation is stopped.
  - Users must throw away old request files once they make a new one. The app is told when a pending request was replaced (`Replaced`).
  - Mixing online and offline refreshes on one device needs the same care.
- **A damaged `activation.json`.**
  - `Check` returns `ELM_MALFORMED`, and so do the offline requests and imports.
  - Activating again online cannot send the last `seq`, which looks like a clone.
  - An administrator deactivates the old activation, and the user then activates again online.
- **A stopped activation.**
  - After `ELM_CLONE_DETECTED` with `deny`, the copy that is behind cannot recover by itself.
  - The device still keeps the stopped activation. Until it discards it:
    - When the activation is not a trial, activating again, online or with a request file, is refused with `ELM_INVALID_STATE`.
    - When it is a trial, starting a trial again is refused with `ELM_INVALID_STATE`. Activating a license key, online or with a request file, is still possible, and the purchased license replaces the trial.
  - Check the audit log for `activation.clone` rows first. They name the key thumbprint, the `seq` sent, and the last issued `seq`.
  - An administrator then deactivates the stopped activation.
  - The device then discards the activation it keeps, in one of these ways:
    - Online, the app deactivates (`DeactivateAsync`, C: `elm_activation_deactivate`). The service no longer has the activation, which counts as deactivated, and the kept file is removed.
    - Online, the app may also refresh (`RefreshAsync`, C: `elm_activation_refresh`). The service answers `ELM_ACTIVATION_NOT_FOUND`, and the kept file is removed.
    - Without a network, the app makes a deactivation proof (`CreateDeactivationProofAsync`, C: `elm_activation_create_deactivation_proof`), which removes the kept activation, and then forgets the proof (`ForgetDeactivationProofAsync`, C: `elm_activation_forget_deactivation_proof`). The proof need not go to the service, which no longer has the activation.
  - The user then activates again.
- **Trials stop when a product reaches its limit.**
  - A product gives at most `trialDailyLimit` trials in any 24 hours.
  - Someone who keeps asking can use them up, so that new trials are refused for as long as they go on.
  - See [Offer a trial](../how-to/offer-a-trial.md#set-how-many-trials-the-product-gives-in-24-hours) and [Security model](security-model.md#around-the-hosted-service-and-its-administrators).
- **Containers.**
  - A container without a machine ID gets `ELM_FINGERPRINT_UNAVAILABLE`.
  - A container that loses its key folder on every restart uses a new activation each time.
  - See [Devices and proofs](devices-and-proofs.md).

For every error code and what to do about it, see [Error codes](../reference/error-codes.md). For the audit log's rows and actions, such as `activation.clone`, see [Logs](../reference/logs.md).
