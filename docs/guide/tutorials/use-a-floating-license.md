---
sidebar_position: 3
---

# Run a license server and lease a floating license in a .NET app

This tutorial is for anyone new to ElasticLM who can use a terminal and the `dotnet` command. In it you run `elm-server`, the license server that a customer runs on its own network, and lease a floating license from it in a .NET app.

A floating license limits how many copies of an app run at the same time rather than which machines run it. [Floating licenses](../explanation/floating-licenses.md) explains it.

In this tutorial you:

- Run `elm-server`.
- Give it a server license with two seats of a feature.
- Write a small .NET console app that leases a seat, returns it, and borrows a seat for an hour.

The tutorial stands alone: you do not need to have done another tutorial first.

The figure shows the programs you run and the requests between them:

```mermaid
sequenceDiagram
    participant E as elm (first terminal)
    participant S as elm-server
    participant A as app (LicenseClient)
    Note over S: elm-server --config server.json in the first terminal: it prints the thumbprint of its installation key and stops
    E->>E: elm license issue --kind server --bind-key with the thumbprint: server.elmlic
    Note over S: elm-server --config server.json in the second terminal, with server.elmlic
    Note over S: For one minute after the start, it refuses new leases, and the app waits
    A->>S: AcquireLeaseAsync
    Note over A,S: On the first request, the client also fetches the server license and checks it with root.pub.pem
    S-->>A: a lease
    A->>S: ReleaseLeaseAsync
    A->>S: BorrowLeaseAsync for one hour
    S-->>A: a borrow, saved in client-data
    E->>S: elm server status, through admin.sock
```

## Before you start

You need:

- The .NET 10 SDK. `dotnet --list-sdks` must list a version that starts with `10.`.
- The port 7070 free on your machine: the server listens on it. When the port is free:
  - On Windows, in PowerShell, `Get-NetTCPConnection -LocalPort 7070 -ErrorAction SilentlyContinue` prints nothing.
  - On Linux, `ss -ltn 'sport = :7070'` prints only its header line.
  - On macOS, `lsof -i :7070` prints nothing.
- The [GitHub CLI](https://cli.github.com/), `gh`, to check the files you download. Nothing else in this tutorial uses it.
  - If `gh` says that you are not signed in to GitHub, run `gh auth login` first.
- On Windows, Windows 10 version 1803 or Windows Server 2019, or later: `elm-server` needs it.

### Create the tutorial folder

1. Create an empty folder for this tutorial inside your home folder. On Windows, that is your user folder, such as `C:\Users\<you>\elm-tutorial`.
2. Give the folder a short path. Its full path may be at most:
   - 84 bytes in UTF-8 on Windows and Linux.
   - 80 bytes on macOS.

   A character outside ASCII takes 2 to 4 bytes.
3. Open a terminal in that folder. Type every command of this page there.
4. On Linux and macOS, the folder must not be writable by your group or by others. To make sure of that, type `chmod go-w .` in the folder.

Two of these rules have these reasons:

- The server keeps its private key in a folder inside the tutorial folder. It refuses that folder when another user could change a folder on its path, such as `/tmp` or a folder directly under the root of a drive ([Which folders the server accepts](../reference/server-configuration.md#which-folders-the-server-accepts)).
- The server keeps a socket file in `server-data` inside the folder, and the path of a socket file has a limit ([Data folder](../reference/server-configuration.md#data-folder)).

### Download the files

You download the `elm` tool, `elm-server`, and the `ElasticLM.Licensing` and `ElasticLM.Client` packages from a GitHub prerelease.

1. Open the [Releases page](https://github.com/YUKIKEDA/ElasticLM/releases) and take the newest release marked "Pre-release". The release that GitHub marks "Latest" is never a prerelease, so do not go by that mark.
2. From the release's Assets, save these files in the tutorial folder:
   - The archives `elm-<version>-<RID>` and `elm-server-<version>-<RID>` for your system.
     - `<RID>` is one of `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `linux-musl-x64`, `osx-arm64`, and `osx-x64`.
     - They are `.zip` files for Windows and `.tar.gz` files for the others.
     - Take the archives whose names do not end in `-symbols`: those hold only debug symbols.
   - `ElasticLM.Client.<version>.nupkg` and `ElasticLM.Licensing.<version>.nupkg`.
     - Your app uses `ElasticLM.Client`, which depends on `ElasticLM.Licensing`, so you need both.
     - You do not need the `.snupkg` files of the same names, which hold the packages' debug symbols.
   - `SHA256SUMS`, the list of the files' hashes.
3. Before you extract or use anything, check the archives and the packages in the tutorial folder as described in [Checking a download](https://github.com/YUKIKEDA/ElasticLM/blob/main/SECURITY.md#checking-a-download) in `SECURITY.md`. That section also says which Linux and macOS versions the programs need.
4. On macOS, then remove the quarantine attribute from the two archives, as that section says:

   ```shell
   xattr -d com.apple.quarantine elm-<version>-<RID>.tar.gz
   xattr -d com.apple.quarantine elm-server-<version>-<RID>.tar.gz
   ```

   Why this is needed:
   - A web browser puts that attribute on each file it downloads.
   - `tar` gives it to every file it extracts from such an archive.
   - Gatekeeper does not open a file that carries it and is not notarized.

   `gh release download` and `curl` do not put it. In that case, `xattr` prints a line that ends with this text, and there is nothing to remove:

   ```text
   No such xattr: com.apple.quarantine
   ```

### Put the files in place

1. Extract both archives into a folder named `tools`.
   - In PowerShell on Windows:

     ```powershell
     Expand-Archive elm-<version>-<RID>.zip -DestinationPath tools
     Expand-Archive elm-server-<version>-<RID>.zip -DestinationPath tools -Force
     ```

     Each archive holds the same `LICENSE` file, and `-Force` lets the second one overwrite it.
   - On Linux and macOS:

     ```shell
     mkdir -p tools
     tar -xzf elm-<version>-<RID>.tar.gz -C tools
     tar -xzf elm-server-<version>-<RID>.tar.gz -C tools
     ```

   `tools` then holds `elm` and `elm-server` (`elm.exe` and `elm-server.exe` on Windows):
   - `elm` is the command-line tool that creates keys and issues licenses.
   - `elm-server` is the license server.

<!-- steps:prebuilt name=elm -->
<!-- steps:prebuilt name=elm-server -->

2. Add the `tools` folder to your `PATH` in this terminal, so that the commands `elm` and `elm-server` run the programs in it.
   - In PowerShell on Windows, type `$env:PATH = "$PWD/tools;$env:PATH"`.
   - In Bash or zsh, type `export PATH="$PWD/tools:$PATH"`.
3. Move the two packages into a folder named `packages`.
   - In PowerShell:

     ```powershell
     New-Item -ItemType Directory packages | Out-Null
     Move-Item ElasticLM.*.nupkg packages
     ```

   - In Bash or zsh:

     ```shell
     mkdir -p packages
     mv ElasticLM.*.nupkg packages/
     ```

<!-- steps:prebuilt name=packages -->

4. Create a file named `nuget.config` in the tutorial folder with this content:

<!-- steps:file path=nuget.config -->
```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="packages" value="packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="packages">
      <package pattern="ElasticLM.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```

What the file does:

- It makes your app take the packages whose names start with `ElasticLM.` from `packages` only, and every other package from nuget.org.
- The path `packages` is relative to the folder of `nuget.config`.
- The ElasticLM packages you use come from the GitHub prerelease. A package of the same name on nuget.org would not be ElasticLM's, and the mapping makes sure such a package is never used.

## Create the keys

You need two keys:

- A root key, which your app and the server trust.
- A signing key, which signs licenses.

The root key certifies the signing key, so that what the signing key signs is accepted.

### Passphrases

`elm` keeps each private key in a file encrypted with a passphrase:

- When it creates a key, it asks for a new passphrase, at least 12 characters long, and asks you to repeat it.
- When a later command uses the key, it asks for that passphrase again.
- Nothing is shown while you type it.

Use the same passphrase for both keys in this tutorial.

If the environment variable `ELM_KEY_PASSPHRASE` is set, `elm` takes the passphrase from it and does not ask. The lines that ask for it in the outputs below then do not appear. To set it in this terminal:

- In PowerShell, type `$env:ELM_KEY_PASSPHRASE = '<passphrase>'`.
- In Bash or zsh, type `export ELM_KEY_PASSPHRASE='<passphrase>'`.

This is for scripts and terminals where nobody can type. In real use, do not keep a passphrase in a script. See [Passphrases](../reference/elm-cli.md#passphrases) in the `elm` reference.

### Create and certify the keys

In the outputs below, the key IDs, the server's installation key, the token ID, the fingerprints, and the times are fake. On your machine they are different every time.

Create the root key:

<!-- steps:run -->
```shell
elm key root create --out root.key.pem --public-out root.pub.pem
```

`elm` prints:

```text
Passphrase for the new key:
Repeat the passphrase:
key ID: FAKE-ROOT-KEY-ID-000000000000000000000000R1
private key (encrypted): root.key.pem
public key: root.pub.pem
```

Create the signing key:

<!-- steps:run -->
```shell
elm key signing create --out signing.key.pem --public-out signing.pub.pem
```

`elm` prints:

```text
Passphrase for the new key:
Repeat the passphrase:
key ID: FAKE-SIGNING-KEY-ID-000000000000000000000S1
private key (encrypted): signing.key.pem
public key: signing.pub.pem
```

Certify the signing key with the root key, for signing licenses:

<!-- steps:run -->
```shell
elm key certify --root root.key.pem --public signing.pub.pem --use license --out signing.cert
```

`elm` prints:

```text
Passphrase for 'root.key.pem':
certificate: signing.cert
signing key ID: FAKE-SIGNING-KEY-ID-000000000000000000000S1
root key ID: FAKE-ROOT-KEY-ID-000000000000000000000000R1
uses: license
valid: 2026-01-15 09:30:00Z to 2027-01-15 09:30:00Z
```

`signing.cert` is the key certificate. It is valid for one year: during that time the signing key may sign new licenses.

The dates do not limit how long the licenses it signed stay valid, so a license may expire much later. [Key certificates](../explanation/trust-chain.md#key-certificates) explains this under "Validity and the issue time".

## Set up the server

Create a file named `server.json` in the tutorial folder with this content. These are the server's settings:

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

- `product` is the product the server lends seats of, `acme-cad`.
- `listen` is where apps reach the server: port 7070, on your own machine only.
- `license` is the server license file, which you issue below.
- `dataDirectory` is the folder where the server keeps its own key and its records.
- `trust.rootKeys` lists the root public keys the server accepts a server license from.

The paths are relative to the folder you start the server in.

The server also listens on a socket file, `admin.sock` in `server-data`, for the `elm server` commands. A socket file is a file that programs on this machine connect through, instead of a port. It needs no setting.

[elm-server configuration](../reference/server-configuration.md) lists every setting.

### Get the server's installation key

A server license is bound to one server, through the server's installation key. That is a key pair that the server makes the first time it starts.

Start the server once to make the key and to see its thumbprint, the short name of the key:

<!-- steps:run capture=server-key stream=stderr exit=1 pattern="installation key ([A-Za-z0-9_-]{43})" -->
```shell
elm-server --config server.json
```

The server stops at once with exit code 1, because it has no server license yet, and prints this error. That is expected:

```text
error: The server license 'server.elmlic' does not exist. Ask the vendor for a server license bound to this server: installation key FAKE-SERVER-KEY-00000000000000000000000000K, fingerprints 00000000000000000000000000000001, 00000000000000000000000000000002. Or activate one with elm server activate, or elm server activate-request offline.
```

What the line holds:

- The value after `installation key` is the thumbprint: 43 characters, which may include `-` and `_`. The key itself stays in `server-data`.
- The values after `fingerprints` are the machine fingerprints of your machine. A license issued with `--fingerprint` would be bound to the machine as well. This tutorial does not use them.

In real use, the customer's administrator sends this thumbprint to the vendor, who issues the server license.

### If the server prints another error

The server may print one of these errors instead. It then also ends with exit code 1.

- **A folder that others can change, on Linux and macOS.** The server prints this line, followed by one more sentence:

  ```text
  error: The folder '…/server-data' is not safe for secrets: its parent folder '…' is writable by group or others.
  ```

  - **Cause:** the tutorial folder is writable by your group or by others.
  - **What to do:** type `chmod go-w .` in the tutorial folder, then the same `elm-server` command again. You do not need to delete `server-data` first.
  - **If the line names a folder above the tutorial folder instead**, such as `/tmp`, which every user can write:
    1. Move the tutorial folder into your home folder.
    2. Open a terminal there.
    3. Add its `tools` folder to your `PATH` again.
    4. Type the same `elm-server` command.
- **A folder that others can change, on Windows.** The line names the tutorial folder, or a folder above it, that others can change, and ends with:

  ```text
  (S-1-5-11) delete or replace what is in it. Correct the owner or the access of that folder, or use a folder elsewhere; removing this folder does not help.
  ```

  - **Cause:** the tutorial folder is in one of these places:
    - On a drive that lets Authenticated Users (S-1-5-11) change its folders.
    - In or under a folder directly under the root of a drive (such as `C:\elm`), which gives them that right too.
  - **What to do:**
    1. Move the tutorial folder into your user folder.
    2. Open a terminal there.
    3. Add its `tools` folder to your `PATH` again.
    4. Type the same `elm-server` command.
- **A path that is too long.** The server prints:

  ```text
  error: The path of the administration socket …
  ```

  - **Cause:** the path of the tutorial folder is too long.
  - **What to do:**
    1. Move the folder to a shorter path inside your home folder.
    2. Open a terminal there.
    3. Add its `tools` folder to your `PATH` again.
    4. Type the same `elm-server` command.

### Issue the server license

Issue the server license: two seats of the feature `pro`, bound to the server's key. Replace `<server-key>` with the thumbprint that the server printed, all 43 characters exactly:

<!-- steps:run -->
```shell
elm license issue --signing-key signing.key.pem --certificate signing.cert --product acme-cad --license-id floating-server --kind server --feature "pro;seats=2" --expires 2099-12-31T00:00:00Z --bind-key <server-key> --lease-minutes 1 --borrow-days 1 --trust root.pub.pem --out server.elmlic
```

`elm` prints:

```text
Passphrase for 'signing.key.pem':
license file: server.elmlic
license ID: floating-server
token ID: FAKEjti000000000000002
```

- `--kind server` makes a server license, which only an `elm-server` uses.
- `--feature "pro;seats=2"` grants the feature `pro` with two seats: at most two copies of the app can hold it at the same time.
- `--expires` sets when the license expires: 00:00 UTC on 31 December 2099. The key certificate's one year does not limit it, as explained above.
- `--bind-key` binds the license to the server's installation key, so it is valid on that server only.
- `--lease-minutes 1` makes each lease last one minute. The default is 10 minutes. This tutorial uses one minute so that you wait less, as the next section explains.
- `--borrow-days 1` lets an app borrow a seat for up to one day. Without it, borrowing is not allowed.
- `--trust root.pub.pem` makes `elm` verify the new license against the root public key and write the file only if it passes. So a command that ends without an error made a license that verifies.

## Start the server

1. Open a second terminal in the tutorial folder.
2. Add the `tools` folder to its `PATH` too, the same way as in the first terminal: each terminal has its own `PATH`.
3. Start the server there:

<!-- steps:background ready=https://127.0.0.1:7070/v1/server/license -->
```shell
elm-server --config server.json
```

The server keeps running and prints its log. Each entry is a line that starts with `info:` and names where the entry comes from. The message follows, indented.

The first entries come from the web host the server runs in:

- The address and the socket file it listens on.
- `Application started. Press Ctrl+C to shut down.`
- The hosting environment.
- A `Content root path`, which is the folder of the `elm-server` executable. It has nothing to do with the paths in `server.json`.

The line to look for is `server.started`, which says that the server started:

```text
info: elm-server[1]
      server.started: listening on port 7070 as https://127.0.0.1:7070/, key FAKE-SERVER-KEY-00000000000000000000000000K, license floating-server, in 68 ms; reclaim window until 2026-01-15T09:41:00.0000000+00:00
```

The time at the end is in UTC, as `+00:00` shows.

For the first lease duration after it starts, one minute with this license, the server refuses new leases. After a restart, apps that held leases before it need that time to reclaim their seats.

Leave the server running, and go back to the first terminal for the rest of the tutorial. While you create the app, most of that minute passes.

### If port 7070 is taken

The server then logs the failure with a long stack trace and ends with exit code 1. Its last line:

- Starts with:

  ```text
  error: elm-server cannot listen on https://127.0.0.1:7070/ and
  ```

- Names the socket file `admin.sock` in `server-data` by its full path.
- Ends with:

  ```text
  Failed to bind to address https://127.0.0.1:7070: address already in use.
  ```

Stop the program that uses the port, and start the server again.

## Create the app

Create a console app in the folder `app`, and add the `ElasticLM.Client` package to it from `packages`. `ElasticLM.Licensing` comes with it.

- `--prerelease` lets `dotnet add` take a prerelease version, the only kind in `packages`.
- `--source packages` makes it look for the version in `packages` only.

<!-- steps:run -->
```shell
dotnet new console -o app
dotnet add app package ElasticLM.Client --prerelease --source packages
```

`dotnet add` also keeps a copy of the packages in NuGet's global packages folder:

- `dotnet nuget locals global-packages --list` shows where it is, also when the environment variable `NUGET_PACKAGES` moves it.
- That folder holds the packages of every project on this machine. Once you have tried ElasticLM, delete only its folders `elasticlm.licensing` and `elasticlm.client` there.

Replace the content of `app/Program.cs` with this code:

<!-- sample: samples/FloatingLease/Program.cs -->
<!-- steps:file path=app/Program.cs -->
```csharp
using ElasticLM.Client;
using ElasticLM.Licensing;

// Leases the feature pro from the license server, returns the lease, and borrows the feature for one hour.
//
//   app <root-public-key.pem> <data-folder>
//
// A real app embeds the root public key instead of reading it from a file.
const string ProductId = "acme-cad";
const string FeatureId = "pro";
const int MaxAttempts = 3;

if (args.Length != 2)
{
    Console.Error.WriteLine("usage: app <root-public-key.pem> <data-folder>");
    return 2;
}

try
{
    var options = new LicenseClientOptions
    {
        ProductId = ProductId,
        ServerUrl = new Uri("https://127.0.0.1:7070/"),
        Trust = TrustStore.Create([File.ReadAllText(args[0])], revokedKeyIds: []),
        DataDirectory = args[1],
    };
    if (!LicenseClient.TryCreate(options, out LicenseClient? created, out LicenseError? error))
    {
        Console.Error.WriteLine($"error: {error!.WireName}: {error.Message}");
        return 2;
    }

    // Disposing the client returns the leases it still holds, but not a borrow.
    await using LicenseClient client = created!;

    switch (await WithRetryAsync(() => client.AcquireLeaseAsync(FeatureId)))
    {
        case LeaseResult.Acquired acquired:
            Console.WriteLine($"leased: {FeatureId}");

            // The app uses the feature here, while the client renews the lease in the background.
            if (await client.ReleaseLeaseAsync(acquired.Lease) is LicenseError releaseError)
            {
                return Refused(releaseError);
            }

            break;
        case LeaseResult.Failed failed:
            return Refused(failed.Error);
    }

    switch (await WithRetryAsync(() => client.BorrowLeaseAsync(FeatureId, TimeSpan.FromHours(1))))
    {
        case LeaseResult.Acquired:
            Console.WriteLine($"borrowed: {FeatureId} for 1 hour");
            return 0;
        case LeaseResult.Failed failed:
            return Refused(failed.Error);
        default:
            return 1;
    }
}
catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
{
    // A file that cannot be read, or a first argument that is not a public key in PEM.
    Console.Error.WriteLine($"error: {e.Message}");
    return 2;
}

// A server that has just started refuses new leases until its clients have had time to reclaim theirs, and says how long
// to wait. This waits that long and asks again, at most MaxAttempts times in all.
static async Task<LeaseResult> WithRetryAsync(Func<Task<LeaseResult>> request)
{
    for (int attempt = 1; ; attempt++)
    {
        LeaseResult result = await request();
        if (attempt == MaxAttempts || result is not LeaseResult.Failed { Error.Code: ErrorCode.ServerRecovering, RetryAfter: TimeSpan wait })
        {
            return result;
        }

        Console.WriteLine($"waiting {wait.TotalSeconds:0} s: the server is reclaiming leases after its start");
        await Task.Delay(wait);
    }
}

// The server refused the request: print its error code and reason.
static int Refused(LicenseError error)
{
    Console.WriteLine($"{error.WireName}: {error.Message}");
    return 1;
}
```

The app reads the root public key into a trust store, the set of root keys it trusts. It then creates a `LicenseClient` for the product `acme-cad` and the server at `https://127.0.0.1:7070/`.

The client keeps its files in the data folder of the second argument:

- Its own installation key, which identifies this copy of the app to the server.
- A record of the server's key after the first check.
- The leases it borrowed.

The app then makes three requests. Each goes through `WithRetryAsync`, which waits and asks again while the server is still in the minute after its start:

1. `AcquireLeaseAsync` leases one seat of `pro`.
   - On the first request, the client also fetches the server license and checks it against the root public key: the server proves that the vendor gave it the seats.
   - The connection is HTTPS with a self-signed certificate that the server makes from its installation key. The client accepts it because the server license names that key. [TLS](../explanation/floating-licenses.md#tls) explains this.
   - The client renews a lease in the background until it is returned.
2. `ReleaseLeaseAsync` returns the lease, so the seat is free again.
3. `BorrowLeaseAsync` borrows a seat for one hour.
   - A borrow is not renewed: it is valid until it expires, even with no network.
   - The client saves it in the data folder.

At the end:

- `await using` disposes the client, which returns any lease that is still held. A borrow stays.
- `LeaseResult` is either `Acquired` with the lease or `Failed` with the error. The app prints the error code and the reason when the server refuses.

This app reads the root public key from a file to keep the tutorial short. A real app embeds the text of `root.pub.pem` in its code, for example as a string constant.

## Run the app

Run the app with the root public key and the data folder `client-data`, which the client creates:

<!-- steps:run -->
```shell
dotnet run --project app -- root.pub.pem client-data
```

The first `dotnet run` builds the app, which takes some seconds with no output.

If the server started less than a minute ago, the app then prints a line such as `waiting 48 s: the server is reclaiming leases after its start`, and waits.

Then it prints:

<!-- steps:expect -->
```text
leased: pro
borrowed: pro for 1 hour
```

Meanwhile, the server terminal shows the requests:

- For each request, the web host adds two `info:` entries that name the endpoint the request reached, such as `Executing endpoint 'HTTP: POST /v1/leases'`.
- The server adds an entry for each lease it lends or takes back.

Among them are these lines, here with the other lines left out and with fake IDs:

```text
      lease.acquired: FAKE-LEASE-ID-00000001 pro x1 for key FAKE-APP-KEY-00000000000000000000000000000A
      lease.released: FAKE-LEASE-ID-00000001
      lease.acquired: FAKE-LEASE-ID-00000002 pro x1 for key FAKE-APP-KEY-00000000000000000000000000000A
```

The three lines say:

1. The server lent the lease.
2. The app returned it.
3. The server lent the borrow, which the log also calls `lease.acquired`.

The key at the end is the app's installation key. A request that the server refused while it was still reclaiming, which made the app wait, has no `lease.acquired` entry.

### If the app prints an error

If the app prints an error code instead, the code says what failed:

| Code | Likely cause in this tutorial | What to do |
| --- | --- | --- |
| `ELM_NETWORK_ERROR` | The server is not running, or it listens on another address. | Start the server in the second terminal as in [Start the server](#start-the-server), and check that `listen` in `server.json` is `https://127.0.0.1:7070`. |
| `ELM_NO_SEATS` | Both seats are borrowed, because you ran the app more than once within an hour. | Wait until the borrows expire, an hour after they were made, or start again as described in [Start again from the beginning](#start-again-from-the-beginning). |
| `ELM_SERVER_PIN_MISMATCH` | `server-data` was deleted after an earlier run, so the server has a new installation key, while `client-data` still holds the key of the old one. | Start again as described in [Start again from the beginning](#start-again-from-the-beginning). |
| `ELM_UNTRUSTED_KEY` | The first argument is a public key other than `root.pub.pem`, such as `signing.pub.pem`. | Pass `root.pub.pem`. |

The app may also print one of these lines:

- `usage: app <root-public-key.pem> <data-folder>`: the app did not get exactly two arguments.
- A line that starts with `error: A root key is not a P-256 public key in PEM.`: the first argument is not a public key file.
- An `error:` line about a file that cannot be found: the line names the path it tried.
- An `error:` line that says access is denied: this usually means the two arguments are in the wrong order.

[Error codes](../reference/error-codes.md) lists every code.

## Check the server

Ask the server what it holds:

<!-- steps:run -->
```shell
elm server status --data server-data
```

`elm` reads the server's administrator token from `server-data` and asks the server through the socket file `admin.sock` in the same folder. Among other lines, it prints:

<!-- steps:expect -->
```text
serving
leases: 1
  pro: 1 of 2 seats in use (2 with overage, 1 borrowed)
```

Before these lines, it prints the product, the server license's ID and token ID, its expiry, and the server's key.

What the lines say:

- `serving` says that the server is no longer reclaiming leases. Either the minute after the start is over, or the leases reclaimed before it ended already use every seat.
- The lease the app returned is gone. The one lease left is the borrow, which uses one of the two seats until it expires an hour later.
- The license allows no seats over its limit, so the limit with overage is also 2.

Each run of the app within that hour borrows one more seat. Borrowed seats count as used, so:

- A second run leaves both seats borrowed.
- A third run prints `ELM_NO_SEATS: No seats are free for the feature.` and ends with exit code 1.

### Stop the server

Press Ctrl+C in the second terminal. The server prints `Application is shutting down...` and `server.stopped: 1 leases were not returned`, and ends.

The one lease is the borrow. The server keeps its record of the borrows in `server-data`. So when it starts again, it still counts the borrow until the borrow expires.

### Start again from the beginning

1. Stop the server.
2. Delete the whole tutorial folder. That removes both the server's record of the borrows in `server-data` and the app's borrow files in `client-data`.
3. Start again from [Before you start](#before-you-start), including the downloads into `tools` and `packages`.

Do not delete only `server-data`:

- The server then makes a new installation key and needs a new server license.
- The app with the old `client-data` refuses the new server with `ELM_SERVER_PIN_MISMATCH`, because the client keeps the key of the server it checked first.

## What you made

You created a root key and a signing key, set up `elm-server` with a server license of two seats bound to its key, and wrote a .NET app that leased a seat, returned it, and borrowed a seat for an hour. In real use, the vendor issues the server license, and the customer's administrator runs the server on its network with the default lease duration of 10 minutes.

To learn more:

- [Floating licenses](../explanation/floating-licenses.md): leases, renewal, what happens when the server restarts, and borrowing.
- [elm-server configuration](../reference/server-configuration.md): every setting of the server, and its data folder.
- [.NET API](../reference/dotnet-api.md#licenseclient): `LicenseClient`, its options, and what each method returns.
- [Issue a license and verify it in a .NET app](verify-a-license-offline.md): a license that an app checks on its own, with no server.
