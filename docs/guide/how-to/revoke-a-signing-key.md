---
sidebar_position: 8
---

# Revoke a signing key

This guide is for a vendor whose signing key has leaked, or may have, and for the developers and administrators who must act with them.

A thief with the key can sign licenses that every app accepts, also with an issue time in the past. So neither the key's certificate nor revoking licenses stops them. Only revoking the key ID does:

- Every license and cloud lease that the key signed then fails with `ELM_KEY_REVOKED`, the legitimate ones too.
- This holds wherever the list of revoked key IDs reaches.

The guide:

- replaces the key in `elm-service` and revokes the old one there in one restart;
- shows what the revocation does with a license file;
- says what must reach the apps, the license servers, and the customers.

It starts where `elm-service` is running at `http://127.0.0.1:8080` with the root key, the signing key, and the settings of [Run the hosted activation service and activate a .NET app online](../tutorials/activate-an-app-online.md). [When a signing key leaks](../explanation/trust-chain.md#when-a-signing-key-leaks) explains the reasons for each step.

<!-- steps:after page=docs/guide/tutorials/activate-an-app-online.md -->

## Before you start

Type the commands in the folder of the tutorial, with its `tools` folder on your `PATH`.

If the service is stopped, start it again in a second terminal, as in [Start the service](../tutorials/activate-an-app-online.md#start-the-service).

The key to revoke here is the one the service signs with now:

- It is the file that `signing.key` names in `service.json`.
- Its key ID is the `keyId` of [`GET /v1/admin/signing-key`](../reference/administration-api.md#get-v1adminsigning-key).

The commands below use the file names of the tutorial:

| File | What it is |
| --- | --- |
| `root.key.pem` | the root key |
| `root.pub.pem` | the root public key |
| `signing.key.pem` | the service's signing key |
| `signing.pub.pem` | its public key |
| `signing.cert` | its certificate |
| `service.json` | the settings file |

If you have replaced the key since, for example with [Rotate the signing key](rotate-the-signing-key.md):

- Use the files of the key the service uses now in place of `signing.key.pem`, `signing.pub.pem`, and `signing.cert`, such as `signing-2.key.pem`.
- Give the new key file names that no key has used yet, such as `signing-3.key.pem`, `signing-3.pub.pem`, and `signing-3.cert`.

In the outputs below, the key IDs, the token ID, and the dates are fake. On your machine they are different every time.

## Plan the order

Revoking the key ID works only where the list reaches, and it stops the legitimate licenses of that key too. Take the steps in this order:

1. Replace the key in `elm-service`, and revoke the old one there, as below.
   - `elm-service` does not start when its own signing key is revoked, so both changes go in at the same restart.
2. Give every customer a license signed by the new key.
   - A device that refreshes online gets one at its next refresh.
   - A device without a network gets one when its refresh files are carried, as in [Refresh the license file](activate-a-device-without-a-network.md#refresh-the-license-file).
   - Issue again every license file that you gave by hand: files from `elm license issue`, unbound license files, and server licenses made with `elm`.
   - A license server activated through `elm-service` gets a new server license at its next refresh, online or by refresh files.
3. Add the old key ID to `trust.revokedKeyIds` of the license servers you run, and restart each one.
   - Restart it because `elm-server` reads the setting only when it starts.
   - Tell your customers to do the same on theirs.
   - Do it only once the server has a server license signed by the new key: with a server license signed by a revoked key, `elm-server` does not start.
4. Ship an app version whose trust store lists the old key ID as revoked.
   - Until a device runs it, the device accepts every license of the old key, forged ones included.
   - Once it runs it, the device refuses an old-key license file it still keeps, also in its grace period.
   - So ship it after your devices have refreshed, or have the app refresh when it sees `ELM_KEY_REVOKED`, as below.

The figure shows which step waits for which:

```mermaid
flowchart TD
    A["elm-service: switch to the new key and list the old key ID in trust.revokedKeyIds, at one restart"] --> B["Every customer gets a license signed by the new key"]
    B --> C["Each license server with a server license of the new key: list the old key ID in trust.revokedKeyIds, and restart"]
    B --> D["Ship an app version that lists the old key ID as revoked: after the devices have refreshed, or with an app that refreshes on ELM_KEY_REVOKED"]
```

## A license file that the key signed

To see what the revocation does, issue a license file with the current key now, as a vendor issues a file by hand. This one has no expiry: such a file can be stopped only by revoking its key.

<!-- steps:run -->
```shell
elm license issue --signing-key signing.key.pem --certificate signing.cert --product acme-cad --license-id old-key-license --feature pro --expires never --trust root.pub.pem --out old-key.elmlic
```

`elm` asks for the signing key's passphrase, warns about the missing expiry, and prints the license file:

```text
Passphrase for 'signing.key.pem':
warning: The license has no expiry. It cannot be revoked once delivered.
license file: old-key.elmlic
license ID: old-key-license
token ID: FAKEjti000000000000002
```

The warning says that this file cannot be revoked on its own:

- The service has no record of a file issued by hand, so there is nothing to revoke there.
- Without an expiry, the file never stops being valid.

Revoking the key that signed it stops it in every app and server whose trust store lists the key as revoked, as below.

## Find the key ID

Print the key ID of the key to revoke, from its public key:

<!-- steps:run capture=old-key-id -->
```shell
elm key thumbprint signing.pub.pem
```

`elm` prints it, `<old-key-id>` below:

```text
FAKE-SIGNING-KEY-ID-000000000000000000000S1
```

It is the `signing key` that the service's line `service.started` names, and the `keyId` of [`GET /v1/admin/signing-key`](../reference/administration-api.md#get-v1adminsigning-key).

## Replace the key and revoke it in the service

### Create and certify the new key

Create a new signing key and certify it, as in [Create the new signing key](rotate-the-signing-key.md#create-the-new-signing-key). That page has the steps.

On the machine that runs the service:

1. Remove `ELM_KEY_PASSPHRASE` from the terminal, so that `elm` asks for the new passphrase:
   - In PowerShell, type `Remove-Item Env:ELM_KEY_PASSPHRASE -ErrorAction SilentlyContinue`.
   - In Bash or zsh, type `unset ELM_KEY_PASSPHRASE`.
2. Create the key with `elm key signing create`. Give it a new passphrase, which differs from the root key's and from the leaked key's.
3. Carry the new public key `signing-2.pub.pem` to the offline machine that holds the root key.

On the offline machine that holds the root key:

1. Run `elm key certify`.
2. Carry back only the certificate `signing-2.cert`.

Never bring the root key to the machine that runs the service.

The block below has both commands; type each on its machine. Add `log` to `--use` when your settings set `usageLog.directory`:

<!-- steps:run -->
```shell
elm key signing create --out signing-2.key.pem --public-out signing-2.pub.pem
elm key certify --root root.key.pem --public signing-2.pub.pem --use license,lease --out signing-2.cert
```

<!-- steps:expect -->
```text
certificate: signing-2.cert
uses: license, lease
```

### Change the settings

In `service.json`:

- change `signing` to the new key and its certificate;
- list the old key ID in `trust.revokedKeyIds`.

Replace `<old-key-id>` with the key ID that `elm key thumbprint` printed:

<!-- steps:file path=service.json -->
```json
{
  "database": {
    "provider": "sqlite",
    "connectionFile": "database.connection"
  },
  "signing": {
    "key": "signing-2.key.pem",
    "certificates": ["signing-2.cert"]
  },
  "trust": {
    "rootKeys": ["root.pub.pem"],
    "revokedKeyIds": ["<old-key-id>"]
  },
  "nonce": {
    "secretFile": "nonce.secret"
  },
  "bootstrapOwner": {
    "iss": "https://idp.example",
    "sub": "tutorial"
  }
}
```

### Restart the service

Restart the service as in [Restart the service with the new key](rotate-the-signing-key.md#restart-the-service-with-the-new-key), which also lists what the service prints when it does not start:

1. Press Ctrl+C in the second terminal.
2. Read the new key's passphrase into `ELM_SIGNING_PASSPHRASE` there.
3. Start it again:

<!-- steps:background ready=http://127.0.0.1:8080/health -->
```shell
elm-service --config service.json
```

The line `service.started` of its log names the new key.

The service now signs with the new key only, and it refuses to start with the old one. With `signing` set back to the old key, it ends with exit code 1 and this line:

```text
No certificate that the trust store vouches for lets the signing key FAKE-SIGNING-KEY-ID-000000000000000000000S1 sign for License, Lease at 2026-01-15T09:30:00Z.
```

### Take the old key's files out of use

Once the service runs with the new key, take the old key's files out of use, as in [Take the old key out of use](rotate-the-signing-key.md#take-the-old-key-out-of-use):

- Keep its public key `signing.pub.pem`, or the key ID you printed, to tell others what to revoke.
- Keep its certificate out of `signing.certificates`.
- Delete the leaked private key `signing.key.pem` and every copy of it, so that no one gives it to the service or signs with it again.

## See what the revocation does

The service's list reaches no app. An app whose trust store lists no revoked key still accepts the old key's file.

`elm license verify` checks a file with the same verifier as an app. Without `--revoked`, it shows what such an app sees:

<!-- steps:run -->
```shell
elm license verify old-key.elmlic --trust root.pub.pem --product acme-cad --feature pro
```

<!-- steps:expect -->
```text
valid: license old-key-license, product acme-cad, kind standard
expires: never
features: pro
```

With `--revoked` and the old key ID, it shows what an app version that lists the key sees:

<!-- steps:run exit=1 -->
```shell
elm license verify old-key.elmlic --trust root.pub.pem --revoked <old-key-id> --product acme-cad --feature pro
```

<!-- steps:expect -->
```text
invalid: ELM_KEY_REVOKED: The license was signed by a revoked key.
```

The verifier checks the token's key ID against the revoked key IDs before its certificates, its signature, and its payload. So the file fails even though it has no expiry and its signature is correct.

## Revoke the key in the apps

The app developer adds the old key ID to the revoked key IDs of the app's trust store, and ships the new version:

- In .NET, the `revokedKeyIds` of [`TrustStore.Create`](../reference/dotnet-api.md#truststore).
- In C, `revoked_key_ids` of [`elm_verifier_options`](../reference/c-api.md#elm_verifier_options), and of `elm_activation_options` and `elm_client_options`.

The list reaches a device only with that version. There is no revocation list fetched over the network.

A device that still keeps a license file of the old key then gets `ELM_KEY_REVOKED` from `Check`. What happens next depends on the device:

- **An app that activates online** can refresh at that point, with `RefreshAsync` in .NET or `elm_activation_refresh` in C. The service answers with a license file signed by the new key, and the app checks again.
- **A device without a network** needs its refresh files carried. Ship the version to such devices only after they have refreshed.

The figure shows the online case:

```mermaid
sequenceDiagram
    participant A as App version that lists the old key ID as revoked
    participant S as elm-service
    A->>A: Check the kept license file of the old key
    Note over A: ELM_KEY_REVOKED
    A->>S: refresh, with RefreshAsync or elm_activation_refresh
    S-->>A: a license file signed by the new key
    A->>A: Check again
```

## Revoke the key on license servers

Do this only after the server has a server license signed by the new key. With a server license signed by the old key, the server then does not start.

On each `elm-server`:

1. Add the old key ID to `trust.revokedKeyIds` (see [elm-server configuration](../reference/server-configuration.md#trust)).
2. Restart the server: it reads the setting only when it starts.

From then on it refuses a server license signed by the old key.

Tell your customers the key ID, so that they do the same on their servers.

## See also

- [When a signing key leaks](../explanation/trust-chain.md#when-a-signing-key-leaks): why each step is needed, and what a revocation does not reach.
- [Rotate the signing key](rotate-the-signing-key.md): each step of replacing the key, and checking that devices keep working.
- [`trust`](../reference/service-configuration.md#trust) in the `elm-service` configuration.
- [`elm license verify`](../reference/elm-cli.md#elm-license-verify) and [`elm key thumbprint`](../reference/elm-cli.md#elm-key-thumbprint): every option.
