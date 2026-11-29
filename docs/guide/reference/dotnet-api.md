---
sidebar_position: 9
---

# .NET API

This page lists the public API of the two NuGet packages that a .NET app embeds: `ElasticLM.Licensing`, which verifies license files and lease tokens offline, and `ElasticLM.Client`, which activates a device with `elm-service`, keeps its license file, and leases seats from `elm-server` or `elm-service`. It is for app developers who look up a type, a method, or an option. How to get the packages is under [Before you start](../tutorials/verify-a-license-offline.md#before-you-start) in the first tutorial. Every type and member has XML documentation, which ships in the packages and which your IDE shows; this page gives each type in one line and the entry types in more detail.

What the checks are and why they exist is in these pages:

- [License files and verification](../explanation/license-files-and-verification.md)
- [Activation](../explanation/activation.md)
- [Floating licenses](../explanation/floating-licenses.md)

## How failures are reported

A license, a token, or a server answer that fails a check never throws, whatever its content. The failure comes back as a value:

| Returned | Success | Failure |
| --- | --- | --- |
| `LicenseVerificationResult` | `LicenseVerificationResult.Valid` with `License` and `InGracePeriod` | `LicenseVerificationResult.Invalid` with `Error` |
| `LeaseVerificationResult` | `LeaseVerificationResult.Valid` with `Lease` | `LeaseVerificationResult.Invalid` with `Error` |
| `ActivationResult` | `ActivationResult.Activated` with `License` (a `VerifiedLicense`) and `InGracePeriod` (`bool`) | `ActivationResult.Failed` with `Error` and `RetryAfter` (`TimeSpan?`) |
| `OfflineRequestResult` | `OfflineRequestResult.Created` with `File` and `Replaced` | `OfflineRequestResult.Failed` with `Error` |
| `LeaseResult` | `LeaseResult.Acquired` with `Lease` | `LeaseResult.Failed` with `Error` and `RetryAfter` (`TimeSpan?`) |
| `Task<LicenseError?>` | `null` | the `LicenseError` |
| `bool` with an `out LicenseError?` (`TryCreate`, `TryVerify`) | `true` | `false`, and the error |

Each result type has exactly these two cases, so a `switch` over them is complete.

`Error` is a `LicenseError`:

- `Code` is an `ErrorCode` value.
- `WireName` is its name, such as `ELM_EXPIRED`.
- `Message` is one English sentence for people. It never contains key material or a full token.

[Error codes](error-codes.md) lists every code, and which codes the client retries on its own before the app sees them.

`RetryAfter` is a `TimeSpan?`: the wait the server asked for in the `Retry-After` header of its answer, or `null`. The server asks for a wait with `ELM_SERVER_RECOVERING` and `ELM_RATE_LIMITED`. The client does not wait by itself.

`ActivationClient` and `LicenseClient` bound every answer they read:

- A request ends as `ELM_NETWORK_ERROR` when its whole answer, the body included, has not come within 30 seconds of sending it. The 30 seconds are counted on the `TimeProvider` of the options.
- An answer whose body is larger than 256 KiB is `ELM_MALFORMED`, whatever its status. The client reads nothing else of such an answer, so `RetryAfter` is `null`.

Exceptions are only for mistakes in the call:

- `ArgumentException`: an empty or invalid argument, such as a product ID or a URL.
- `ArgumentOutOfRangeException`: a seat count below 1, a borrow period below one second, a clock skew out of range.
- `ArgumentNullException`: a `null` argument, or a `null` `ServerUrl`, `Trust`, or `TimeProvider` in the options.
- `ObjectDisposedException`: a call after a client is disposed.

The XML documentation of each member names the exceptions it throws.

## `ElasticLM.Licensing`

The verification library. It has no dependency outside the .NET base class library and never uses the network.

| Type | Kind | What it is |
| --- | --- | --- |
| `CloneStrategy` | Enum | What a server does when it detects a cloned installation: `Deny` (stop and answer `ELM_CLONE_DETECTED`) or `Flag` (record it and answer as usual). |
| `ErrorCode` | Enum | Every ElasticLM error code, with its number (`Ok` is 0, `Malformed` is 2). Numbers and names never change once published. |
| `ErrorCodes` | Static class | Converts between `ErrorCode` and the wire name: `ToWireName` and `TryParseWireName`. |
| `FileClockGuard` | Class | A clock guard that keeps the last time seen in a file. See [below](#fileclockguard). |
| `HttpTargetUri` | Static class | `Normalize` returns the form of a request URI that a [proof](../explanation/devices-and-proofs.md#proofs) signs: scheme and host in lowercase, no default port, uppercase percent-encodings, no query or fragment. |
| `IClockGuard` | Interface | A clock guard. `Observe` checks the current time against the last time seen and records it when the check passes; `AcceptServerTime` takes the service's time after an online activation, trial, or refresh (by default it does nothing). |
| `InstallationIdentity` | Class | This installation, for a license bound to a device: the installation key's [thumbprint](../explanation/devices-and-proofs.md#the-installation-key) and the current machine fingerprints. See [below](#installationidentity). |
| `KeyIds` | Static class | `Of` returns the key ID of a P-256 key: its JWK thumbprint (RFC 7638), base64url. |
| `LeaseExpectation` | Record | What a lease must be for: `ProductId` and `InstallationKeyThumbprint`. |
| `LeaseVerificationResult` | Abstract record | The result of a lease check: the case `Valid` holds a `VerifiedLease` (`Lease`), the case `Invalid` a `LicenseError` (`Error`). |
| `LeaseVerifier` | Class | Checks lease tokens from an on-premises server or from `elm-service`. See [below](#leaseverifier). |
| `LicensedFeature` | Record | A feature of a verified license. Its members are below the table. |
| `LicenseError` | Record | Why a check failed: `Code`, `Message`, and `WireName`. |
| `LicenseKind` | Enum | The kind of a license: `Standard`, `Trial`, or `Server`. |
| `LicenseRequirement` | Record struct | What the app requires of a license. Its members are below the table. |
| `LicenseVerificationResult` | Abstract record | The result of `LicenseVerifier.Verify`, with the cases `Valid` and `Invalid`, described below the table. |
| `LicenseVerifier` | Class | Verifies license files offline. See [below](#licenseverifier). |
| `LicenseVerifierOptions` | Class | The options of `LicenseVerifier` and `LeaseVerifier`. See [below](#licenseverifier). |
| `MachineFingerprint` | Static class | `Compute` returns this machine's fingerprints for a product, 32 lowercase hex characters each, or an empty list when the OS gives no machine ID (for example, a container without `/etc/machine-id`). The OS IDs are read once per process. |
| `ServerIdentity` | Class | An on-premises server as a client knows it: its verified server license and the key ID of its key. See [below](#serveridentity). |
| `StatelessClockGuard` | Class | A clock guard without state, used as `StatelessClockGuard.Instance`. It accepts every time, so it does not detect a clock set back; the verifier still rejects a token issued in the future. |
| `TokenTypes` | Static class | The `typ` header values as constants: `KeyCertificate` (`elm-cert+jws`), `License` (`elm-license+jws`), `Lease` (`elm-lease+jws`), `Proof` (`elm-proof+jws`), `ActivationRequest` (`elm-actreq+jws`), `DeactivationProof` (`elm-deact+jws`), and `Log` (`elm-log+jws`). |
| `TrustStore` | Class | The vendor's root keys that the app trusts, and the key IDs it has revoked. See [below](#truststore). |
| `VerifiedLease` | Class | A lease token that passed every check. Only `LeaseVerifier` makes one. What it holds is below the table. |
| `VerifiedLicense` | Class | A license that passed every check, with its claims in typed form; the claims are listed below the table. Only `LicenseVerifier` makes one, so code that holds one knows the checks passed. |

The members of `LicensedFeature`:

- `Id`.
- `VersionRange`: `null` for every version.
- `Seats`: server licenses only.
- `ExpiresAt`: the feature's own expiry, or `null`.
- `CoversVersion`, described below.

The members of `LicenseRequirement`:

- `ProductId`.
- `Kind`. `Standard` also accepts a trial unless the options turn it off.
- `FeatureId`: `null` checks no feature.
- `FeatureVersion`: `major.minor[.patch]`, or `null` to skip the version check.
- `Installation`: `null` when the app uses only licenses not bound to a device.

The cases of `LicenseVerificationResult`:

- `Valid` holds a `VerifiedLicense` (`License`) and whether it is past its expiry but inside its grace period (`InGracePeriod`).
- `Invalid` holds the `LicenseError` of the first check that failed (`Error`).

What a `VerifiedLease` holds:

- Its IDs, feature, and seats.
- The installation key it is bound to.
- Whether it is a borrow.
- Its sequence number.
- The `jti` of the request proof it answers (`AnsweredProofId`).
- Its issue time and expiry.
- The token itself.

`LicensedFeature.CoversVersion(string version)`:

- It returns whether `VersionRange` allows a version, reading the version and the range as `LicenseVerifier` does.
- For a version that is not `major.minor[.patch]` it returns `false`, where `LicenseVerifier.Verify` throws `ArgumentException`.
- When `VersionRange` is `null`, it returns `true` for every version of that form.
- It throws `ArgumentNullException` for `null`.
- `LicenseClient` already checks the version of each acquisition and borrow from an on-premises server with it, so an app that uses the client need not call it for leases.

The claims of `VerifiedLicense`:

- License ID, product, kind, features, token ID, and signing key ID.
- Issue time, expiry, grace period, and refresh window.
- Binding, sequence number, the ID of the request it answers, and the activation ID.
- For server licenses: the lease duration, borrow limits, overage, and clone strategy.
- The vendor's `Metadata`.

### `TrustStore`

The root keys the app trusts and the key IDs it has revoked. Build it from root public keys compiled into the app; [The trust store](../explanation/trust-chain.md#the-trust-store) explains why. It has no public constructor. `Create` sets no upper limit on the number of root keys or revoked key IDs; the [C API](c-api.md) takes 1 to 16 root keys and 0 to 1024 revoked key IDs.

| Method | Parameters | Returns | What it does |
| --- | --- | --- | --- |
| `Create` | `ReadOnlySpan<string> rootPublicKeysPem`, `ReadOnlySpan<string> revokedKeyIds` | `TrustStore` | Creates a trust store from one or more P-256 public keys, each one PEM `PUBLIC KEY` block. What it does with revoked key IDs, and what it throws, is below the table. |

What a trust store does with a revoked key ID:

- A license token, or a lease token from `elm-service`, signed by a revoked key ID fails with `ELM_KEY_REVOKED`.
- A certificate signed by or issued for a revoked key ID is skipped as untrusted. So a token with no other certificate fails with `ELM_UNTRUSTED_KEY`.

`Create` throws:

- `ArgumentException` when no root key is given, a key is not a P-256 public key in one PEM block, a key is given twice, a root key is `null`, or a revoked key ID is empty.
- `ArgumentNullException` when a revoked key ID is `null`.

| Property | Type | What it is |
| --- | --- | --- |
| `RootKeyIds` | `IReadOnlyCollection<string>` | The key IDs of the trusted root keys. |

### `LicenseVerifier`

Verifies a license file offline, step by step in the order that [The order of checks](../explanation/license-files-and-verification.md#the-order-of-checks) gives, and reports the first check that failed.

| Constructor | Parameters |
| --- | --- |
| `LicenseVerifier` | `TrustStore trust`, `TimeProvider time`, `IClockGuard clockGuard`, `LicenseVerifierOptions? options = null` |

The options are copied; `null` uses the defaults. The constructor throws `ArgumentOutOfRangeException` when the clock skew is negative or more than one hour.

| Method | Parameters | Returns | What it does |
| --- | --- | --- | --- |
| `Verify` | `ReadOnlySpan<byte> licenseFile`, `LicenseRequirement requirement` | `LicenseVerificationResult` | Verifies the bytes of a license file against what the app requires. Throws `ArgumentException` only when the requirement has an empty product ID or a feature version that is not `major.minor[.patch]`. |

The options, `LicenseVerifierOptions` (each property has a public `set`; the constructor copies them, so a later change has no effect):

| Property | Type | Default | Required | Meaning |
| --- | --- | --- | --- | --- |
| `ClockSkew` | `TimeSpan` | 5 minutes | No | The clock difference allowed between this machine and the issuer, from zero to `LicenseVerifierOptions.MaxClockSkew` (one hour). The constructor checks it. |
| `AcceptTrialAsStandard` | `bool` | `true` | No | Whether a requirement for `LicenseKind.Standard` also accepts a trial license. |

The code below is the verifying part of the app that [Issue a license and verify it in a .NET app](../tutorials/verify-a-license-offline.md) builds, in the order an app makes the calls. The app takes the root public key file and the license file on the command line, and requires the product `acme-cad` and its feature `pro`, which it keeps in the constants `ProductId` and `FeatureId`:

<!-- sample: samples/VerifyOffline/Program.cs#verify -->
```csharp
TrustStore trust = TrustStore.Create([File.ReadAllText(args[0])], revokedKeyIds: []);
var verifier = new LicenseVerifier(trust, TimeProvider.System, StatelessClockGuard.Instance);
var requirement = new LicenseRequirement(ProductId, LicenseKind.Standard, FeatureId, FeatureVersion: null, Installation: null);
LicenseVerificationResult result = verifier.Verify(File.ReadAllBytes(args[1]), requirement);
```

The sample passes `StatelessClockGuard`, which keeps no state and so does not detect a clock set back. [Clock rollback detection and its limits](../explanation/license-files-and-verification.md#clock-rollback-detection-and-its-limits) explains what a guard with state, `FileClockGuard`, or `InstallationClockGuard` (in `ElasticLM.Client`), detects and what it does not.

### `LeaseVerifier`

Checks a lease token when it arrives and before a borrowed lease is used; [What the client checks in every lease](../explanation/floating-licenses.md#what-the-client-checks-in-every-lease) lists the checks. `ElasticLM.Client` runs it on every lease, so an app that uses the client does not call it.

| Constructor | Parameters |
| --- | --- |
| `LeaseVerifier` | `TrustStore trust`, `TimeProvider time`, `IClockGuard clockGuard`, `LicenseVerifierOptions? options = null` |

The constructor throws `ArgumentOutOfRangeException` when the clock skew is negative or more than one hour.

| Method | Parameters | Returns | What it does |
| --- | --- | --- | --- |
| `VerifyOnPremises` | `string leaseToken`, `ServerIdentity server`, `LeaseExpectation expect` | `LeaseVerificationResult` | Checks a lease from an on-premises server. The checks are listed below the table. |
| `VerifyHosted` | `string leaseToken`, `IReadOnlyList<string> certificates`, `LeaseExpectation expect` | `LeaseVerificationResult` | Checks a lease from `elm-service`. The checks are listed below the table. |

`VerifyOnPremises` checks that the lease is:

- signed by the server's key,
- issued under its current server license,
- for this product and installation key,
- inside the server license's features, seats, lease duration or borrow limit, and expiry,
- no later than the feature's own expiry,
- not issued in the future,
- past the clock guard, and
- not expired.

`VerifyHosted` checks that the lease is:

- signed by a key that one of the 1 to 4 certificates sent with the lease certifies for leases under a trusted root,
- signed by a key that is not revoked,
- issued within that certificate's period,
- for this product and installation key,
- not issued in the future,
- past the clock guard, and
- not expired.

It takes the same options type, `LicenseVerifierOptions`, and copies only `ClockSkew`; `AcceptTrialAsStandard` has no effect on leases.

### `InstallationIdentity`

The installation that a node-locked license must match, passed in `LicenseRequirement.Installation`. [License files and verification](../explanation/license-files-and-verification.md#product-feature-and-machine-binding) gives the binding checks.

| Constructor | Parameters |
| --- | --- |
| `InstallationIdentity` | `string keyThumbprint`, `IReadOnlyList<string> fingerprints` |

The fingerprint list may be empty. The constructor throws `ArgumentException` when the thumbprint is empty and `ArgumentNullException` when either argument is `null`.

| Property | Type | What it is |
| --- | --- | --- |
| `KeyThumbprint` | `string` | The installation key's thumbprint, compared with the token's `cnf.jkt`. |
| `Fingerprints` | `IReadOnlyList<string>` | The machine fingerprints, compared with the token's `fp`. |

Where each part comes from:

| Part | Package | Member |
| --- | --- | --- |
| The installation key and its thumbprint | `ElasticLM.Client` | `InstallationKeyStore.TryLoadOrCreate` or `TryLoad` gives an `InstallationKey`; its `Thumbprint` property is the thumbprint. |
| The whole identity | `ElasticLM.Client` | `InstallationKey.Identity(IReadOnlyList<string> fingerprints)`, a method, returns an `InstallationIdentity` with the key's thumbprint and those fingerprints. |
| The machine fingerprints | `ElasticLM.Licensing` | `MachineFingerprint.Compute(string productId)`. |
| The thumbprint of any P-256 key | `ElasticLM.Licensing` | `KeyIds.Of(ECDsa key)`. |

`ElasticLM.Licensing` neither creates nor keeps an installation key. An app that uses only that package can verify a license bound to fingerprints alone (`fp` without `cnf`), and a license bound to a key (`cnf`) only with the thumbprint of a key that the app keeps itself.

### `FileClockGuard`

A clock guard that keeps the last time seen in the file whose path the app passes; it has no default path. It is not `IDisposable`.

| Constructor | Parameters |
| --- | --- |
| `FileClockGuard` | `string path`, `ECDsa? installationKey = null` |

The folder of `path` must exist. The constructor throws `ArgumentException` when `path` is empty.

The key:

- Given a P-256 key with its private part, the guard signs the state with it and treats a state whose signature fails as missing.
- The guard neither copies nor disposes the key, so the key must stay usable while the guard is used.
- Without a key the state is not signed, and whoever can write the file can reset the guard.

How the guard reads and writes its state:

- A state that is missing, edited, or unreadable falls back to the token's issue time and the time the guard keeps in memory.
- When the file cannot be written, the guard keeps the time in memory only and tries to write it again after 60 seconds.
- On Linux and macOS only the user who writes the state can read the file (mode `0600`).
- The guard writes through a temporary file that it creates in the same folder, `<file>.<16 uppercase hex digits>.tmp`. So the app's user must be able to create files there; otherwise the guard keeps the time in memory only.
- Before each write it deletes the temporary files that an earlier write left and that no write in progress still holds open, at most 1,000 at a time.

Two gaps are not protected:

- On Linux and macOS a write in progress keeps its temporary file from that cleanup with a file lock. .NET takes no such lock:
  - on NFS, SMB, CIFS, or a file system of a type it does not know,
  - when the environment variable `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` is `1` or `true`, and
  - in the short moment after the file is created.

  There, a cleanup can delete another write's temporary file. That write fails as one that could not be made, the state stays as it was, and the guard tries again after 60 seconds.
- On Windows, for a short moment after a write replaces the state, another process cannot read the file and treats the state as missing.

The `ECDsa` of an `InstallationKey` is not public. To sign the state with the installation key of `ElasticLM.Client`, call `InstallationKey.CreateClockGuard(string path)`: it returns an `InstallationClockGuard`, which keeps the state as a `FileClockGuard` does with its own copy of the key, and destroys the copy when it is disposed.

### `ServerIdentity`

An on-premises server as a client knows it. `LicenseClient` makes one for each server it uses; an app that checks leases itself with `LeaseVerifier.VerifyOnPremises` makes one with these methods. Dispose it when it is no longer used.

| Method | Parameters | Returns | What it does |
| --- | --- | --- | --- |
| `TryVerify` | `LicenseVerifier verifier`, `ReadOnlySpan<byte> licenseFile`, `ReadOnlySpan<byte> publicKeyJwk`, `string productId`, `out ServerIdentity? identity`, `out LicenseError? error` | `bool` | Verifies a server license file for the product with the kind `Server`, and requires the thumbprint of the server's public key, given as a JWK, to be the license's `cnf.jkt`. It does not compare the license's fingerprints: the server checks those on its own machine. |
| `TryCreate` | `VerifiedLicense license`, `ReadOnlySpan<byte> publicKeyJwk`, `out ServerIdentity? identity`, `out LicenseError? error` | `bool` | Builds one from a server license already verified. |
| `Dispose` | none | `void` | Releases the server's key. |

How `TryVerify` and `TryCreate` fail:

- `TryVerify` fails with the verification error, `ELM_MALFORMED` for a key that is not a P-256 JWK, or `ELM_SERVER_PIN_MISMATCH` for another key. It throws `ArgumentNullException` when `verifier` is `null` and `ArgumentException` when `productId` is empty.
- `TryCreate` fails with `ELM_WRONG_KIND` for a license that is not a server license, `ELM_MALFORMED` for a key that is not a P-256 JWK, or `ELM_SERVER_PIN_MISMATCH` for another key. It throws `ArgumentNullException` when `license` is `null`.

| Property | Type | What it is |
| --- | --- | --- |
| `License` | `VerifiedLicense` | The server license. |
| `KeyId` | `string` | The key ID of the server's key, equal to the license's `cnf.jkt`. |

## `ElasticLM.Client`

The client for activation and leases. It depends on `ElasticLM.Licensing` and checks every license file and lease it receives or keeps with it. It creates and keeps the installation key, the device's key pair that signs each request ([Devices and proofs](../explanation/devices-and-proofs.md) explains it).

| Type | Kind | What it is |
| --- | --- | --- |
| `ActivationClient` | Class | A client of the hosted activation service `elm-service`. See [below](#activationclient). |
| `ActivationClientOptions` | Class | The settings of `ActivationClient`. See [below](#activationclient). |
| `ActivationResult` | Abstract record | The result of an activation, a trial, a refresh, or an imported offline answer: the case `Activated` holds the checked and kept license (`License`) and whether it is inside its grace period (`InGracePeriod`); the case `Failed` holds `Error` and `RetryAfter`. |
| `ActivationState` | Enum | The state of this installation's activation: `None`, `Active`, `RefreshFailing`, `Refused`, or `CloneDetected`. The values are described below the table. |
| `ActivationStateChangedEventArgs` | Class | The data of `ActivationClient.StateChanged`: `Previous`, `Current`, and `Error` (why, when a refusal or a failure caused the change, otherwise `null`). |
| `InstallationClockGuard` | Class | A clock guard that keeps its state in a file, as `FileClockGuard` does, and signs it with its own copy of an installation key. `InstallationKey.CreateClockGuard` makes it; disposing it destroys the copy. |
| `InstallationKey` | Class | The installation key. See [below](#installationkey). |
| `InstallationKeyStore` | Class | Creates and reads the installation key of a product. See [below](#installationkeystore). |
| `KeyScope` | Enum | Where the installation key is kept: `User` (needs no administrator rights) or `Machine` (for apps that run as a service; writing needs administrator rights). |
| `Lease` | Class | A lease the client holds: `Id`, `FeatureId`, `Seats`, `Token` (the current `VerifiedLease`), `IsBorrow`, `ExpiresAt`, `State`, and `LastError`, described below the table. |
| `LeaseResult` | Abstract record | The result of acquiring or borrowing a lease: the case `Acquired` holds the `Lease`; the case `Failed` holds `Error` and `RetryAfter`. |
| `LeaseState` | Enum | The state of a lease: `Held`, `Retrying`, `Reclaiming`, `Lost`, or `Released`. The values are described below the table. |
| `LeaseStateChangedEventArgs` | Class | The data of `LicenseClient.LeaseStateChanged`: `Lease`, `Previous`, `Current`, and `Error` (for `Retrying`, `Lost`, and `Released` after a release the server did not confirm; otherwise `null`). A borrow the server does not take back keeps its state, and no event is raised. |
| `LicenseClient` | Class | A client that leases seats from an on-premises license server, or from `elm-service` with a license key. See [below](#licenseclient). |
| `LicenseClientOptions` | Class | The settings of `LicenseClient`. See [below](#licenseclient). |
| `OfflineRequestResult` | Abstract record | The result of making an offline request or deactivation proof: the case `Created` holds the file's text (`File`) and whether a waiting request was replaced (`Replaced`); the case `Failed` holds `Error`. More is below the table. |
| `ProofBuilder` | Static class | `Create` makes the proof that signs one request with the installation key, and `HeaderName` is the header that carries it (`ELM-Proof`). For an app that sends its own requests; the clients make proofs themselves. |

The values of `ActivationState`:

- `None`: no activation is kept.
- `Active`: an activation is kept, and since this client started or last kept a license file, no refresh has failed or been refused and the service has not reported a clone. A deactivation (`DeactivateAsync` that succeeds, or `CreateDeactivationProofAsync`) ends it, and the state goes back to `None`.
- `RefreshFailing`: refreshes fail. The kept file is used until it ends.
- `Refused`: the service refused the license: revoked, suspended, or expired.
- `CloneDetected`: the service found another copy of this installation. The automatic refresh stops.

In `Refused` and `CloneDetected` the kept file is still used until it ends: `Check` keeps returning `Valid` until the file's expiry and grace period, so the app decides what to do. Neither state is final: the events below still change it.

What sets the state. Each change to another state raises `ActivationClient.StateChanged`:

- `TryCreate` starts at `Active` when an activation is kept, and at `None` otherwise. This raises no event.
- `ActivateAsync`, `StartTrialAsync`, or `ImportResponseAsync` whose new license file is kept sets `Active`, whatever the state before. This is how an activation replaces a kept trial.
- A refresh request sets the state from its result, whatever the state before. This holds for the automatic refresh and for `RefreshAsync`, and the figure below shows it. The state each result sets:
  - A license file is kept: `Active`.
  - `ELM_LICENSE_REVOKED`, `ELM_LICENSE_SUSPENDED`, or `ELM_EXPIRED`: `Refused`.
  - `ELM_CLONE_DETECTED`: `CloneDetected`, and the automatic refresh stops.
  - `ELM_ACTIVATION_NOT_FOUND`: an administrator removed the activation. The kept file is removed, the automatic refresh stops, and the state is `None`.
  - `ELM_PROOF_INVALID`: `RefreshFailing`, and the automatic refresh stops.
  - Any other failure: `RefreshFailing`. This includes the `ELM_INVALID_STATE` that `RefreshAsync` answers without a request when 16 requests got no answer.
- A `RefreshAsync` that answers `ELM_INVALID_STATE` without a request for another reason leaves the state as it is. The reasons are: there is no `ServiceUrl`, no activation is kept, or another process still holds the activation lock after 10 seconds.
- A deactivation or an activation that the service answers with `ELM_CLONE_DETECTED` while an activation is kept also sets `CloneDetected`.
- `DeactivateAsync` that succeeds, and `CreateDeactivationProofAsync`, set `None`.

The state a refresh sets:

```mermaid
flowchart TD
    R["A refresh request ends"] --> Q{"Its result"}
    Q -->|"a license file is kept"| A["Active"]
    Q -->|"ELM_LICENSE_REVOKED, ELM_LICENSE_SUSPENDED, or ELM_EXPIRED"| F["Refused"]
    Q -->|"ELM_CLONE_DETECTED"| C["CloneDetected"]
    Q -->|"ELM_ACTIVATION_NOT_FOUND"| N["None"]
    Q -->|"ELM_PROOF_INVALID or any other failure"| RF["RefreshFailing"]
```

`Lease.LastError` is the error of the last failed renewal or reclaim, or of a release the server did not confirm. A borrow the server does not take back keeps its earlier error.

The values of `LeaseState`:

- `Held`: the lease is valid. A lease that is not a borrow is renewed every third of its duration.
- `Retrying`: the last renewal failed.
- `Reclaiming`: the server restarted and the client is reclaiming the lease.
- `Lost`: the app decides what to do. A lease becomes `Lost` when:
  - a lease that is not a borrow expired before a renewal succeeded,
  - its reclaim was refused,
  - `elm-service` no longer knew it, or
  - a clone was detected.
- `Released`: the app released it, or `DisposeAsync` returned it. A borrow is released only when the server takes it back or does not know it.

A borrow never becomes `Lost` by expiring: it stays `Held`, so compare `ExpiresAt` with the time. [The lease lifecycle](../explanation/floating-licenses.md#the-lease-lifecycle) draws the states and the changes between them.

`OfflineRequestResult` also says:

- When `Replaced` is `true`, tell the user to discard the earlier file: the service would take it for a clone after this one.
- `Replaced` is always `false` for a deactivation proof.
- An activation request holds the license key, so keep it where others cannot read it.

### `InstallationKeyStore`

Creates and reads the installation key of a product. `ActivationClient` and `LicenseClient` use it themselves; an app uses it to show the key's thumbprint or to make an `InstallationIdentity` for `LicenseVerifier`. A key that exists but cannot be read is never replaced, because a new key would use one more activation.

| Constructor | Parameters |
| --- | --- |
| `InstallationKeyStore` | `string productId`, `KeyScope scope = KeyScope.User`, `string? directory = null` (`null` for the [default folder](../explanation/devices-and-proofs.md#where-the-key-is-stored) of the scope) |

The constructor throws `ArgumentException` when the product ID is not 1 to 64 lowercase letters, digits, and `-`, or the scope is not defined, and `ArgumentNullException` when the product ID is `null`.

| Method | Parameters | Returns | What it does |
| --- | --- | --- | --- |
| `TryLoadOrCreate` | `out InstallationKey? key`, `out LicenseError? error` | `bool` | Reads the key, or creates it and its folder when there is no key file. Fails with `ELM_INSTALLATION_KEY_UNREADABLE` when a key exists but cannot be read, or cannot be created, and in the machine scope when another user could read or replace the folder (see [where the key is stored](../explanation/devices-and-proofs.md#where-the-key-is-stored)). The caller disposes the key. |
| `TryLoad` | `out InstallationKey? key`, `out LicenseError? error` | `bool` | Reads the key. Fails with `ELM_INSTALLATION_KEY_UNREADABLE` when there is no key or it cannot be read, and in the machine scope when another user could read or replace the folder. The caller disposes the key. |
| `Delete` | none | `void` | Deletes the key file. Nothing happens when there is none. |

| Property | Type | What it is |
| --- | --- | --- |
| `Directory` | `string` | The full path of the folder that holds the key. |
| `Scope` | `KeyScope` | The scope. |

### `InstallationKey`

The installation key, read or created by `InstallationKeyStore`. It has no public constructor. Dispose it when it is no longer used.

| Member | Kind | Parameters | Returns | What it is |
| --- | --- | --- | --- | --- |
| `Thumbprint` | Property | none | `string` | The key's JWK thumbprint, which licenses and leases bind to as `cnf.jkt`. |
| `Identity` | Method | `IReadOnlyList<string> fingerprints` | `InstallationIdentity` | The identity with this key's thumbprint and the given fingerprints, usually from `MachineFingerprint.Compute`. |
| `CreateClockGuard` | Method | `string path` | `InstallationClockGuard` | A clock guard that keeps its state in the file `path`, whose folder must exist, and signs it with its own copy of this key. Disposing the guard destroys the copy. Throws `ArgumentException` when `path` is empty and `ObjectDisposedException` when the key is disposed. |
| `Dispose` | Method | none | `void` | Destroys the key in memory. The key file stays. |

### `ActivationClient`

Activates this installation with a license key or starts a trial, keeps the license file beside the installation key, refreshes it while the app runs, deactivates it, and checks it offline. A device that cannot reach the service makes request files and imports their answers instead. [Activation](../explanation/activation.md) explains the flows.

- When the kept activation file is damaged, the offline methods (from `CreateActivationRequestAsync` to `ForgetDeactivationProofAsync`) and `Check` answer `ELM_MALFORMED`.
- The methods may be called from several threads. The calls of one client run one at a time, and the requests of one device are sent one at a time across its processes.
- The service's TLS certificate is checked by the operating system.
- There is no public constructor. Create a client with `TryCreate` and dispose it with `DisposeAsync`.

[Run the hosted activation service and activate a .NET app online](../tutorials/activate-an-app-online.md) builds an app that calls `TryCreate`, then `StartTrialAsync` or `ActivateAsync`, then `Check`.

| Method | Parameters | Returns | What it does |
| --- | --- | --- | --- |
| `TryCreate` | `ActivationClientOptions options`, `out ActivationClient? client`, `out LicenseError? error` | `bool` | Reads the installation key if there is one, computes the machine fingerprints, reads the kept activation, and schedules its refresh. It does not contact the service. More is below the table. |
| `ActivateAsync` | `string licenseKey`, `CancellationToken cancellationToken = default` | `Task<ActivationResult>` | Activates this installation with a license key. More is below the table. |
| `StartTrialAsync` | `CancellationToken cancellationToken = default` | `Task<ActivationResult>` | Starts a trial of the product. More is below the table. |
| `RefreshAsync` | `CancellationToken cancellationToken = default` | `Task<ActivationResult>` | Refreshes the kept activation now, even when the refresh is not due yet. The client also refreshes on its own when the token's refresh window starts. More is below the table. |
| `DeactivateAsync` | `CancellationToken cancellationToken = default` | `Task<LicenseError?>` | Deactivates this installation: the service frees its place and the kept license file is removed. More is below the table. |
| `CreateActivationRequestAsync` | `string licenseKey`, `bool renew = false`, `CancellationToken cancellationToken = default` | `Task<OfflineRequestResult>` | Makes an offline activation request (`.elmreq`). More is below the table. |
| `CreateRefreshRequestAsync` | `bool renew = false`, `CancellationToken cancellationToken = default` | `Task<OfflineRequestResult>` | Makes an offline refresh request for the kept activation. The same request comes back until it expires or its answer is imported. Answers `ELM_INVALID_STATE` without an activation. |
| `ImportResponseAsync` | `string response`, `CancellationToken cancellationToken = default` | `Task<ActivationResult>` | Imports the service's answer (`.elmresp`, at most 256 KiB) to the waiting request, checks it like an online answer, and keeps it. More is below the table. |
| `CreateDeactivationProofAsync` | `CancellationToken cancellationToken = default` | `Task<OfflineRequestResult>` | Makes an offline deactivation proof (`.elmdeact`) and removes the kept activation. More is below the table. |
| `ForgetDeactivationProofAsync` | `CancellationToken cancellationToken = default` | `Task<LicenseError?>` | Forgets the kept deactivation proof once the user has passed it to the service, so the installation may activate again. Without a proof it does nothing. |
| `Check` | `string? featureId`, `string? version`, `LicenseKind kind = LicenseKind.Standard` | `LicenseVerificationResult` | Checks the kept license file offline against this installation's key and its current machine fingerprints. More is below the table. |
| `DisposeAsync` | none | `ValueTask` | Stops the refresh timer, cancels a refresh that has started, and waits for it at most 5 seconds. The activation stays. A `StateChanged` handler may call it. |

More on the methods:

- `TryCreate`:
  - In the machine scope, it first checks a folder that already exists ([where the key is stored](../explanation/devices-and-proofs.md#where-the-key-is-stored)).
  - When there is no installation key, the first `ActivateAsync`, `StartTrialAsync`, or `CreateActivationRequestAsync` creates it.
  - It fails with `ELM_INSTALLATION_KEY_UNREADABLE`, also for a machine-scope folder that fails the check before any key is in it.
  - It throws `ArgumentException` for an invalid product ID, a service URL that is neither https nor http on a loopback address, or an app version over 64 bytes.
  - It throws `ArgumentNullException` when `Trust` or `TimeProvider` is `null`.
- `ActivateAsync`:
  - A kept trial is replaced on success.
  - Any other kept activation, or a kept deactivation proof, answers `ELM_INVALID_STATE` without a request: deactivate first.
  - A canceled request ends as `ELM_NETWORK_ERROR`.
  - An answer whose license file answers another request fails with `ELM_REQUEST_MISMATCH` and changes nothing kept.
- `StartTrialAsync`:
  - With any activation kept, a trial included, or a deactivation proof kept, it answers `ELM_INVALID_STATE` without a request.
  - An answer whose license file answers another request fails with `ELM_REQUEST_MISMATCH`.
- `RefreshAsync`:
  - It answers `ELM_INVALID_STATE` without a request when there is no `ServiceUrl`, no activation is kept, or another process of this device still holds the activation lock after 10 seconds. The state does not change.
  - It also answers `ELM_INVALID_STATE` without a request when 16 requests got no answer (a waiting offline request counts as one). The state becomes `RefreshFailing`.
  - An answer fails with `ELM_REQUEST_MISMATCH` when its license file is of another activation, has no later sequence number than the kept one, or answers another request. The kept activation stays, and the state becomes `RefreshFailing`.
- `DeactivateAsync`:
  - The installation key stays.
  - An activation the service no longer has counts as deactivated.
  - On failure nothing is removed.
- `CreateActivationRequestAsync`:
  - The same request comes back, signed again, until it expires after 7 days or its answer is imported.
  - `renew` makes a new one before then, for when the service answered `ELM_REQUEST_EXPIRED` because the device's clock is behind.
  - It answers `ELM_INVALID_STATE` with an activation kept that is not a trial, or with a deactivation proof kept.
- `ImportResponseAsync`:
  - It fails with `ELM_REQUEST_MISMATCH` for an answer to another request or one whose `activationId` is not its token's.
  - It fails with `ELM_MALFORMED` for text that is not an answer.
  - Importing the kept answer again changes nothing.
- `CreateDeactivationProofAsync`:
  - The installation key stays.
  - The proof is kept and returned again until `ForgetDeactivationProofAsync`. Until then, activations and trials are refused.
  - It answers `ELM_INVALID_STATE` without an activation.
- `Check`:
  - It reads the file at each call and does not contact the service.
  - It fails with `ELM_LICENSE_NOT_FOUND` when no activation is kept and `ELM_MALFORMED` when the kept file is damaged.
  - It does not look at `State`: in `Refused` and `CloneDetected` it returns `Valid` while the kept file verifies.

| Property or event | Type | What it is |
| --- | --- | --- |
| `State` | `ActivationState` | The activation's state. |
| `ActivationId` | `string?` | The kept activation's ID, or `null`. |
| `StateChanged` | `EventHandler<ActivationStateChangedEventArgs>` | Raised when the state changes: an activation, a deactivation, a refresh that fails or recovers, a refusal, a detected clone, or an activation an administrator removed. It is raised outside the client's lock, exceptions from a handler are ignored, and it is not raised after `DisposeAsync`. |

The settings, `ActivationClientOptions` (each property has an `init` accessor, so it is set only when the object is created):

| Property | Type | Default | Required | Meaning |
| --- | --- | --- | --- | --- |
| `ProductId` | `string` | none | Yes | The product's `code`: 1 to 64 lowercase letters, digits, and `-`. It also names the installation key's folder. |
| `ServiceUrl` | `Uri?` | `null` | No | The URL of `elm-service`: https, or http on a loopback address. See below the table. |
| `Trust` | `TrustStore` | none | Yes | The vendor's root keys, which the license files are checked against. |
| `KeyScope` | `KeyScope` | `KeyScope.User` | No | Where the installation key and the activation are kept. |
| `DataDirectory` | `string?` | `null` | No | The folder of the installation key and the activation, or `null` for the default folder of the scope ([Where the key is stored](../explanation/devices-and-proofs.md#where-the-key-is-stored)). |
| `SendClientInfo` | `bool` | `false` | No | Whether the host name and the OS user name are sent. The service keeps them only when the policy's `clientInfoStrategy` is `hostAndUser`. |
| `AppVersion` | `string?` | `null` | No | The app's version, sent for the audit log; at most 64 bytes in UTF-8, without control characters. See below the table. |
| `ClockGuard` | `IClockGuard?` | `null` | No | The clock guard, or `null` for a `FileClockGuard` in the file `clock` in the installation key's folder, signed with the installation key. |
| `VerifierOptions` | `LicenseVerifierOptions?` | `null` | No | The verifier's options, or `null` for their defaults. |
| `TimeProvider` | `TimeProvider` | `TimeProvider.System` | No | The clock. It also counts the 30 seconds a request may take, and on Windows a wait to replace `activation.json`; see below the table. |

`ServiceUrl`:

- http on a loopback address is for tests and for trying it out locally; production uses https.
- `null` is for a device that never reaches the service and uses only offline files. The online operations then answer `ELM_INVALID_STATE`, and nothing is refreshed on its own.

`AppVersion`:

- The control characters it must not hold are U+0000 to U+001F, U+007F, and U+0080 to U+009F.
- The library checks only the length. The service refuses a request whose version holds a control character with `ELM_MALFORMED`.

What `TimeProvider` counts besides the time:

- The 30 seconds a request may take. With a fake clock in tests, a request that stalls never ends until the clock moves. A move of more than 30 seconds while a request is on its way ends it as `ELM_NETWORK_ERROR`.
- On Windows, the wait when the client cannot replace `activation.json`, for example while another client or program has the file open:
  1. The wait starts only when a replacement is refused.
  2. The client tries again every 100 milliseconds of this clock, for up to 2 seconds, on the thread that runs the call, which it blocks (the wait is not awaited).
  3. Then it fails as when the file cannot be written (`ELM_INTERNAL_ERROR`).

  With a fake clock that the test does not move, the wait does not end. Move the clock from another thread, or do not hold the client's files open while a call runs.

### `LicenseClient`

Leases seats from an on-premises license server: it checks the server's license against the vendor's trust store and its pin, acquires leases, renews each every third of its duration, reclaims them after a server restart, and returns them. [Floating licenses](../explanation/floating-licenses.md) explains leases, renewal, reclaim, and borrowing.

With `LicenseKey` set it leases from `elm-service` instead:

- TLS is checked with the OS's trust.
- Each lease is checked with the certificates that come with it.
- A lease the service does not know is lost, not reclaimed.

The methods may be called from several threads; requests to the server are made one at a time. There is no public constructor; create a client with `TryCreate` and dispose it with `DisposeAsync`.

[Run a license server and lease a floating license in a .NET app](../tutorials/use-a-floating-license.md) builds an app that calls `TryCreate`, `AcquireLeaseAsync`, `ReleaseLeaseAsync`, and `BorrowLeaseAsync` in that order.

| Method | Parameters | Returns | What it does |
| --- | --- | --- | --- |
| `TryCreate` | `LicenseClientOptions options`, `out LicenseClient? client`, `out LicenseError? error` | `bool` | Loads the installation key, or creates it when there is none, and computes the machine fingerprints. It does not contact the server. Fails with `ELM_INSTALLATION_KEY_UNREADABLE`. What it throws is below the table. |
| `AcquireLeaseAsync` | `string featureId`, `string? version = null`, `int count = 1`, `CancellationToken cancellationToken = default` | `Task<LeaseResult>` | Acquires a lease of `count` seats and starts renewing it. More is below the table. |
| `BorrowLeaseAsync` | `string featureId`, `TimeSpan period`, `string? version = null`, `int count = 1`, `CancellationToken cancellationToken = default` | `Task<LeaseResult>` | Borrows a lease for a period of at least one second. More is below the table. |
| `GetBorrowedLeases` | none | `IReadOnlyList<Lease>` | Reads the borrows saved for this client's server URL and mode (at most 1,000 files) and verifies each one as when it was borrowed. More is below the table. |
| `ReleaseLeaseAsync` | `Lease lease`, `CancellationToken cancellationToken = default` | `Task<LicenseError?>` | Returns a lease and stops renewing it. Throws `ArgumentException` for a lease of another client. More is below the table. |
| `ResetServerPin` | `Uri serverUrl` | `bool` | Deletes the pin of a server, so that the next request checks the server as on the first connection. More is below the table. |
| `DisposeAsync` | none | `ValueTask` | Stops the renewal timers, returns the leases that are not borrows, and releases the key and the connections. Borrows are not returned. More is below the table. |

More on the methods:

- `TryCreate` throws `ArgumentNullException` when the options, `ServerUrl`, `Trust`, or `TimeProvider` is `null`.
- `TryCreate` throws `ArgumentException` for:
  - an invalid product ID,
  - a server URL that is not absolute https (with a license key, http on a loopback address is also allowed),
  - an empty license key, or one given with `ExpectedServerLicenseId`, or
  - an app version over 64 bytes.
- `AcquireLeaseAsync`:
  - From an on-premises server, the first call fetches and checks the server license and the server's key.
  - A canceled request ends as `ELM_NETWORK_ERROR`.
  - It throws `ArgumentOutOfRangeException` when `count` is less than 1.
- `BorrowLeaseAsync`:
  - The server refuses a longer period than it allows, and can shorten the borrow to the end of the license or the feature.
  - A borrow is not renewed, is valid until it expires, and is saved beside the installation key with what verifies it.
- `AcquireLeaseAsync` and `BorrowLeaseAsync` both fail:
  - with `ELM_REQUEST_MISMATCH` when the lease in the answer is not the answer to this request. The client neither keeps nor returns the lease in that answer.
  - from an on-premises server, with `ELM_FEATURE_VERSION_NOT_LICENSED` when `version` is outside the version range (`ver`) that the server license gives the feature, even if the server lent the lease. The client then asks the server to release that lease.
- When the answer to `AcquireLeaseAsync` or `BorrowLeaseAsync` does not come or is not taken, the client asks the server to release the lease, if any, that it issued for this request, before the call returns (see [When an answer is lost](../explanation/floating-licenses.md#when-an-answer-is-lost)):
  - To a server that takes the connection and does not answer, each request of the call waits 30 seconds for its answer. Not counting a wait for another operation of the same client, such as an automatic renewal, the call takes from about 30 to about 90 seconds:
    - About 60 seconds: the acquire or the borrow, then its release.
    - About 90 seconds when a release is still owed from an earlier call: the call sends it first, before the acquire or the borrow.
    - About 30 seconds while the client holds no server license (on premises) or no nonce from the server, as on its first call: the request that fetches one gets no answer, and the call sends no acquire, borrow, or release.
  - A request that never left the device sends no release, so a call whose connection is refused returns at once.
- `GetBorrowedLeases`:
  - It sends no request and so does not compare the lease with one.
  - Expired borrows are deleted.
  - A file that does not verify is left alone and not returned.
  - A borrow that this client released is left out even when its file could not be deleted. That delete is tried again before the saved borrows are read (see `ReleaseLeaseAsync`).
- `ReleaseLeaseAsync`, by the lease:
  - A lease that is not a borrow is `Released` afterwards even when the server could not be reached. The server drops it at its expiry.
  - A borrow that the server refuses with a code other than `ELM_UNKNOWN_LEASE`, or for which the server cannot be reached, keeps its state, its file, and its earlier `LastError`, and raises no event.
  - A lease already lost or released is not sent again, and the call returns `null`.
- `ReleaseLeaseAsync`, when the file of a released borrow cannot be deleted (for example, another program holds it open without allowing the delete, or an access rule forbids the delete):
  - The call still returns `null`, and the lease is `Released`.
  - This client keeps the lease ID in memory and leaves the file out of `GetBorrowedLeases`.
  - It tries the delete again at each later `GetBorrowedLeases` and before `BorrowLeaseAsync` saves a borrow, until it passes.
  - Other clients that use the same installation key folder, and this client after a restart, return that file from `GetBorrowedLeases` as a valid borrow until it expires, although the server has already taken its seats back.
- `ResetServerPin`:
  - It is for a server that was moved to another machine on purpose.
  - It also lets the client lease again from a server that went back to an earlier server license file (see [What a new file cannot take back](../how-to/renew-a-server-license.md#what-a-new-file-cannot-take-back)).
  - It returns `false` when there was no pin or the file cannot be deleted, and always for a client with a license key.
- `DisposeAsync`:
  - It stops the renewal timers.
  - It sends the releases still owed for acquisitions and borrows whose answer did not come or was not taken.
  - It returns the leases that are not borrows, giving up after 5 seconds and ignoring failures. The server drops a lease not returned at its expiry.
  - It releases the key and the connections.
  - Borrows are not returned: they stay valid and on the disk.

| Property or event | Type | What it is |
| --- | --- | --- |
| `InstallationKeyThumbprint` | `string` | The thumbprint of this installation's key, which leases are bound to. |
| `LeaseStateChanged` | `EventHandler<LeaseStateChangedEventArgs>` | Raised when a lease changes state: renewals that fail or recover, reclaims, losses, and releases. More is below the table. |

More on `LeaseStateChanged`:

- It is raised outside the client's lock, so a handler may call `ReleaseLeaseAsync`.
- The changes of the renewal are raised on a timer thread, and exceptions from a handler there are ignored.
- The change of a `ReleaseLeaseAsync` call is raised on the calling thread before the call returns, and an exception from a handler comes out of that call.
- `DisposeAsync` raises no event for the leases it returns.

The settings, `LicenseClientOptions` (each property has an `init` accessor, so it is set only when the object is created; `TryCreate` takes a copy):

| Property | Type | Default | Required | Meaning |
| --- | --- | --- | --- | --- |
| `ProductId` | `string` | none | Yes | The app's product ID: 1 to 64 lowercase letters, digits, and `-`. |
| `ServerUrl` | `Uri` | none | Yes | The URL of the on-premises license server, which must be https (for example `https://licenses.example:7070/`); with `LicenseKey`, the URL of `elm-service`. See below the table. |
| `LicenseKey` | `string?` | `null` | No | The license key to lease from `elm-service`, or `null` for an on-premises server. With a key, the client keeps no server pin. The key is held in memory only and sent only when a lease is acquired. |
| `Trust` | `TrustStore` | none | Yes | The vendor's trust store, which verifies the server license, or with `LicenseKey` the certificates of the service's leases. |
| `ExpectedServerLicenseId` | `string?` | `null` | No | The server license ID the server must hold, or `null` to accept the first one seen and require it afterwards. With an ID, a server moved to another machine is accepted under the same ID. Not allowed with `LicenseKey`. |
| `KeyScope` | `KeyScope` | `KeyScope.User` | No | Where the installation key and the server pins are kept. |
| `DataDirectory` | `string?` | `null` | No | The folder of the installation key and the pins, or `null` for the default folder of the scope ([Where the key is stored](../explanation/devices-and-proofs.md#where-the-key-is-stored)). |
| `SendClientInfo` | `bool` | `false` | No | Whether the host name and the OS user name are sent with each new lease. On premises, `host:` and `user:` entries of the server's [access rules](server-configuration.md#access-rules) use them; the client states them itself and the server cannot check them. |
| `AppVersion` | `string?` | `null` | No | The app version sent with each new lease; at most 64 bytes in UTF-8, without control characters. See below the table. |
| `ClockGuard` | `IClockGuard?` | `null` | No | The clock guard for the server license and the leases, or `null` for a `FileClockGuard` in the file `clock` in the installation key's folder, signed with the installation key. |
| `VerifierOptions` | `LicenseVerifierOptions?` | `null` | No | The verifier's options (the clock skew), or `null` for their defaults. |
| `TimeProvider` | `TimeProvider` | `TimeProvider.System` | No | The clock. It also counts the 30 seconds a request may take, and on Windows a wait to replace the server pin's file; see below the table. |

`ServerUrl` with `LicenseKey`: https, or http on a loopback address for tests and for trying it out locally; production uses https.

`AppVersion`:

- The control characters it must not hold are U+0000 to U+001F, U+007F, and U+0080 to U+009F.
- The library checks only the length. Both servers refuse a lease request whose version holds a control character with `ELM_MALFORMED`.

What `TimeProvider` counts besides the time:

- The 30 seconds a request may take. With a fake clock in tests, a request that stalls never ends until the clock moves. A move of more than 30 seconds while a request is on its way ends it as `ELM_NETWORK_ERROR`.
- On Windows, the wait when the client cannot replace the server pin's file (in `servers/`), for example while another client or program has it open:
  1. The wait starts only when a replacement is refused.
  2. The client tries again every 100 milliseconds of this clock, for up to 2 seconds, on the thread that runs the call, which it blocks (the wait is not awaited).
  3. Then it fails as when the file cannot be written (`ELM_INTERNAL_ERROR`).

  With a fake clock that the test does not move, the wait does not end. Move the clock from another thread, or do not hold the client's files open while a call runs.
