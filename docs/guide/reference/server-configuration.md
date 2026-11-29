---
sidebar_position: 2
---

# elm-server configuration

This page lists every setting of `elm-server`, the on-premises license server that hands out floating license seats on a customer's network. It is for the operator who installs and runs the server. For what the server does and how seats, leases, and borrowing work, read [Floating licenses](../explanation/floating-licenses.md) first.

On Windows, `elm-server` and the `elm server` commands need Windows 10 version 1803 or Windows Server 2019, or later. The server's local administration API listens on a Unix domain socket: a file through which programs on the same machine connect, with no network port (see [Ports](#ports)). Windows has Unix domain sockets too, from those versions on. This page calls the file the socket file.

## Command line and exit codes

```text
elm-server [--config <settings.json>] [--set-aside-broken-records]
```

| Argument | Meaning |
| --- | --- |
| `--config <path>` | The JSON configuration file. Without it, the settings come from environment variables only. See [How settings are given](#how-settings-are-given). |
| `--set-aside-broken-records` | Starts even when the newest borrow record does not verify. See the notes below. |
| `--help`, `-h` | Prints the usage and exits with 0. |

Any other argument, or `--config` without a path, is an error.

Notes on `--set-aside-broken-records`:

- The broken file is renamed `borrows-broken-<UTC time>.jsonl`.
- The server starts without the borrows in it. They are not counted, so their seats can be lent again before those borrows end.
- Without this argument, a broken borrow record stops the start with exit code 1.
- The borrow record is described in [Logs](logs.md).

| Exit code | Meaning |
| --- | --- |
| 0 | The server stopped normally (Ctrl+C, `SIGTERM`, or a service stop), or `--help` printed the usage. |
| 1 | The server cannot start. The reasons are listed below. |
| 2 | An unknown argument, `--config` without a path, or a setting error. The cases are listed below. |

Before it exits with 1 or 2, `elm-server` prints `error:` and the reason to standard error. As a Windows service, it also writes that line to the Application event log, as an error with event ID 50 ([Windows service](#windows-service)).

Exit code 1 means, for example:

- There is no server license yet. This is what happens at the first start. The server makes its installation key, and the message gives the key's [thumbprint](../explanation/devices-and-proofs.md#the-installation-key) and the machine fingerprints:

  ```text
  error: The server license '<path>' does not exist. Ask the vendor for a server license bound to this server: installation key <thumbprint>, fingerprints <fingerprints>. Or activate one with elm server activate, or elm server activate-request offline.
  ```

  What to do, one of:
  - Send the thumbprint and the fingerprints to the vendor, who issues the server license.
  - Activate the server license with the vendor's license key: online with [`elm server activate`](elm-cli.md#elm-server-activate), or offline with [`elm server activate-request`](elm-cli.md#elm-server-activate-request) and [`elm server import`](elm-cli.md#elm-server-import).

  [Floating licenses](../explanation/floating-licenses.md#running-elm-server) explains what the server needs from the vendor.
- A path setting is empty or only white space: `dataDirectory`, `license`, `tls.certificate`, `tls.key`, or an entry of `trust.rootKeys`. The message is one of:

  ```text
  error: <setting> must not be empty or only white space.
  error: trust.rootKeys must not hold an empty, white-space-only, or null entry.
  ```

- The path of the socket file, `admin.sock` in the data folder, is longer than the system allows. The message is:

  ```text
  error: The path of the administration socket '<path>' is <length> bytes in UTF-8, and this system allows <limit>. Use a data folder with a shorter path.
  ```

  The server checks this before it reads the root keys or creates the data folder, so such a start leaves nothing. See [Data folder](#data-folder).
- The system has no Unix domain sockets, as on a Windows older than the versions at the top of this page. The message is:

  ```text
  error: This system has no Unix domain sockets, which the server's administration API needs. On Windows, Windows 10 version 1803 or Windows Server 2019, or later, is required.
  ```

  The server checks this at the same point, after the length of the path.
- No root public keys are given.
- `trust.revokedKeyIds` holds an empty entry.
- The same root public key is given twice. The message is:

  ```text
  error: The trust settings are not valid: A root key is given more than once.
  ```

- A `trust.rootKeys` file is larger than 16 KiB, or the file of `tls.certificate` or of `tls.key` is larger than 64 KiB. The message is one of:

  ```text
  error: trust.rootKeys file '<path>' is larger than 16 KiB.
  error: The TLS certificate '<path>' is larger than 64 KiB.
  error: The TLS key '<path>' is larger than 64 KiB.
  ```

- Another `elm-server` runs on the same data folder. The message is:

  ```text
  error: Another elm-server is running on the data folder '<folder>': it holds the lock file '<path>'.
  ```

  - Stop that server, or give this one a `dataDirectory` of its own.
  - On Windows the same line appears while another program, such as a backup or an antivirus scan, has `server.lock` open. Start the server again, and exclude `server.lock` from that program ([Data folder](#data-folder) lists the files to exclude).
  - Where the file lock does not hold (see [Data folder](#data-folder)), a second server stops instead with:

    ```text
    error: Another elm-server is running on the data folder '<folder>': its administration socket '<path>' accepts connections.
    ```

- The lock file `server.lock` cannot be opened, for a reason other than another program holding it: a missing permission, a full disk, or a read-only file system, for example. The message is:

  ```text
  error: The lock file '<path>' cannot be opened: <reason>
  ```

  The reason names the cause. Check that the server's user may write in the data folder, and that `server.lock` is a file.
- What is at the path of `admin.sock` can be neither used nor removed, such as a folder of that name. The message is:

  ```text
  error: The administration socket '<path>' cannot be used: <reason>
  ```

  Remove what is at that path, and start the server again.
- A file that a setting names (a root key, the server license, a TLS certificate) cannot be read or is not valid.
- The TLS certificate has an Extended Key Usage, the list of purposes the certificate may be used for, that does not include server authentication (`1.3.6.1.5.5.7.3.1`; OpenSSL shows it as `TLS Web Server Authentication`, Windows as `Server Authentication`).
- A certificate after the server's in the TLS certificate file is not a CA certificate. The message names its place in the file and its subject:

  ```text
  error: The TLS certificate '<file>' cannot be used by a server: its certificate 2 (CN=…) is not a CA certificate.
  ```

- On Windows, the server did not send an intermediate CA certificate of the TLS certificate file, or could not check that it sends them. [When the check stops the start](#when-the-check-stops-the-start) gives the two messages and what to do.
- The server license does not verify. The message after `error:` begins with the error code of the check that failed. For example, a license bound to another installation key gives:

  ```text
  error: ELM_WRONG_INSTALLATION: The server license does not verify: The license is bound to another installation key. This server's installation key is <thumbprint>.
  ```

  [Error codes](error-codes.md) lists every code.
- The server license cannot be written while `service.url` is set.
- The borrow record is broken, or cannot be read or written.
- The usage log cannot be written.
- The administrator token cannot be written. The message is:

  ```text
  error: The administrator token in '<folder>' cannot be created or read.
  ```

  On Windows this also happens when another program keeps `admin.token` open for longer than 2 seconds while the server starts:

  1. Start the server again.
  2. If it happens again, exclude `admin.token` from the program that opens it, such as an antivirus scan.
- The server cannot listen on the `listen` address or on the socket file. The cause is one of these:
  - Another program uses the port.
  - The server has no permission to listen there.
  - This machine does not have the address.
  - The file system of the data folder cannot hold a socket file.

  The last line is:

  ```text
  error: elm-server cannot listen on <listen> and <socket path>: <reason>
  ```

  It gives the `listen` URL as the server reads it, ending in `/`, and the absolute path of `admin.sock`.

Exit code 2 means one of these:

- An unknown argument.
- `--config` without a path.
- The configuration file does not exist, cannot be read, is larger than 64 KiB, or is not valid.
- A value has the wrong form or is out of its range, such as a `listen` that is not an address, or a `rateLimit.perIp` above 10000.
- `product` is missing.
- `log.usage` is empty or names no file.
- [`admin.listen`](#admin), which is not a setting, has a value.

Of the path settings, only `log.usage` gives exit code 2 when it is empty. An empty `dataDirectory`, `license`, `tls.certificate`, or `tls.key`, and the errors of the trust settings, such as no root public keys or an empty entry of `trust.rootKeys` or `trust.revokedKeyIds`, give exit code 1 (above).

## How settings are given

- Settings come from a JSON configuration file, from environment variables, or from both. Pass the file with `--config`:

  ```text
  elm-server --config /etc/elm-server/settings.json
  ```

- Without `--config`, `elm-server` reads environment variables only.
- An environment variable overrides the same setting in the file. An environment variable that is set to an empty value counts as not set. The one exception is `ELM_TLS_PASSWORD`: an empty value is used as an empty password.
- The file is at most 64 KiB. A key that the file does not know (for example a misspelt one) is an error. Key names are case-sensitive.
- A relative path, in `--config` or in a setting (`license`, `dataDirectory`, `trust.rootKeys`, `tls.certificate`, `tls.key`), is relative to the working folder of the `elm-server` process: the folder it is started in.
  - It is not relative to the folder of the configuration file or of the executable.
  - The one exception is `log.usage`, whose relative path is under `dataDirectory`.
  - A Windows service does not start in a folder you choose, so give `--config` and these settings as absolute paths there ([Windows service](#windows-service)).
- A setting error stops `elm-server` before it starts: it prints `error:` and the reason. The exit codes are in [Command line and exit codes](#command-line-and-exit-codes).
- The server reads its settings only when it starts. [`elm server reload`](elm-cli.md#elm-server-reload) makes a running server read the server license file again, from the same `license` path, and nothing else. A change to any setting takes effect at the next start.
- A duration, such as `borrow.maxDuration`, has the form `d.hh:mm:ss`: days, a dot, then hours, minutes, and seconds. `7.00:00:00` is 7 days, and `0.12:00:00` is 12 hours. The days may be left out: `12:00:00` is also 12 hours.

### Environment variable names

The name of an environment variable is `ELM_` followed by the setting's path in upper case, with `.` replaced by `_`. For example, `rateLimit.perIp` is `ELM_RATELIMIT_PERIP` and `publicUrls` is `ELM_PUBLICURLS`. A list is one value with its entries separated by `;`, for example `ELM_ALLOW=10.0.0.0/8;192.168.1.0/24`.

Two environment variables do not follow this rule:

| Environment variable | Holds |
| --- | --- |
| `ELM_TRUST_ROOT_KEYS` | The vendor's root public keys as PEM text, not file paths. It is read only when `trust.rootKeys` (in the file, or as `ELM_TRUST_ROOTKEYS`) names no files. |
| `ELM_TLS_PASSWORD` | The password of a PKCS#12 file named by `tls.certificate`. It has no setting in the configuration file. An empty value is an empty password. |

**Two names for the root keys:** `ELM_TRUST_ROOTKEYS` holds file paths, as `trust.rootKeys` does. `ELM_TRUST_ROOT_KEYS`, with a `_` between `ROOT` and `KEYS`, holds the PEM text itself.

## Ports

| Setting | Default | For |
| --- | --- | --- |
| `listen` | `https://0.0.0.0:7070`: port 7070 on every IPv4 address | Clients: the lease protocol, over TLS. |

The local administration API, which the `elm server` commands use:

- It has no port and no setting.
- The server listens for it on the socket file `admin.sock` in its [data folder](#data-folder), on Windows, Linux, and macOS alike, with plain `http` over that socket.
- The connection never leaves the machine, so it is not encrypted. The data folder's permissions and the administrator token protect it (see [Security model](../explanation/security-model.md#for-the-customers-administrator)).
- Only a process on the server's machine that may open the data folder can connect.
- See [`elm-server` local administration API](administration-api.md#elm-server-local-administration-api).

## Top-level settings

| Setting | Environment variable | Type | Default | Range and notes |
| --- | --- | --- | --- | --- |
| `product` | `ELM_PRODUCT` | string | none (required) | The product ID of the server license. 1 to 64 characters of lowercase letters, digits, and `-`. It also names the default `dataDirectory`. |
| `listen` | `ELM_LISTEN` | URL | `https://0.0.0.0:7070` | Where the server listens for clients. An `https` URL without query or fragment. The host is an IP address, `localhost`, `0.0.0.0`, or `[::]`. |
| `publicUrls` | `ELM_PUBLICURLS` | list of URLs | built from `listen` | The URLs that clients use to reach the server. Each is an `https` URL without query or fragment. See the notes below. |
| `license` | `ELM_LICENSE` | file path | `server.elmlic` in the folder of the `elm-server` executable | The server license file. See the notes below. |
| `allow` | `ELM_ALLOW` | list of strings | none | Entries that allow lease requests. See [Access rules](#access-rules). |
| `deny` | `ELM_DENY` | list of strings | none | Entries that refuse lease requests. See [Access rules](#access-rules). |
| `dataDirectory` | `ELM_DATADIRECTORY` | folder path | `%ProgramData%\ElasticLM\<product>` on Windows, `/Library/Application Support/ElasticLM/<product>` on macOS, `/var/lib/elasticlm/<product>` on Linux | The server's data folder. Its path has a limit, and it belongs on a local file system. See [Data folder](#data-folder). |

Notes:

- `publicUrls`:
  - A client's proof names the URL that the client sent it to, and the server accepts only a proof that names one of these URLs.
  - When clients reach the server under a name other than the machine's host name, such as a DNS alias, put that URL here.
  - When left out: for a `listen` host of `0.0.0.0` or `[::]`, `https://<host name>:<port>/` and `https://localhost:<port>/`; otherwise the `listen` URL.
- `license`:
  - With `service.url` set, the server must be able to write this file and to create files in its folder, since it writes a temporary file beside it.
  - The folder of the executable, such as one under `Program Files` or `/usr/local/bin`, is often not writable. Set `license` to a file kept apart from the executable, such as `server.elmlic` in the data folder.
  - The commands that write the server license file, listed below, require its path in `--license` and do not read the server's settings. Give them the same path as `license`.
    - [`elm server activate`](elm-cli.md#elm-server-activate)
    - [`elm server refresh`](elm-cli.md#elm-server-refresh)
    - [`elm server import`](elm-cli.md#elm-server-import)
- `dataDirectory`: an app of the same product that keeps its installation key for the whole machine uses the same default folder on that machine. Give the server a folder of its own.

### Data folder

`elm-server` keeps these files in its data folder:

| File | Holds |
| --- | --- |
| `installation.key` | The server's installation key, made at the first start. The server license is bound to it, so a new key needs a new server license. On Windows it is protected with DPAPI. |
| `clock` | The clock state, signed with the installation key, with which the server notices a clock that was set back. |
| `activation.json` | The activation that `elm server activate` or `elm server import` got from `elm-service`, which renews the server license. It exists only after one of those commands. `activation.lock` beside it is a lock file. |
| `admin.token` | The administrator token that the `elm server` commands send to the administration API. See the notes below. |
| `admin.sock` | The socket file of the local administration API. See the notes below. |
| `server.lock` | The lock file, empty, that keeps a second `elm-server` off the same folder. See the notes below. |
| `borrows-<UTC time>.jsonl` | The borrow record. See [Logs](logs.md#borrow-record-elm-server). |
| `usage-<UTC time>.jsonl` | The usage log, unless `log.usage` names another folder. See [Logs](logs.md#usage-log). |

Notes on the files:

- `admin.token`:
  - The server makes a new token at every start and replaces the file, so the token of an earlier start is refused.
  - The file stays after the server stops.
  - Whoever can read it can administer the server.
- `admin.sock`:
  - It is there while the server runs. The server removes it when it stops.
  - A server that was killed leaves it, for the next start to remove.
  - It holds no secret.
- `server.lock`:
  - The server holds it open while it runs.
  - It stays after the server stops.
  - Do not delete it while the server runs.

Backups and other programs:

- Back up the folder without `admin.sock`, `server.lock`, and `admin.token`. The first two hold nothing, and the server makes a new token at every start.
- Exclude the same three files from an antivirus scan of the folder.
- On Windows, a program that reads `admin.sock` or `server.lock` while the server runs gets an error.

Who can read the data folder and `admin.token`:

- On Linux and macOS: only the server's user and root. The server creates the folder with mode `0700`, and `admin.token` with mode `0600`.
- On Windows: only the server's user, the Administrators group, and SYSTEM. The server creates the folder with an access list of those three, and protects `admin.token` with DPAPI for the machine, not for one user.
- Here the server's user is the user who started the server when it created the folder: that is the account the server gives access to.
- Only the same users can connect to `admin.sock`.
- The server does not use an existing folder that users other than these own, can read, or can change. It stops with a message that says what to fix.

Keep the data folder on a local file system. The file lock on `server.lock` keeps a second server off the folder. On Linux and macOS, the lock does not hold:

- where the file system has no file locks, as on some network file systems;
- when the environment variable `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` is `1` or `true` in the server's environment. Leave it unset.

Where the lock does not hold, two servers started on one folder at almost the same moment can both run. `elm server deactivate` can then take a running server for a stopped one.

The path of the data folder has a limit, in bytes in UTF-8:

| Limit | Windows and Linux | macOS |
| --- | --- | --- |
| Absolute path of `admin.sock` | at most 107 bytes | at most 103 bytes |
| Absolute path of the data folder itself | at most 96 bytes | at most 92 bytes |

- The default folder is within the limit on Windows and Linux for every product ID. On macOS it is within the limit only for a product ID of up to 53 characters.
- The name `admin.sock` and its separator take 11 of the bytes.
- A character outside ASCII takes 2 to 4 bytes.
- A relative `dataDirectory` is made absolute from the working folder first.
- With a longer path, the server does not start and exits with 1. The `elm server` commands stop with the same message and exit with 2.
- On macOS, a server with a product ID longer than 53 characters needs a `dataDirectory` with a shorter path. The `elm server` commands for it need `--data`, since `--product` names the default folder.

Moving the data folder:

- The installation key is in the data folder. A server started on a new, empty folder makes a new key, which the server license does not match.
- A data folder that is moved must still be one the server accepts at the new path ([Which folders the server accepts](#which-folders-the-server-accepts)).
- A copy of the folder takes the access of its new place, and is refused.
- `admin.sock`, `admin.token`, and `server.lock` need not be moved.

### Which folders the server accepts

- The server checks its data folder before it uses it, and so do the [server license commands](elm-cli.md#server-license-commands) of `elm`.
- An app that keeps its installation key in the machine scope checks its folder in the same way ([Where the key is stored](../explanation/devices-and-proofs.md#where-the-key-is-stored) says why).
- A folder that fails stops the server with exit code 1 and a line that starts with:

  ```text
  error: The folder '<folder>' is not safe for secrets
  ```

- In the rules below, "the server's user" is the user that runs the server or the command at the time of the check.

The rules:

- On Windows:
  - The folder is owned by the server's user, the Administrators group, or SYSTEM.
  - Its access list admits no one else, and is not inherited from its parent folder.
  - Every folder above it, up to the root of the drive, is owned by one of them or by TrustedInstaller, the owner of `C:\`.
  - No folder above it lets anyone else delete, rename, or change the access of what is in it. Letting others create folders in it is allowed, as `C:\` and `C:\ProgramData` do.
- On Linux and macOS:
  - The folder is owned by the server's user or by root, and gives no access to group or others (such as mode `0700`).
  - Every folder above it, up to `/`, is owned by the server's user or by root, and is not writable by group or others. The sticky bit of `/tmp` does not change this.
- On macOS, also:
  - No entry of the folder's extended access list (`chmod +a`) lets anyone else in.
  - No entry on a folder above it lets anyone else delete, rename, or change the access of what is in it. An entry that only what is created later inherits does not count there.
- On every OS:
  - When the path goes through a symbolic link or a junction, the folder it leads to, and every folder above that one, are checked in the same way. The server then uses the folder the link leads to.
  - The folder is on a local disk:
    - On Windows, a UNC path (`\\server\share\…`) and a network drive are refused, and so is a link that leads to one.
    - On Linux and macOS, .NET tells the kind of the file system. NFS, SMB and CIFS, FUSE file systems (sshfs among them), autofs, aufs, ecryptfs, and 9p (WSL 2's `/mnt/c`) are network ones and are refused.
    - A file system whose kind .NET does not know, such as erofs, bcachefs, or virtiofs, is refused too.
    - ext4, xfs, btrfs, zfs, APFS, and tmpfs pass.

Let the server create its data folder, or create it as the server's user. A folder that another account created passes only if it meets the rules above:

- On Linux and macOS, the server's user or root owns it, and its mode gives group and others nothing.
- On Windows, its access list may name only the server's user, the Administrators group, and SYSTEM.
- The server, and the `elm server` license commands, add the account that runs them to the access list of a folder they create.
- So a folder that one administrator's run created is refused for a server that runs as another account: the account that runs the server is not always the one that created the folder.

### Access rules

An `allow` or `deny` entry is one of:

| Entry | Matches |
| --- | --- |
| An IP address, such as `192.168.1.20` | That address. |
| A CIDR range, such as `10.0.0.0/8` | Every address in the range. |
| `host:<name>` | The host name that the client sends. Case-insensitive. |
| `user:<name>` | The OS user name that the client sends. Case-sensitive. |

- `allow` and `deny` hold at most 1,000 entries together. A `host:` or `user:` name is 1 to 255 characters.
- IP entries apply to every lease request.
- `host:` and `user:` entries apply only to new leases.
- A client sends its host name and OS user name only when the app turns this on (`SendClientInfo` in `LicenseClientOptions`; in C, `send_client_info`). It is off by default.
- The client states these names itself. The server cannot check them (see [Floating licenses](../explanation/floating-licenses.md#what-the-customers-administrator-can-and-cannot-do)).
- Within each kind (IP, host, user), a request is refused when a `deny` entry matches it, or when `allow` entries of that kind exist and none matches. A new lease without a host or user name matches no `host:` or `user:` entry.
- A request must pass every kind that applies to it. One kind that refuses it is enough to refuse it.
- A refused request gets `403` with `ELM_FORBIDDEN`.

The check for one kind:

```mermaid
flowchart TD
    Request["A lease request"] --> Deny{"Does a deny entry of this kind match?"}
    Deny -- Yes --> Refused["Refused: 403 with ELM_FORBIDDEN"]
    Deny -- No --> HasAllow{"Are there allow entries of this kind?"}
    HasAllow -- No --> Passes["Not refused by this kind"]
    HasAllow -- Yes --> AllowMatch{"Does an allow entry match?"}
    AllowMatch -- No --> Refused
    AllowMatch -- Yes --> Passes
```

## `rateLimit`

| Setting | Environment variable | Type | Default | Range and notes |
| --- | --- | --- | --- | --- |
| `rateLimit.perIp` | `ELM_RATELIMIT_PERIP` | whole number | `20` | Requests per second from one source (an IPv4 address, or an IPv6 /64). 1 to 10000. See the notes below. |

Notes on `rateLimit.perIp`:

- A request over the limit gets `429` with `ELM_RATE_LIMITED`.
- `elm-server` does not read `X-Forwarded-For`. Behind a reverse proxy or NAT, every client behind it shares one source.

## `trust`

| Setting | Environment variable | Type | Default | Range and notes |
| --- | --- | --- | --- | --- |
| `trust.rootKeys` | `ELM_TRUST_ROOTKEYS` | list of file paths | none (required) | PEM files of the vendor's root public keys, which the server license's key certificate is checked against. Each file is at most 16 KiB, which holds about 90 keys. Instead of files, `ELM_TRUST_ROOT_KEYS` (note the second `_`) can hold the PEM text. Without either, the server does not start. |
| `trust.revokedKeyIds` | `ELM_TRUST_REVOKEDKEYIDS` | list of strings | none | Key IDs (`kid`) that the server no longer trusts. |

## `tls`

| Setting | Environment variable | Type | Default | Range and notes |
| --- | --- | --- | --- | --- |
| `tls.certificate` | `ELM_TLS_CERTIFICATE` | file path | none: the server makes a self-signed certificate with its installation key at each start | The server's TLS certificate, at most 64 KiB. See the notes below. |
| `tls.key` | `ELM_TLS_KEY` | file path | none | The PEM private key of a PEM `tls.certificate`, at most 64 KiB. |

Notes on `tls.certificate`:

- With `tls.key` set, it is a PEM certificate.
- Without `tls.key`, it is a PKCS#12 file whose password is in `ELM_TLS_PASSWORD`. When that is not set, the file has no password.
- The certificate must carry its private key.
- If it has an Extended Key Usage, that must include server authentication (`1.3.6.1.5.5.7.3.1`).

### Intermediate CA certificates

If your CA signs the server's certificate with an intermediate CA, put the intermediate's certificate in the same file. The server sends it with its own.

Where each certificate goes:

- In a PEM file, the server's certificate comes first and the intermediates after it. The server pairs `tls.key` with the first certificate.
- In a PKCS#12 file, the first certificate with a private key is the server's. The certificates without a private key are the intermediates.
- The root CA is not needed: the apps' machines must trust it on their own.

What the certificates after the server's must be:

- Every one must be a CA certificate (basic constraints with CA). Otherwise the server does not start (exit code 1).
- An intermediate that does not lead from the server's certificate towards a root is left out without a message.

#### How the server builds the chain

- The server builds the chain from these certificates when it starts. It also uses the system's certificate stores and the addresses in the certificates (Authority Information Access).
- When the chain does not reach a root that the server's machine knows, the server tries to download the missing certificates.
- On a network where those addresses do not answer, this makes the start slower, also without intermediates in the file. On Linux it was about 15 seconds. On Windows and macOS it was not measured.
- On Linux, the server also asks the OCSP responder named in its certificate for a status to send with it (OCSP stapling).

#### The certificate store on Windows

- When the chain cannot be built from the certificate stores alone, .NET puts the intermediates into the certificate store of intermediate CAs and leaves them there. It uses the machine's store, or else the store of the server's user.
- Windows sends only intermediates from that store.
- If the chain still does not reach a root that the machine trusts, .NET puts the last certificate of the chain into the same store too. That is a root, from the file or from a download, that the machine does not trust.
- A certificate in that store does not make anything trusted, a root there included.
- If the server's user can write to neither store, Windows cannot send the intermediates, and the server does not start (see [When the check stops the start](#when-the-check-stops-the-start)).

#### The check at start on Windows

Windows decides which certificates go with the server's:

- It decides at the first TLS handshake of a process, and normally keeps to that until the process ends.
- When another program changes the certificate store at that moment, Windows can leave the intermediates out.
- Windows decides again, from the certificate stores as they are then, only in these cases:
  - after the server's certificate or an intermediate in the file has expired (the earliest `NotAfter`);
  - when .NET clears unused entries from its cache of TLS settings, which no known way makes happen for the server.
- Leave the intermediates in the Intermediate Certification Authorities store while the server runs.

So each time the server starts on Windows with an intermediate in the file, it checks what it sends:

1. Right after it starts to listen, it makes one TLS connection to its own `listen` address. When `listen` is `0.0.0.0` or `[::]`, it connects to the loopback address.
2. It reads which certificates it is sent, and closes the connection without a request.
3. If an intermediate that belongs to the server's chain is missing, the server stops with exit code 1.
4. If the connection fails, or brings no certificates within 10 seconds, the server stops with exit code 1 as well.

```mermaid
flowchart TD
    Start{"On Windows, with an intermediate in the file?"} -- No --> Serve["The server answers requests"]
    Start -- Yes --> Listen["The server starts to listen and answers no request yet"]
    Listen --> Connect["One TLS connection to its own listen address"]
    Connect --> Answer{"Certificates sent within 10 seconds?"}
    Answer -- "No: the connection failed or timed out" --> NoAnswer["Stop with exit code 1: the check did not get an answer"]
    Answer -- Yes --> Missing{"Is an intermediate of the server's chain missing?"}
    Missing -- Yes --> Left["Stop with exit code 1: Windows left the intermediate out"]
    Missing -- No --> Serve
```

While the check runs:

- It runs from the moment the server starts to listen until the check ends: usually a few tens of milliseconds, and at most 10 seconds.
- In that time, an app that connects can get the server's certificate without the intermediates.
- In that time, the server answers no request. It closes the connection, as if it were not listening yet. So a server that then stops has done nothing for that request.
- The server makes this check on Windows only, and only when it starts.

#### When the check stops the start

When an intermediate is missing, the server names it:

```text
error: Windows left the intermediate CA certificate <subject> (thumbprint <thumbprint>) of the TLS certificate '<file>' out of the first TLS handshake, and what that handshake sent stays for as long as this process runs. Start again; if this happens at every start, add the certificate to the machine's Intermediate Certification Authorities store.
```

- When several are missing, the message names each, joined with `and`, and ends with `add these certificates`.
- An intermediate also counts as sent when Windows sends another certificate of the same CA, with the same subject and key, that is valid at the server's current time, such as a renewed one that the store holds. Whether an app accepts the chain with it is the app's own check.

When the connection fails or brings no certificates within 10 seconds, the message is:

```text
error: The check that Windows sends the intermediate CA certificates of the TLS certificate '<file>' did not get an answer: the TLS handshake with <address> <what happened>.
```

`<what happened>` is one of:

- `failed`
- `failed (socket error <name>)`
- `did not finish within 10 seconds`

What to do:

1. Start the server again.
2. If the start stops again, find the cause in this table.

| Message | Cause | What to do |
| --- | --- | --- |
| `Windows left … out of the first TLS handshake` | The server's user can write to neither store, so Windows never has the intermediate. This is the most likely cause when every start ends this way. | An administrator adds the intermediate CA's certificate to the Intermediate Certification Authorities store of the computer (the Local Computer store, not the user's). |
| `… did not get an answer …` | TLS versions are turned off for clients in the Windows settings, so the server's own connection offers none that the server accepts. | When every start ends this way, look for what can stop a TLS connection to the server's own address on that machine. This setting is one possible cause. |
| `… did not get an answer …` | A program intercepts TLS connections on the loopback address, such as some security software. | When every start ends this way, look for such a program on that machine. It is another possible cause. |
| `… did not get an answer …` | Another program adds and removes many certificates in the Windows certificate stores. See the note below the table. | Start the server again when that program has finished. |

Note on the last row: in the tests, with about 300 certificates added and removed over and over in the user's Intermediate Certification Authorities store, a TLS handshake on the loopback address took tens of seconds or was closed.

## `borrow`

| Setting | Environment variable | Type | Default | Range and notes |
| --- | --- | --- | --- | --- |
| `borrow.maxDuration` | `ELM_BORROW_MAXDURATION` | duration | the limit in the license | The longest borrow this server grants, as `d.hh:mm:ss` (days, then hours, minutes, and seconds): `7.00:00:00` is 7 days. From 1 second to 100 years. |
| `borrow.reserve` | `ELM_BORROW_RESERVE` | whole number | `0` | Seats of each feature that are kept from borrowing. 0 to 1000000. |

## `log`

| Setting | Environment variable | Type | Default | Range and notes |
| --- | --- | --- | --- | --- |
| `log.usage` | `ELM_LOG_USAGE` | file path | `usage.jsonl` | The usage log. It must name a file. See the notes below. |

Notes on `log.usage`:

- Its folder and its name without the extension name its files: `usage-<UTC time>.jsonl` for the default. The form of the time is in [Logs](logs.md#usage-log).
- A new file starts at each start of the server and each UTC day.
- A relative path is under `dataDirectory`.

## `admin`

`elm-server` has no `admin` settings: the local administration API listens on the socket file (see [Ports](#ports)).

- A configuration file that gives `admin.listen` a value other than `null`, or an `ELM_ADMIN_LISTEN` that is not empty, stops the start with exit code 2 and this message:

  ```text
  error: admin.listen is no longer a setting: the administration API listens on the socket file admin.sock in the data folder. Remove admin.listen (ELM_ADMIN_LISTEN).
  ```

- Any other key under `admin` is an unknown key.

## `service`

| Setting | Environment variable | Type | Default | Range and notes |
| --- | --- | --- | --- | --- |
| `service.url` | `ELM_SERVICE_URL` | URL | none: the server license is not refreshed on its own | The `elm-service` that refreshes the server license. An `https` URL, or `http` on a loopback address. When set, the server checks at start that it can create a file beside the `license` file. |

## Windows service

`elm-server` can run as a Windows service. When the service control manager starts it, it reports its start and stop there; otherwise it behaves as when it is started in a terminal.

```mermaid
sequenceDiagram
    participant SCM as Service control manager
    participant Server as elm-server
    participant Log as Application event log
    SCM->>Server: Start
    Server-->>SCM: The service is running
    Server->>Server: Listen, then, with an intermediate in the TLS certificate file, check that it is sent
    alt The server cannot listen, or the check stops the start
        Server->>Log: The reason, as event ID 50
        Note over SCM: The service shows as running, then ended
    else The server runs
        SCM->>Server: Stop
        Server->>Server: Stop listening, write server.stopped to the usage log and the borrow record, and sign them
        Server-->>SCM: The service has stopped, at 30 seconds at the latest
    end
```

- Start:
  - The server reports that the service is running before it listens.
  - A start can then fail, because the server cannot listen or its check that Windows sends the intermediate CA certificates stops the start. Such a start shows the service as running and then ended.
  - A start that fails earlier, such as one without a server license, stops before the server reports that the service is running.
  - In both cases the reason is in the event log as event ID 50 ([Logs](logs.md#elm-server-as-a-windows-service)).
- Stop:
  - A service stop is a normal stop with exit code 0.
  - The server stops listening, writes `server.stopped` to the usage log and the borrow record, and signs them. Then it reports that the service has stopped.
  - If this takes more than 30 seconds, the server reports the stop at 30 seconds and goes on closing. The process may end at any point after that.
  - When Windows shuts down, it may end a service that has not stopped within the time in the registry value `WaitToKillServiceTimeout` under `HKLM\SYSTEM\CurrentControlSet\Control`.
  - A server ended that way may not have written `server.stopped`. Then its next start waits for the leases of the run before, as after a crash ([Floating licenses](../explanation/floating-licenses.md)).
- Account:
  - Run the service as LocalSystem, the account a service gets when none is given, or as a normal user account.
  - A server that runs as a virtual service account (`NT SERVICE\<name>`) or as LocalService puts that account in the access list of its data folder. Nobody can sign in as it to run the [server license commands](elm-cli.md#server-license-commands) of `elm`. See [Windows accounts](elm-cli.md#windows-accounts).
- First start as LocalSystem:
  1. Start the service, and let it create its data folder. Without a server license, it creates the folder and the installation key and stops with exit code 1.
  2. Read the line with the key's thumbprint and the machine fingerprints in the event log.
  3. Get the server license, for example with `elm server activate` from a terminal opened with "Run as administrator".
  4. Start the service again.

  Notes on the folder:
  - The access list of the folder that the service creates names only the Administrators group and SYSTEM. So an administrator can run the server license commands on it from a terminal opened with "Run as administrator".
  - A folder that an administrator's run created first, such as an `elm server` command or `elm-server` started in a terminal, names that administrator instead. The server refuses it ([Which folders the server accepts](#which-folders-the-server-accepts)).
- As a normal user account:
  - The account needs the right to log on as a service.
  - An administrator registers the event source `elm-server` first, since the account cannot.
  - The data folder that the service creates names that account in its access list. So run the server license commands as that account, not from an administrator's terminal.
  - This setup is not tested in CI, which runs the service as LocalSystem only.
- Paths: give `--config` and every path in the settings as absolute paths.
- Logs: the operational log and the start errors go to the Application event log, with the source `elm-server` ([Logs](logs.md#elm-server-as-a-windows-service)).

## Example

```json
{
  "product": "acme-cad",
  "listen": "https://0.0.0.0:7070",
  "publicUrls": ["https://licenses.example.com:7070/"],
  "license": "/etc/elm-server/server.elmlic",
  "trust": {
    "rootKeys": ["/etc/elm-server/acme-root.pem"]
  },
  "allow": ["10.0.0.0/8"],
  "rateLimit": {
    "perIp": 50
  },
  "borrow": {
    "maxDuration": "7.00:00:00",
    "reserve": 2
  }
}
```
