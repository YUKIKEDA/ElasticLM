---
sidebar_position: 22
---

# Activate a server license with elm-service

This guide is for a vendor who sells floating licenses through `elm-service`, and for the customer's administrator who runs `elm-server`.

Instead of issuing the server license by hand, the vendor creates it in the service, and the administrator activates the server with its license key.

The server then renews the license from the service:

- On its own, when it can reach the service.
- With request and answer files, when it cannot.

The guide starts where `elm-service` is running at `http://127.0.0.1:8080` with the settings of [Run the hosted activation service and activate a .NET app online](../tutorials/activate-an-app-online.md). The server is set up here, as in [Run a license server and lease a floating license in a .NET app](../tutorials/use-a-floating-license.md).

The figure shows who sends what in the steps below:

```mermaid
sequenceDiagram
    participant V as Vendor (elm)
    participant S as elm-service
    participant A as Administrator (elm server)
    participant R as elm-server
    V->>S: elm admin request POST /v1/admin/policies, POST /v1/admin/licenses
    S-->>V: the license key
    V->>A: the license key
    Note over R: elm-server --config server.json, the first start: it makes the installation key and stops
    A->>S: elm server activate with the license key
    S-->>A: server.elmlic, seq 1
    Note over R: elm-server --config server.json
    alt Renew online, with service.url
        R->>S: renewal, when the file has refreshWindow days left
        S-->>R: the next file, written to the path of license
        A->>S: or at once: elm server refresh
        S-->>A: the next file, written to the path of license
        A->>R: elm has the running server reload the license
    else Renew offline, without service.url
        Note over R: service removed from server.json, and elm-server started again
        A->>A: elm server refresh-request writes refresh.elmreq
        A->>V: refresh.elmreq
        V->>S: elm offline process --in refresh.elmreq
        S-->>V: refresh.elmresp
        V->>A: refresh.elmresp
        A->>R: elm server import writes the next file, and has the running server reload it
    end
```

<!-- steps:after page=docs/guide/tutorials/activate-an-app-online.md -->

## Before you start

In this guide, one machine plays both parts: you type the vendor's and the administrator's commands in the same first terminal, in the folder of the tutorial. In real use, the vendor works on its own machine, and the administrator on the server's.

- The `tools` folder of the tutorial must be on the `PATH` of each terminal you use. If you closed the terminal, add it again as in [Before you start](../tutorials/activate-an-app-online.md#before-you-start) of the tutorial.
- If the service is stopped, start it again in a second terminal, as in [Start the service](../tutorials/activate-an-app-online.md#start-the-service).
- If `ELM_API_KEY` is not set:
  1. Make a new API key with `elm-service setup --config service.json`.
  2. Read it into `ELM_API_KEY` as in [The first API key](../tutorials/activate-an-app-online.md#the-first-api-key).

  `elm-service setup` makes a new key each time it runs, also while the service runs. The keys it made before stay valid.
- You need the ID of the product `acme-cad`, `<product-id>` below. The tutorial printed it when it created the product.

  If you no longer have it, this command lists the products with their IDs:

  ```shell
  elm admin request GET /v1/admin/products --url http://127.0.0.1:8080
  ```
- Port 7070 must be free: the server listens on it. If another program uses it, the server says so when it starts, as [Start the server](../tutorials/use-a-floating-license.md#start-the-server) of the floating license tutorial shows.

### Where the tutorial folder may be

The server keeps its private key in a folder inside the tutorial folder ([Which folders the server accepts](../reference/server-configuration.md#which-folders-the-server-accepts)). So the folder has these rules:

- It must be inside your home folder (your user folder on Windows).
- On Linux and macOS, it must not be writable by your group or by others. `chmod go-w .` in the folder makes sure of that.

The server also keeps a socket file in `server-data` inside the folder, and the path of a socket file has a limit ([Data folder](../reference/server-configuration.md#data-folder)). So the full path of the tutorial folder may be at most:

- 84 bytes in UTF-8 on Windows and Linux.
- 80 bytes on macOS.

A character outside ASCII takes 2 to 4 bytes. If the server prints this line when it starts, move the folder to a shorter path inside your home folder:

```text
error: The path of the administration socket …
```

In this guide you run the server and the `elm server` commands as yourself. In real use, run the `elm server` license commands as the user that `elm-server` runs as ([elm server](../reference/elm-cli.md#elm-server)).

### Download elm-server

1. Download `elm-server` from the same release as the tutorial's tools: the archive `elm-server-<version>-<RID>` on the [Releases page](https://github.com/YUKIKEDA/ElasticLM/releases). Do not take the one whose name ends in `-symbols`.
2. Check it as described in [Checking a download](https://github.com/YUKIKEDA/ElasticLM/blob/main/SECURITY.md#checking-a-download) in `SECURITY.md`.
3. Extract it into `tools`:
   - In PowerShell on Windows, type `Expand-Archive elm-server-<version>-<RID>.zip -DestinationPath tools -Force`. `-Force` lets it overwrite the `LICENSE` file that is already there.
   - On Linux and macOS, type `tar -xzf elm-server-<version>-<RID>.tar.gz -C tools`.

<!-- steps:prebuilt name=elm-server -->

## Create a server license in the service

A server license comes from a policy whose `licenseKind` is `server`. Such a policy has these settings:

- `binding` must be `nodeLocked`, the default: each license file is bound to the server's installation key.
- `floating` must not be `cloud`. The policy below sets `onPremises`, which the service accepts and treats as `none`, the default. What makes the customer's `elm-server` lease the seats is `licenseKind` `server`.

The other settings may keep their defaults:

- `maxActivations` 1: a license activates one server.
- `tokenLifetime` 30 days and `refreshWindow` 20 days: the service issues each file for 30 days, and the server renews it in the last 20.
- `leaseDuration` 10 minutes, and no `borrowLimit`: apps hold each lease for up to 10 minutes and cannot borrow.

[Choose the settings](set-up-a-policy.md#choose-the-settings) lists them all.

1. Create the policy for the product of the tutorial, replacing `<product-id>` with its ID:

<!-- steps:file path=server-policy.json -->
```json
{"productId":"<product-id>","name":"Floating server","licenseKind":"server","floating":"onPremises"}
```

<!-- steps:run capture=server-policy-id pattern="([0-9a-f]{8}-[0-9a-f-]{27})" -->
```shell
elm admin request POST /v1/admin/policies --body server-policy.json --url http://127.0.0.1:8080
```

Its `id` is `<server-policy-id>` below.

2. Create a server license with five seats of `pro`. A server license needs `seats` for each feature: the number of copies of the app that may hold the feature at the same time.

<!-- steps:file path=server-license.json -->
```json
{"policyId":"<server-policy-id>","name":"Customer server","features":[{"code":"pro","seats":5}]}
```

<!-- steps:run capture=server-license-key pattern="(ELM(?:-[0-9A-Z]{5}){4})" env=ELM_LICENSE_KEY -->
```shell
elm admin request POST /v1/admin/licenses --body server-license.json --url http://127.0.0.1:8080
```

`elm` prints the license:

- The `key` at the end is its license key, which the vendor gives to the customer's administrator. The service shows it only in this answer.
- The `id` at the start is the license ID, which the server shows later.

```text
{"id":"01960000-0000-7000-8000-000000000302","productId":"01960000-0000-7000-8000-000000000101","policyId":"01960000-0000-7000-8000-000000000203","name":"Customer server","features":[{"code":"pro","ver":null,"seats":5,"expiresAt":null}],"maxActivations":null,"state":"active","createdAt":"2026-01-15T09:30:00Z","expiresAt":null,"suspendedAt":null,"revokedAt":null,"meta":{},"deactivations":0,"key":"ELM-FAKE0-0000S-ERVER-00000"}
```

## Set up the server

Create `server.json` in the tutorial folder:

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
  "service": {
    "url": "http://127.0.0.1:8080"
  }
}
```

- `trust.rootKeys` is the vendor's root public key, which certifies the service's signing key.
- `service.url` is the vendor's `elm-service`. With it, the server renews its license there on its own.
  - Use the service's `https` address in real use. `http` is accepted on a loopback address only.
  - The environment variable `ELM_SERVICE_URL` sets it too.
- `license` is where the license file goes. It does not exist yet: the activation writes it.

[elm-server configuration](../reference/server-configuration.md) lists every setting.

Start the server once to make its installation key, the key the license is bound to:

<!-- steps:run exit=1 -->
```shell
elm-server --config server.json
```

The server stops at once with exit code 1, because it has no license yet. It prints one line that names its installation key and starts with this text:

```text
error: The server license 'server.elmlic' does not exist.
```

That is expected. The key stays in `server-data`.

## Activate the server

You activate the server with the license key. `elm server activate` takes the key from the environment variable `ELM_LICENSE_KEY`, never from the command line, where it would stay in the shell's history. How you give it the key depends on where you run it:

- When you activate a server yourself, leave the variable unset. `elm` asks for the key and does not show what you type, so you can paste it there.
- In CI, set the variable from the CI service's secrets.
- In this guide, read the key into the variable instead, so that the steps below are the same for every reader.

1. Copy the key from the license's answer.
2. In the first terminal, read it into `ELM_LICENSE_KEY`:
   - In PowerShell 7.1 or later, type `$env:ELM_LICENSE_KEY = Read-Host -MaskInput`, paste the key, and press Enter. PowerShell shows an asterisk for each character.
   - In Bash or zsh, type `read -rs ELM_LICENSE_KEY; export ELM_LICENSE_KEY`, paste the key, and press Enter. Nothing is shown.
3. Activate the server. The `elm server` commands that activate and renew do not read `server.json`. So each one below names the product, the data folder, and the root public key, and the ones that write a license file name its path:

<!-- steps:run capture=first-seq pattern="seq (1):" -->
```shell
elm server activate --product acme-cad --data server-data --trust root.pub.pem --service http://127.0.0.1:8080 --license server.elmlic
```

`elm` prints the license ID, the license's sequence number, and the path it wrote, and then that the server is not running yet:

<!-- steps:expect -->
```text
The server is not running; it reads the license when it starts.
```

The full output looks like this:

```text
license 01960000-0000-7000-8000-000000000302, seq 1: server.elmlic
The server is not running; it reads the license when it starts.
```

The sequence number starts at 1 and goes up with each renewal. With it, a server, and the service, can tell a newer file of the license from an older one.

The activation itself stays in `server-data`. The service counts it against the license's activations.

4. Open a third terminal in the tutorial folder, with `tools` on its `PATH`, and start the server there:

<!-- steps:background ready=https://127.0.0.1:7070/v1/server/license -->
```shell
elm-server --config server.json
```

The server keeps running and prints its log. Its last line is `server.started`, with the license ID of the activation:

```text
info: elm-server[1]
      server.started: listening on port 7070 as https://127.0.0.1:7070/, key FAKE-SERVER-KEY-00000000000000000000000000K, license 01960000-0000-7000-8000-000000000302, in 68 ms; reclaim window until 2026-01-15T09:41:00.0000000+00:00
```

## Renew online

With `service.url`, the server renews the license on its own:

- It asks the service when the file enters its last `refreshWindow` days, here 20 days before it expires.
- When a renewal fails, it waits an hour, or the time the service names when that is longer (at most 24 hours), and tries again.
- It stops trying in these cases:
  - The service no longer knows the activation.
  - The service refuses the renewal because the server looks like a copy of another ([Clone detection with the sequence number](../explanation/activation.md#clone-detection-with-the-sequence-number)).
  - The service refuses the renewal because the server's [proof](../explanation/devices-and-proofs.md#proofs) does not verify.
- Each new file goes to the path of `license`. The server reads it while it runs, so apps keep their leases.

```mermaid
flowchart TD
    W["The file enters its last refreshWindow days"] --> Q[The server asks the service for the next file]
    Q --> OK{Renewed?}
    OK -- yes --> F["The new file goes to the path of license, and the server reads it while it runs"]
    OK -- no --> STOP{"Does the service no longer know the activation, or refuse it as a copy or for its proof?"}
    STOP -- yes --> END[The server stops trying]
    STOP -- no --> WAIT["The server waits an hour, or the time the service names when that is longer (at most 24 hours)"]
    WAIT --> Q
```

### Renew at once

To renew at once, for example after the vendor added seats to the license, run `elm server refresh`. It renews whenever you run it, also before the `refreshWindow`. It needs `--service` too, since it does not read `server.json`:

<!-- steps:run capture=second-seq pattern="seq (2):" -->
```shell
elm server refresh --product acme-cad --data server-data --trust root.pub.pem --service http://127.0.0.1:8080 --license server.elmlic
```

`elm` prints the new file with the next sequence number, and that the running server read it:

<!-- steps:expect -->
```text
The server reloaded the license.
```

The full output looks like this:

```text
license 01960000-0000-7000-8000-000000000302, seq 2: server.elmlic
The server reloaded the license.
```

### If the server keeps its old license

If the server keeps its old license instead, `elm` prints a line that starts with this text:

```text
error: the server kept its license:
```

- The code and the reason follow it.
- `elm` ends with exit code 1.
- The new file is written all the same.

One such code is `ELM_CLOCK_TAMPERED`, when the server's clock was set forward and back again:

```text
error: the server kept its license: ELM_CLOCK_TAMPERED: The server license does not verify: The clock has been set back. This server's installation key is FAKE-SERVER-KEY-00000000000000000000000000K.
```

- Every message of a license that does not verify ends with the server's installation key. The key is not the cause here.
- A renewal by the server itself hands the server the service's time, which clears the error. `elm` is a separate program and cannot.

**What to do:** Correct the clock. The server then takes a new license at its next online renewal, or reads this file when it starts again.

### Check that the server renews on its own

`elm server status --json` shows whether the server renews on its own. Like the other `elm server` commands that ask the running server, it needs only the data folder:

<!-- steps:run -->
```shell
elm server status --data server-data --json
```

The last member of the answer is `autoRefresh`:

<!-- steps:expect -->
```text
  "autoRefresh": true
```

## Renew offline

A server that cannot reach the service renews with files instead. The server writes a request, the vendor answers it in the service, and the server imports the answer.

While `service.url` is set and the server runs, `elm server refresh-request` refuses with `ELM_INVALID_STATE`, since such a server renews online.

1. Remove `service` from `server.json`. Make sure `ELM_SERVICE_URL` is not set in the server's terminal either:

<!-- steps:file path=server.json -->
```json
{
  "product": "acme-cad",
  "listen": "https://127.0.0.1:7070",
  "license": "server.elmlic",
  "dataDirectory": "server-data",
  "trust": {
    "rootKeys": ["root.pub.pem"]
  }
}
```

2. The server reads `server.json` only when it starts. Press Ctrl+C in the third terminal, and start the server there again:

<!-- steps:background ready=https://127.0.0.1:7070/v1/server/license -->
```shell
elm-server --config server.json
```

The activation in `server-data` stays the same.

3. Write the request file:

<!-- steps:run -->
```shell
elm server refresh-request --product acme-cad --data server-data --trust root.pub.pem --out refresh.elmreq
```

<!-- steps:expect -->
```text
request: refresh.elmreq
```

4. The administrator sends `refresh.elmreq` to the vendor.
5. The vendor answers it with `elm offline process`, as for an app's offline request in [Activate a device without a network](activate-a-device-without-a-network.md). Where `elm` sends the request depends on the credentials it finds:
   - With `ELM_API_KEY` set, to the administration API, which writes it to the audit log.
   - Without it, but with a saved `elm admin login` for this service, to the administration API too.
   - With neither, to the service's public endpoint for devices.

<!-- steps:run -->
```shell
elm offline process --url http://127.0.0.1:8080 --in refresh.elmreq --out refresh.elmresp
```

`elm` prints these, in this order:

- The activation ID, which the service gave the server when it activated.
- The license ID.
- The new sequence number.
- The answer file.

```text
activation 01960000-0000-7000-8000-000000000402, license 01960000-0000-7000-8000-000000000302, seq 3: refresh.elmresp
```

6. The vendor sends `refresh.elmresp` back, and the administrator imports it:

<!-- steps:run capture=third-seq pattern="seq (3):" -->
```shell
elm server import refresh.elmresp --product acme-cad --data server-data --trust root.pub.pem --license server.elmlic
```

<!-- steps:expect -->
```text
The server reloaded the license.
```

As online, `elm` first prints this line:

```text
license 01960000-0000-7000-8000-000000000302, seq 3: server.elmlic
```

Renew this way before the file expires: without `service.url`, the server does not renew on its own.

## Activate offline, and move a server

### Activate offline

A server that never reaches the service is activated with files too, with no `service` in `server.json`:

1. Start the server once to make its key, as above.
2. `elm server activate-request` writes the request. It takes the license key from `ELM_LICENSE_KEY`, as `elm server activate` takes it. The request file holds the license key:
   - On Linux and macOS, `elm` writes it readable by its owner only.
   - On Windows, it takes the access rules of its folder, so keep it in a folder that others cannot read.
3. Send the request file to the vendor in a way that others cannot read.
4. The vendor answers it with `elm offline process`.
5. `elm server import` reads the answer and writes the license file.
6. Start the server after that. It then renews offline, as above.

### Move a server

To move the license to another server, stop the server first, and free its activation:

- Online, `elm server deactivate` does it.
- Offline:
  1. `elm server deactivate-proof` removes the activation and writes a deactivation proof.
  2. The vendor processes it with `elm offline process`.
  3. Once the service has it, `elm server forget-proof` lets the server activate again.

Do not just delete `server-data`. The service would keep counting the activation, and with `maxActivations` 1, the license could not activate another server.

[Server license commands](../reference/elm-cli.md#server-license-commands) lists every option of these commands.

## When you are done

1. Press Ctrl+C in the third terminal to stop the server.
2. Press Ctrl+C in the second terminal to stop the service.

The license key stays in `ELM_LICENSE_KEY` of the first terminal until you close it, or until you remove it:

- In PowerShell: `Remove-Item Env:ELM_LICENSE_KEY`
- In Bash or zsh: `unset ELM_LICENSE_KEY`

## See also

- [Renew a server license](renew-a-server-license.md): a server license that the vendor issues by hand.
- [Running `elm-server`](../explanation/floating-licenses.md#running-elm-server): what the server gets from the vendor, and how it renews.
- [Server license commands](../reference/elm-cli.md#server-license-commands) and [`service`](../reference/server-configuration.md#service): every option and setting.
