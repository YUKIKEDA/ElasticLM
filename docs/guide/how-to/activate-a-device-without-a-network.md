---
sidebar_position: 3
---

# Activate a device without a network

This guide is for a vendor whose customers run the app on devices that never reach `elm-service`, and for the developer who builds the app.

The exchange goes like this:

1. The app on the device writes a request file.
2. A person carries it to a computer that can reach the service.
3. There, `elm offline process` gets the answer file.
4. The app imports the answer and keeps its license file.

The same exchange refreshes the license file before it expires.

The guide starts where:

- `elm-service` is running at `http://127.0.0.1:8080`.
- Your terminal has one of its API keys in the environment variable `ELM_API_KEY`.
- The service has a product with a feature.

[Run the hosted activation service and activate a .NET app online](../tutorials/activate-an-app-online.md) sets all of this up. [Offline activation by file exchange](../explanation/activation.md#offline-activation-by-file-exchange) explains how the exchange works.

The figure shows the exchange that the steps below make:

```mermaid
sequenceDiagram
    participant D as App on the device (offline-app)
    participant C as elm on a connected computer
    participant S as elm-service
    D->>D: the command request calls CreateActivationRequestAsync and writes request.elmreq
    D->>C: a person carries request.elmreq
    C->>S: elm offline process --in request.elmreq
    S-->>C: the answer, written to response.elmresp
    C->>D: a person carries response.elmresp
    D->>D: the command import calls ImportResponseAsync, which keeps the license file
    Note over D,S: Before the license file expires, refresh the same way: the command refresh writes refresh.elmreq
```

<!-- steps:after page=docs/guide/tutorials/activate-an-app-online.md -->

## Before you start

Type the commands in the folder of the tutorial, with its `tools` folder on your `PATH`. In a new terminal, add it again:

- In PowerShell on Windows, type `$env:PATH = "$PWD/tools;$env:PATH"`.
- In Bash or zsh, type `export PATH="$PWD/tools:$PATH"`.

The app below also uses these files of the tutorial folder:

- the root public key `root.pub.pem`
- the folder `packages` with the two ElasticLM packages
- the file `nuget.config`

If the service or the API key is missing:

- **The service is stopped:** start it again in a second terminal, as in [Start the service](../tutorials/activate-an-app-online.md#start-the-service).
- **`ELM_API_KEY` is not set**, for example because you closed the terminal:
  1. Make a new API key with `elm-service setup --config service.json`.
  2. Read it into `ELM_API_KEY` as in [The first API key](../tutorials/activate-an-app-online.md#the-first-api-key).

  `elm-service setup` makes a new key each time it runs, also while the service runs. The keys it made before stay valid.

The examples use the values of the tutorial:

- the product `acme-cad`
- its feature `pro`
- the service at `http://127.0.0.1:8080`

Replace them with your own. In the files below, `<product-id>` is the `id` of your product. This command lists it with the product's `code`:

<!-- steps:run -->
```shell
elm admin request GET /v1/admin/products --url http://127.0.0.1:8080
```

In the outputs below, the IDs, the license key, and the times are fake. On your machine they are different every time.

Here the device and the connected computer are the same machine. In real use, only the request file and the answer file go from one to the other.

## Create a license for the device

A device without a network refreshes its license file only when someone carries the files. So give its license a policy with a longer license file.

With the defaults:

- Each license file is valid for 30 days.
- The app keeps working 7 days after that.
- So someone must carry each refresh, and at most 37 days may pass between two refreshes.

This policy:

- makes license files valid for 90 days (`tokenLifetime`, 7,776,000 seconds)
- makes their refresh due in their last 30 days (`refreshWindow`, 2,592,000 seconds)

[Set up a policy](set-up-a-policy.md) describes the other settings.

<!-- steps:file path=offline-policy.json -->
```json
{"productId":"<product-id>","name":"Offline, 90-day files","tokenLifetime":7776000,"refreshWindow":2592000}
```

<!-- steps:run capture=offline-policy-id pattern="([0-9a-f]{8}-[0-9a-f-]{27})" -->
```shell
elm admin request POST /v1/admin/policies --body offline-policy.json --url http://127.0.0.1:8080
```

Its `id` is `<offline-policy-id>` below. Create a license with the feature `pro` under it:

<!-- steps:file path=offline-license.json -->
```json
{"policyId":"<offline-policy-id>","name":"Offline customer","features":[{"code":"pro"}]}
```

<!-- steps:run capture=offline-license-key pattern="(ELM(?:-[0-9A-Z]{5}){4})" -->
```shell
elm admin request POST /v1/admin/licenses --body offline-license.json --url http://127.0.0.1:8080
```

`elm` prints the license. The `key` at the end is its license key, `<offline-license-key>` below, which the customer types into the app:

```text
{"id":"01960000-0000-7000-8000-000000000302","productId":"01960000-0000-7000-8000-000000000101","policyId":"01960000-0000-7000-8000-000000000203","name":"Offline customer","features":[{"code":"pro","ver":null,"seats":null,"expiresAt":null}],"maxActivations":null,"state":"active","createdAt":"2026-01-15T09:30:00Z","expiresAt":null,"suspendedAt":null,"revokedAt":null,"meta":{},"deactivations":0,"key":"ELM-FAKE0-0000K-EY000-00001"}
```

## Create the app

This guide uses a small console app, `offline-app`, with one command for each step. Create it, and add the `ElasticLM.Client` package to it from `packages`:

<!-- steps:run -->
```shell
dotnet new console -o offline-app
dotnet add offline-app package ElasticLM.Client --prerelease --source packages
```

`dotnet add` also keeps a copy of the packages in NuGet's global packages folder.

- `dotnet nuget locals global-packages --list` shows where it is, also when the environment variable `NUGET_PACKAGES` moves it.
- That folder holds the packages of every project on this machine. Once you have tried ElasticLM, delete only its folders `elasticlm.licensing` and `elasticlm.client` there.

Replace the content of `offline-app/Program.cs` with this code. The steps below name the method of `ActivationClient` that each command calls:

<!-- sample: samples/ActivateOffline/Program.cs -->
<!-- steps:file path=offline-app/Program.cs -->
```csharp
using ElasticLM.Client;
using ElasticLM.Licensing;

// Activates and refreshes an installation of acme-cad with files that a person carries to elm-service and back, checks the
// feature pro, and deactivates it online or with a deactivation proof.
//
//   app <root-public-key.pem> <data-folder> request <key> <request-file>
//   app <root-public-key.pem> <data-folder> refresh <request-file>
//   app <root-public-key.pem> <data-folder> import <response-file>
//   app <root-public-key.pem> <data-folder> deactivate <service-url>
//   app <root-public-key.pem> <data-folder> deactivate-proof <proof-file>
//   app <root-public-key.pem> <data-folder> forget
//
// A real app embeds the root public key, and the service URL if it deactivates online, instead of reading them from the
// command line.
const string ProductId = "acme-cad";
const string FeatureId = "pro";

string? command = args.Length > 2 ? args[2] : null;
int length = command switch
{
    "request" => 5,
    "refresh" or "import" or "deactivate" or "deactivate-proof" => 4,
    "forget" => 3,
    _ => -1,
};
if (args.Length != length)
{
    Console.Error.WriteLine("usage: app <root-public-key.pem> <data-folder> <command> [arguments]");
    Console.Error.WriteLine(
        "commands: request <key> <file>, refresh <file>, import <file>, deactivate <service-url>, deactivate-proof <file>, forget"
    );
    return 2;
}

try
{
    // Only the online deactivation reaches the service; the other commands work with files alone.
    var options = new ActivationClientOptions
    {
        ProductId = ProductId,
        ServiceUrl = command == "deactivate" ? new Uri(args[3]) : null,
        Trust = TrustStore.Create([File.ReadAllText(args[0])], revokedKeyIds: []),
        DataDirectory = args[1],
    };
    if (!ActivationClient.TryCreate(options, out ActivationClient? created, out LicenseError? error))
    {
        Console.Error.WriteLine($"error: {error!.WireName}: {error.Message}");
        return 2;
    }

    await using ActivationClient client = created!;

    return command switch
    {
        "request" => await RequestAsync(client, args[3], args[4]),
        "refresh" => await RefreshAsync(client, args[3]),
        "import" => await ImportAsync(client, args[3]),
        "deactivate" => await DeactivateAsync(client),
        "deactivate-proof" => await DeactivationProofAsync(client, args[3]),
        _ => await ForgetAsync(client),
    };
}
catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException or UriFormatException)
{
    // A file that cannot be read or written, a first argument that is not a public key in PEM, or a service URL that is
    // neither an https URL nor an http URL on a loopback address.
    Console.Error.WriteLine($"error: {e.Message}");
    return 2;
}

// Makes the activation request. It holds the license key, so the file must not be left where others can read it.
static async Task<int> RequestAsync(ActivationClient client, string licenseKey, string file) =>
    Save(await client.CreateActivationRequestAsync(licenseKey), file);

// Makes the refresh request of the kept activation.
static async Task<int> RefreshAsync(ActivationClient client, string file) => Save(await client.CreateRefreshRequestAsync(), file);

// Writes the request or the deactivation proof to the file that the user carries to the service.
static int Save(OfflineRequestResult result, string file)
{
    switch (result)
    {
        case OfflineRequestResult.Created created:
            File.WriteAllText(file, created.File);
            Console.WriteLine($"file: {file}");
            if (created.Replaced)
            {
                // The service would take an answer to the earlier request for a clone after this one.
                Console.WriteLine("replaced: discard the earlier request file");
            }

            return 0;
        case OfflineRequestResult.Failed failed:
            return Refused(failed.Error);
        default:
            return 1;
    }
}

// Imports the service's answer, and checks the kept license file for the feature, as the app does at each start.
static async Task<int> ImportAsync(ActivationClient client, string file)
{
    ActivationResult imported = await client.ImportResponseAsync(File.ReadAllText(file));
    if (imported is ActivationResult.Failed failed)
    {
        return Refused(failed.Error);
    }

    switch (client.Check(FeatureId, version: null))
    {
        case LicenseVerificationResult.Valid valid:
            Console.WriteLine($"activated: {FeatureId}");
            Console.WriteLine($"license: {valid.License.LicenseId}");
            Console.WriteLine($"sequence: {valid.License.Sequence}");
            Console.WriteLine($"expires: {valid.License.ExpiresAt:u}");
            return 0;
        case LicenseVerificationResult.Invalid invalid:
            return Refused(invalid.Error);
        default:
            return 1;
    }
}

// Deactivates online: the service frees the activation's place, and the client removes the kept license file.
static async Task<int> DeactivateAsync(ActivationClient client)
{
    if (await client.DeactivateAsync() is LicenseError error)
    {
        return Refused(error);
    }

    Console.WriteLine("deactivated");
    return 0;
}

// Makes the deactivation proof. The client removes the kept license file now, and refuses a new activation until the proof
// is forgotten.
static async Task<int> DeactivationProofAsync(ActivationClient client, string file) => Save(await client.CreateDeactivationProofAsync(), file);

// Forgets the deactivation proof, once the user has handed it in to the service.
static async Task<int> ForgetAsync(ActivationClient client)
{
    if (await client.ForgetDeactivationProofAsync() is LicenseError error)
    {
        return Refused(error);
    }

    Console.WriteLine("forgotten");
    return 0;
}

// The client or the check refused: print the error code and the reason.
static int Refused(LicenseError error)
{
    Console.WriteLine($"{error.WireName}: {error.Message}");
    return 1;
}
```

The app creates its `ActivationClient` without a service URL. So the client never contacts the service and refreshes nothing on its own. Only the command `deactivate` gives it one ([Deactivate a device](deactivate-a-device.md) uses it).

The client keeps these in the data folder of the second argument, among other files ([Files the client keeps](../reference/formats.md#files-the-client-keeps) lists them all):

- its installation key, which identifies this copy of the app
- its license file

Use a new data folder for this guide, `offline-data`. The client refuses to activate in a folder that keeps an activation, such as `client-data` of the tutorial.

## Make the request on the device

The command `request` calls `CreateActivationRequestAsync` with the license key, and writes the text of the request that it returns to a file. Make the request:

<!-- steps:run -->
```shell
dotnet run --project offline-app -- root.pub.pem offline-data request <offline-license-key> request.elmreq
```

<!-- steps:expect -->
```text
file: request.elmreq
```

The request file holds these, signed with the installation key:

- the license key
- the device's public key
- its machine fingerprints

It expires 7 days after it was made. Keep it where others cannot read it, since anyone with the file has the license key.

Until the device imports an answer, the app hands out the same request again. It makes a new one instead in these cases:

- The waiting request is 7 days old by the device's clock.
- Your app passes `renew: true` to `CreateActivationRequestAsync` or `CreateRefreshRequestAsync`. The guide's `offline-app` has no command for this.
- The request is for another license key.

It then also prints:

```text
replaced: discard the earlier request file
```

## Hand in the request

Carry `request.elmreq` to a computer that can reach the service, and send it there:

<!-- steps:run -->
```shell
elm offline process --url http://127.0.0.1:8080 --in request.elmreq --out response.elmresp
```

`elm` prints the activation, the license, and the sequence number of the license file, then writes the answer file:

```text
activation 01960000-0000-7000-8000-000000000601, license 01960000-0000-7000-8000-000000000302, seq 1: response.elmresp
```

### Who hands in the file

Choose who hands in the file:

- **The customer**, with `elm` and no credentials.
  - `elm offline process` then sends the file to the public entry of the service.
  - That entry needs no credentials, since the file proves as much as an online request.
  - `elm offline process` takes this path when `ELM_API_KEY` is not set and there is no saved `elm admin login` for this service.
- **The vendor's administrator**, on the customer's behalf.
  - With `ELM_API_KEY` set, as here, or with a saved `elm admin login` for this service, `elm offline process` sends the file to the administration API.
  - The administration API writes a row of the audit log for each file.
  - The admin UI's offline page does the same.

### After you hand it in

- **The answer file gets lost** before the device makes another request: hand in the same request again. The service gives the same answer to the same request.
- **The device has imported an answer:** delete its request file.
- **An older request is handed in after a newer one has been processed**, such as the activation request after the refresh below:
  - It names a sequence number the service has moved past.
  - The service takes it for a copy of the installation (`ELM_CLONE_DETECTED`).
  - Under the default `cloneStrategy` `deny`, the service stops the activation.

## Import the answer on the device

Carry `response.elmresp` back to the device.

The command `import` does two things:

1. It calls `ImportResponseAsync` with the file's text. This checks the license file as an online activation does, and keeps it.
2. It calls `Check` for the feature `pro`, as an app does at each start.

Import the answer:

<!-- steps:run -->
```shell
dotnet run --project offline-app -- root.pub.pem offline-data import response.elmresp
```

The app prints the feature, the license's ID, the license file's sequence number, and when the license file expires, 90 days from now in UTC:

```text
activated: pro
license: 01960000-0000-7000-8000-000000000302
sequence: 1
expires: 2026-04-15 09:30:00Z
```

The ID and the time differ on your machine. The feature and the sequence number are the same:

<!-- steps:expect -->
```text
activated: pro
sequence: 1
```

The device is now activated and works without a network until then, and for its grace period after.

## Refresh the license file

Refresh before the license file expires.

- The refresh is due when the file's expiry less its `RefreshWindow` has passed.
- The app can read both from the verified license, as `ExpiresAt` and `RefreshWindow`.
- A client without a service URL never refreshes on its own. So the app must ask the user to carry the files.

The command `refresh` calls `CreateRefreshRequestAsync`, which needs no license key. It writes the request to a file as `request` does.

Make the request, hand it in, and import its answer, as for the activation:

1. Make the refresh request on the device.

<!-- steps:run -->
```shell
dotnet run --project offline-app -- root.pub.pem offline-data refresh refresh.elmreq
```

<!-- steps:expect -->
```text
file: refresh.elmreq
```

2. Hand it in and import its answer, with these two commands:

<!-- steps:run -->
```shell
elm offline process --url http://127.0.0.1:8080 --in refresh.elmreq --out refresh.elmresp
dotnet run --project offline-app -- root.pub.pem offline-data import refresh.elmresp
```

The app prints the same four lines, with the next sequence number and a new expiry 90 days from now:

```text
activated: pro
license: 01960000-0000-7000-8000-000000000302
sequence: 2
expires: 2026-04-15 09:31:00Z
```

<!-- steps:expect -->
```text
activated: pro
sequence: 2
```

Delete `request.elmreq` and `refresh.elmreq` now that their answers are imported.

The service refuses a refresh request whose license is suspended, revoked, or expired, as it refuses an online refresh.

## When the service or the app refuses

Import the first answer again:

<!-- steps:run exit=1 -->
```shell
dotnet run --project offline-app -- root.pub.pem offline-data import response.elmresp
```

<!-- steps:expect -->
```text
ELM_REQUEST_MISMATCH: The answer is not for the request this installation waits for.
```

| Code | What happened | What to do |
| --- | --- | --- |
| `ELM_REQUEST_MISMATCH` | The answer is not the answer to the request the app waits for. | Import the answer to the latest request, or make a new request. |
| `ELM_REQUEST_EXPIRED` | `elm offline process` got this from the service. The request is older than its 7 days, or the device's clock is behind. | Make a new request. When the device's clock is behind, your own app's code passes `renew: true` to `CreateActivationRequestAsync` or `CreateRefreshRequestAsync` to make a new request at once. The guide's `offline-app` has no command for this. |
| `ELM_INVALID_STATE` | The data folder keeps an activation, so the app makes no activation request. | Refresh it instead, or deactivate it first. |
| `ELM_CLONE_DETECTED` | `elm offline process` got this from the service. The file names a sequence number the activation has moved past. | Follow [Activate again after a detected clone](#activate-again-after-a-detected-clone). |
| `ELM_MALFORMED` with `The request is issued in the future.` | `elm offline process` got this from the service. The time in the request, read from the device's clock, is more than 5 minutes after the service's clock. | Set the device's clock right. Then your own app's code passes `renew: true` to make a new request, as for `ELM_REQUEST_EXPIRED`. |
| `ELM_ACTIVATION_LIMIT` | The license has as many devices as its policy allows. | Deactivate another device, as in [Deactivate a device](deactivate-a-device.md). |

`elm offline process` prints the service's code on a line that starts with `error:`, and ends with exit code 1.

[Error codes](../reference/error-codes.md) lists every code.

### Activate again after a detected clone

A sequence number the activation has moved past comes from one of these:

- an old request handed in after a later one, as in [After you hand it in](#after-you-hand-it-in)
- a copy of the device's data folder on another machine

Under `cloneStrategy` `deny`, the service has stopped the activation. The device still keeps it, so its next activation request ends with `ELM_INVALID_STATE`. To activate the device again:

1. Have an administrator deactivate the activation, as in [Deactivate as the administrator](deactivate-a-device.md#deactivate-as-the-administrator).
2. On the device, drop the kept activation with the command `deactivate-proof`, as in [Deactivate a device without a network](deactivate-a-device.md#deactivate-a-device-without-a-network). It removes the kept license file.
3. Do not hand in that proof: the service no longer has the activation, and answers `ELM_ACTIVATION_NOT_FOUND`. Forget the proof at once with the command `forget`.
4. Make a new request, hand it in, and import its answer, as above.

When the cause is a copy of the data folder, also delete the copy on the other machine, so that it is not used again.

## See also

- [Offline activation by file exchange](../explanation/activation.md#offline-activation-by-file-exchange): the files and the rules that make the exchange safe to repeat.
- [`elm offline process`](../reference/elm-cli.md#elm-offline-process): every option.
- [.NET API](../reference/dotnet-api.md#activationclient): `ActivationClient` and what each method returns.
- [Token and file formats](../reference/formats.md#offline-request-elm-actreqjws): the request and answer files.
- [Deactivate a device](deactivate-a-device.md): with a deactivation proof, when the device has no network.
