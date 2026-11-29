---
sidebar_position: 10
---

# C API

This page lists every function, type, and constant of `libelasticlm`, the C library of ElasticLM, for developers of C and C++ apps. The library offers the same license verification, activation, and leases as the .NET packages behind a C ABI; read the [Overview](../explanation/overview.md) first for what each of them does.

Each function's prototype is on this page. The comments in `elasticlm.h` are the full reference for every argument.

Where to find the header:

- The copy of `elasticlm.h` in the archive (see [Getting and linking the library](#getting-and-linking-the-library)) is the one that matches your library.
- The header of the `main` branch is at <https://github.com/YUKIKEDA/ElasticLM/blob/main/include/elasticlm.h>.

To build a first program with the library, step by step, follow [Issue a license and verify it in a C app](../tutorials/verify-a-license-in-c.md).

## Getting and linking the library

A release publishes one archive per platform on the [GitHub Releases page](https://github.com/YUKIKEDA/ElasticLM/releases):

- Windows: `libelasticlm-<version>-<RID>.zip`
- Linux and macOS: `libelasticlm-<version>-<RID>.tar.gz`

`<RID>` is one of `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `linux-musl-x64`, `osx-arm64`, and `osx-x64`.

About the archives:

- The files are at the top of each archive, not inside a folder. The table below lists them.
- The archive whose name ends in `-symbols` holds only the debug symbols.
- [SECURITY.md](https://github.com/YUKIKEDA/ElasticLM/blob/main/SECURITY.md) says how to check a downloaded archive.

The library:

- is a NativeAOT library and cannot be unloaded: do not call `FreeLibrary` or `dlclose` on it.
- carries the .NET runtime inside. Besides the library itself, an app needs only what the table below lists at run time.

An app can link against the library at build time, as the table below shows, or load it at run time. To load it at run time:

- `ELM_FUNCTION` declares each function and also a pointer type to it, named after the function with `_fn` (`elm_verifier_create_fn`).
- The `_fn` types are for programs that load the library with `LoadLibrary` and `GetProcAddress`, or `dlopen` and `dlsym`, and call each function through its `_fn` type.
- `LoadLibrary` with a full path loads that file. With a bare name, Windows looks for it in its DLL search order.

The table uses these terms:

- Import library (Windows): a small file, here `elasticlm.lib`, that the linker reads to resolve the app's calls into a DLL. It holds no code; the code is in `elasticlm.dll`.
- Run-time search path (rpath): a list of folders that the linker writes into the app. At run time, the system's loader looks for shared libraries there. `$ORIGIN` (Linux) and `@executable_path` (macOS) stand for the folder of the app's executable.
- SONAME (Linux): a name that a shared library can carry. When the library has one, the linker records it in the app instead of the file name it was given.
- Install name (macOS): the name that a library carries. The linker records it in the app, and the loader looks for the library by it. `@rpath/` at its start makes the loader look in each folder of the app's run-time search path.
- Authenticode signature, Developer ID signature: the code signature that a publisher puts on a file, on Windows and on Apple's platforms. It shows who published the file.
- Ad-hoc signature: a macOS code signature without a certificate. It shows no publisher.

| | Windows | Linux | macOS |
| --- | --- | --- | --- |
| Files in the archive | `elasticlm.dll`, the import library `elasticlm.lib`, `elasticlm.h`, `LICENSE` | `libelasticlm.so`, `elasticlm.h`, `LICENSE` | `libelasticlm.dylib`, `elasticlm.h`, `LICENSE` |
| Linking at build time | Link against `elasticlm.lib` (see the note below the table). | `-L <folder> -lelasticlm` | `-L <folder> -lelasticlm` |
| Architecture of the app | The archive's: x64 for `win-x64`, ARM64 for `win-arm64`. See [Architecture of the app](#architecture-of-the-app). | The archive's. See [Architecture of the app](#architecture-of-the-app). | `-arch x86_64` for `osx-x64`, `-arch arm64` for `osx-arm64`. |
| Name of the library recorded in the app | `elasticlm.dll`, from the import library. | The name given to the linker: `libelasticlm.so` for `-lelasticlm`. See [Name of the library on Linux](#name-of-the-library-on-linux). | The install name, `@rpath/libelasticlm.dylib`. |
| Where the app finds the library at run time | Windows' DLL search order, which starts with the app's own folder. | `LD_LIBRARY_PATH`, then the run-time search path, then the system's library folders. See [Run-time search path](#run-time-search-path). | The run-time search path. See [Run-time search path](#run-time-search-path). |
| Writing `$ORIGIN` | — | See [Run-time search path](#run-time-search-path). | — |
| Needs at run time | Only DLLs that are part of Windows. | glibc 2.28 or later, or musl, and OpenSSL. See [Run-time needs on Linux](#run-time-needs-on-linux). | macOS 12.0 or later, and only libraries and frameworks that are part of macOS. |
| Code signature | No Authenticode signature. | — | No Developer ID signature, and not notarized. See [Code signature on macOS](#code-signature-on-macos). |

On Windows `ELM_API` is `__declspec(dllimport)`, so a call to a function of the header needs the import library at link time.

### Architecture of the app

The app is built for the archive's architecture.

- Windows with MSVC:
  - For `win-x64`, use the x64 Native Tools Command Prompt of Visual Studio.
  - For `win-arm64`, use the ARM64 Native Tools Command Prompt on an ARM64 machine.
  - The default Developer Command Prompt builds for x86. The linker then warns LNK4272 and the link fails:

    ```text
    library machine type 'x64' conflicts with target machine type 'x86'
    ```

- Linux:
  - `linux-musl-x64` is linked on a musl system, such as Alpine.
  - `linux-arm64` needs an arm64 toolchain or a cross toolchain.
- macOS: `-arch x86_64` for `osx-x64`, `-arch arm64` for `osx-arm64`.

### Name of the library on Linux

The library has no `SONAME`, so the app records the name given to the linker:

- For `-lelasticlm`, it records `libelasticlm.so`.
- For a path to the file, it records the path, and the app then looks for that path at run time.

Link with `-lelasticlm`, not with a path.

### Run-time search path

- Windows has no run-time search path.
- Linux: `-Wl,-rpath,'$ORIGIN'` adds the app's own folder to the run-time search path. `$ORIGIN` is written:
  - in a shell: `'$ORIGIN'`
  - in a Makefile: `$$ORIGIN`
  - in PowerShell: the whole option in single quotes, `'-Wl,-rpath,$ORIGIN'`
- macOS: `-Wl,-rpath,@executable_path` adds the app's own folder. In PowerShell, put the whole option in single quotes, `'-Wl,-rpath,@executable_path'`. Unquoted, PowerShell reads the commas as a list and the line does not parse.

### Run-time needs on Linux

- `linux-x64` and `linux-arm64`: glibc 2.28 or later (RHEL 8, Debian 10, Ubuntu 20.04, and later).
- `linux-musl-x64`: musl, as on Alpine.
- The cryptography, license verification included, and HTTPS use the system's OpenSSL (`libssl`). The library loads it when it first needs it, so OpenSSL must be installed.
- HTTPS also needs the system's CA certificates.
- ICU is not needed.

### Code signature on macOS

- The library has no Developer ID signature and is not notarized.
- The `osx-arm64` library carries only the ad-hoc signature that the linker adds.
- The quarantine attribute:
  - A web browser puts it on a file it downloads.
  - `tar` gives it to every file it extracts from such an archive.
  - `gh release download` and `curl` do not put it.
- Gatekeeper refuses a copy that carries the attribute until the attribute is removed, as [SECURITY.md](https://github.com/YUKIKEDA/ElasticLM/blob/main/SECURITY.md) says.

## Rules for every function

These rules are stated at the top of `elasticlm.h` and hold for every function unless the function's own comment names an exception.

### Strings

- Strings are UTF-8 and end with NUL, in both directions.
- A string you pass must be valid UTF-8. A PEM may be at most 16 KiB and any other string at most 1 KiB before its NUL. A longer string, or one that is not valid UTF-8, is `ELM_INVALID_ARGUMENT`.
- License meta keys and values may hold NUL, so `elm_license_meta_at` and `elm_license_meta_get` also give their lengths in bytes.

### Byte buffers

Two inputs are not strings: the license file of `elm_verifier_verify` and the service's answer of `elm_activation_import_response`.

- Each is passed as a pointer and a length in bytes (`const uint8_t*` and `size_t`).
- Each needs no NUL and is read only during the call.
- The 16 KiB and 1 KiB limits of strings do not apply to them. Their limits are:

| Function | Buffer | Limit | Over the limit |
| --- | --- | --- | --- |
| `elm_verifier_verify` | `file`, `len` | 65,536 bytes | `ELM_MALFORMED` |
| `elm_activation_import_response` | `response`, `len` | 262,144 bytes | `ELM_MALFORMED` |

- The bytes of `response` must be valid UTF-8, otherwise `ELM_INVALID_ARGUMENT`.
- A `NULL` pointer is `ELM_INVALID_ARGUMENT`.
- A `len` larger than the buffer is undefined behavior.

### Errors

- The functions whose Returns column in the tables below says "Error number" return an `int32_t` error number. `0` (`ELM_OK`) is success; every other number is one of the [error codes](error-codes.md).
- Each of them empties this thread's error message when it starts and writes it when it fails. `elm_last_error_message` returns that message: empty after a success, and valid until the next such call on the same thread.
- On every failure they set their outputs to `NULL` and `0`. An `elm_feature` with a right `struct_size` gets its other members set to `NULL` and `0`. Two outputs are exceptions:
  - `retry_after_seconds`, described below.
  - `*needed` of `elm_activation_id`, which gets the size when the buffer is too small.
- A `NULL` output argument is `ELM_INVALID_ARGUMENT`, with two exceptions:
  - `retry_after_seconds`, described below.
  - The buffer of `elm_activation_id`, which may be `NULL` when its size is `0`.
- `retry_after_seconds`:
  - It is an output of `elm_activation_activate`, `elm_activation_start_trial`, `elm_activation_refresh`, `elm_client_acquire_lease`, and `elm_client_borrow_lease` only.
  - It may be `NULL`.
  - It gets `0`, or, when the server refused with a time to wait (such as `ELM_SERVER_RECOVERING` or `ELM_RATE_LIMITED`), that time in seconds, rounded up. Unlike the other outputs, it gets that time on a failure.
  - The library does not wait by itself.
- Only the functions whose Returns column says Error number report a failure. The functions that return another value never fail: with a `NULL` handle they return `NULL`, `0`, or `-1`, as the tables below say, and they do not change the error message.
- No .NET exception leaves the library. An internal failure is `ELM_INTERNAL_ERROR` (`99`).

### Structs

- Every struct you pass starts with `struct_size`. Set it to `sizeof` the struct; any other value is `ELM_INVALID_ARGUMENT`.
- Boolean members are `int32_t` and must be `0` or `1`.
- A zero-filled struct gives the defaults.

### Ownership and freeing

- You free what the library returns by calling its matching `_free` or `_destroy` function, never `free`.
  - The [Handle types](#handle-types) table names the function for each handle.
  - These functions ignore `NULL`.
  - `elm_activation_destroy` and `elm_client_destroy` also free the handle after they stop its work.
- Freeing a handle twice, or using it after it is freed, is undefined behavior. A handle of another type is refused where the library can tell.
- A string that a license returns is valid until `elm_license_free`. The ID and feature of a lease are valid until `elm_lease_free`.
- The text of an offline file is freed with `elm_string_free`, which clears it first: an activation request holds the license key.

### Threads and callbacks

- Handles may be used from several threads at once. A license may be read from several threads, but not freed while another thread reads it.
- The online calls of an activation, and acquiring, borrowing, releasing, and listing borrows on a client, wait until they end and cannot be cancelled. The header gives the longest wait of each.
- The callbacks an operation causes have returned before its function returns, and none starts after the handle's `_destroy` returns.
- Inside a callback, these functions, called on the same handle, return `ELM_INVALID_STATE`, and the handle's `_destroy` does nothing:
  - every function of an activation that returns an error number, except `elm_activation_check` and `elm_activation_id`
  - `elm_client_acquire_lease`, `elm_client_borrow_lease`, `elm_client_release_lease`, and `elm_client_get_borrowed_leases`
- [Callbacks](#callbacks) lists what each callback may call.
- Calling `elm_activation_destroy` or `elm_client_destroy` while another thread is inside a function of the same handle is undefined behavior.

### ABI version

`ELM_ABI_VERSION` is `1`. A new version may add functions and add members at the end of structs.

## Functions

Each table lists the functions in the order of the header, and the block under it gives their prototypes as the header declares them. "Error number" means the function returns `int32_t` under the rules in [Errors](#errors).

### Installation and verification

| Function | Returns | What it does |
| --- | --- | --- |
| `elm_installation_open` | Error number | Opens this installation's key for a product, or creates it when `create` is `1` and there is none, and reads the machine fingerprints. See the notes below. |
| `elm_verifier_create` | Error number | Makes a verifier from the vendor's root keys, the revoked key IDs, and a clock guard. The installation may be freed right after the call. |
| `elm_verifier_verify` | Error number | Verifies a license file against an `elm_requirement` and gives a new `elm_license`. A file larger than 65,536 bytes is `ELM_MALFORMED`. The library keeps nothing of the file. |
| `elm_installation_thumbprint` | `const char*`; `NULL` for `NULL` | The [thumbprint](../explanation/devices-and-proofs.md#the-installation-key) of the installation key. |

```c
int32_t elm_installation_open(const elm_installation_options* options, elm_installation** out);
int32_t elm_verifier_create(const elm_verifier_options* options, elm_verifier** out);
int32_t elm_verifier_verify(elm_verifier* verifier, const uint8_t* file, size_t len, const elm_requirement* requirement, elm_license** out);
const char* elm_installation_thumbprint(const elm_installation* installation);
```

Notes on `elm_installation_open`:

- With `create` `0`, as in a zero-filled `elm_installation_options`, a missing key is `ELM_INSTALLATION_KEY_UNREADABLE`.
- In the machine scope, a folder that another user could read or replace is `ELM_INSTALLATION_KEY_UNREADABLE` too (see [where the key is stored](../explanation/devices-and-proofs.md#where-the-key-is-stored)).
- When no OS ID can be read, the fingerprint list is empty, and licenses with fingerprints fail with `ELM_FINGERPRINT_UNAVAILABLE`.

### License readers

| Function | Returns | What it does |
| --- | --- | --- |
| `elm_license_expires_at` | Error number | Gives the expiry in UNIX seconds, with `*has_value` `0` when the license does not expire. |
| `elm_license_feature` | Error number | Writes the feature at an index (`0` to count - 1) into an `elm_feature`. |
| `elm_license_meta_at` | Error number | Gives the meta pair at an index, in the license's order, with the lengths of the key and value. |
| `elm_license_meta_get` | Error number | Gives the value of a meta key and its length, or `*value` `NULL` (still `ELM_OK`) when the key is not there. |
| `elm_license_id` | `const char*`; `NULL` for `NULL` | The license ID. |
| `elm_license_product` | `const char*`; `NULL` for `NULL` | The product ID. |
| `elm_license_kind` | `int32_t`: an `ELM_KIND_*` value; `-1` for `NULL` | The license kind. |
| `elm_license_issued_at` | `int64_t`: UNIX seconds; `0` for `NULL` | When the license was issued. |
| `elm_license_grace_period_seconds` | `int64_t`; `0` for `NULL` | The grace period in seconds. |
| `elm_license_in_grace_period` | `int32_t`: `1` or `0`; `-1` for `NULL` | Whether the license is past its expiry but inside its grace period. |
| `elm_license_feature_count` | `size_t`; `0` for `NULL` | The number of features. |
| `elm_license_meta_count` | `size_t`; `0` for `NULL` | The number of meta pairs. |

```c
int32_t elm_license_expires_at(const elm_license* license, int32_t* has_value, int64_t* value);
int32_t elm_license_feature(const elm_license* license, size_t index, elm_feature* out);
int32_t elm_license_meta_at(const elm_license* license, size_t index, const char** key, size_t* key_len, const char** value, size_t* value_len);
int32_t elm_license_meta_get(const elm_license* license, const char* key, const char** value, size_t* value_len);
const char* elm_license_id(const elm_license* license);
const char* elm_license_product(const elm_license* license);
int32_t elm_license_kind(const elm_license* license);
int64_t elm_license_issued_at(const elm_license* license);
int64_t elm_license_grace_period_seconds(const elm_license* license);
int32_t elm_license_in_grace_period(const elm_license* license);
size_t elm_license_feature_count(const elm_license* license);
size_t elm_license_meta_count(const elm_license* license);
```

### Activation

| Function | Returns | What it does |
| --- | --- | --- |
| `elm_activation_create` | Error number | Makes a handle for this installation's activation with the hosted activation service. It does not contact the service and does not create the key. See the notes below. |
| `elm_activation_activate` | Error number | Activates online with a license key and gives a new `elm_license`. It returns `ELM_REQUEST_MISMATCH` when the license file in the answer is not the answer to this request; the kept activation does not change. |
| `elm_activation_start_trial` | Error number | Starts a trial online and gives a new `elm_license`. It returns `ELM_REQUEST_MISMATCH` when the license file in the answer is not the answer to this request; the kept activation does not change. |
| `elm_activation_refresh` | Error number | Refreshes the kept activation online now and gives a new `elm_license`. It sends the request even when the refresh is not due yet. See the notes below. |
| `elm_activation_deactivate` | Error number | Deactivates this installation online. |
| `elm_activation_check` | Error number | Checks the kept activation offline for a kind and an optional feature and version, and gives a new `elm_license`. |
| `elm_activation_create_activation_request` | Error number | Makes the text of an offline activation request for a license key. `*replaced` is `1` when a waiting request was replaced, otherwise `0`. |
| `elm_activation_create_refresh_request` | Error number | Makes the text of an offline refresh request. `*replaced` is `1` when a waiting request was replaced, otherwise `0`. |
| `elm_activation_create_deactivation_proof` | Error number | Makes the text of an offline deactivation proof. `*replaced` is always `0`. |
| `elm_activation_forget_deactivation_proof` | Error number | Forgets the kept deactivation proof. |
| `elm_activation_import_response` | Error number | Keeps the service's answer to the waiting offline request and gives a new `elm_license`. An answer over 262,144 bytes is `ELM_MALFORMED`. |
| `elm_activation_id` | Error number | Copies the current activation ID (empty when none) into your buffer. See the notes below. |
| `elm_activation_state` | `int32_t`: an `ELM_STATE_*` value; `-1` for `NULL` | The state of the activation. |

```c
int32_t elm_activation_create(const elm_activation_options* options, elm_activation** out);
int32_t elm_activation_activate(elm_activation* activation, const char* license_key, elm_license** out, int64_t* retry_after_seconds);
int32_t elm_activation_start_trial(elm_activation* activation, elm_license** out, int64_t* retry_after_seconds);
int32_t elm_activation_refresh(elm_activation* activation, elm_license** out, int64_t* retry_after_seconds);
int32_t elm_activation_deactivate(elm_activation* activation);
int32_t elm_activation_check(elm_activation* activation, const char* feature_id, const char* feature_version, int32_t kind, elm_license** out);
int32_t elm_activation_create_activation_request(elm_activation* activation, const char* license_key, int32_t renew, char** out, int32_t* replaced);
int32_t elm_activation_create_refresh_request(elm_activation* activation, int32_t renew, char** out, int32_t* replaced);
int32_t elm_activation_create_deactivation_proof(elm_activation* activation, char** out, int32_t* replaced);
int32_t elm_activation_forget_deactivation_proof(elm_activation* activation);
int32_t elm_activation_import_response(elm_activation* activation, const uint8_t* response, size_t len, elm_license** out);
int32_t elm_activation_id(const elm_activation* activation, char* buffer, size_t size, size_t* needed);
int32_t elm_activation_state(const elm_activation* activation);
```

Notes on `elm_activation_create`:

- It reads the installation key if there is one, reads the kept activation, and schedules its refresh.
- The first `elm_activation_activate`, `elm_activation_start_trial`, or `elm_activation_create_activation_request` creates the key.
- A key that exists but cannot be read is `ELM_INSTALLATION_KEY_UNREADABLE`.
- In the machine scope, a folder that another user could read or replace is `ELM_INSTALLATION_KEY_UNREADABLE` too (see [where the key is stored](../explanation/devices-and-proofs.md#where-the-key-is-stored)).

Notes on `elm_activation_refresh`: it checks the cases below before it sends a request, and the answer after it.

```mermaid
flowchart TD
    Call["elm_activation_refresh"] --> Cases{"Does one of the cases below hold?"}
    Cases -->|"Yes"| InvalidState["ELM_INVALID_STATE, no request sent"]
    Cases -->|"No"| Send["Sends the request, even when the refresh is not due yet"]
    Send --> Result{"What came back?"}
    Result -->|"A license file that is not the answer to this request"| Mismatch["ELM_REQUEST_MISMATCH, the kept activation does not change"]
    Result -->|"The answer to this request"| NewLicense["ELM_OK and a new elm_license"]
    Result -->|"Another failure"| Other["Its error number"]
```

- It returns `ELM_REQUEST_MISMATCH` when the license file in the answer is not the answer to this request; the kept activation does not change.
- It returns `ELM_INVALID_STATE` without a request when:
  - there is no `service_url`,
  - no activation is kept,
  - another process of this device still holds the activation lock after 10 seconds,
  - 16 requests got no answer (a waiting offline request counts as one), or
  - it is called inside the state callback of the same activation.

Notes on `elm_activation_id`:

- `*needed` gets the size with the NUL, also when the buffer is too small.
- When the buffer is too small, the function returns `ELM_INVALID_ARGUMENT` and leaves the buffer untouched.

[Activation](../explanation/activation.md) explains online and offline activation, refresh, and trials.

### Client and leases

| Function | Returns | What it does |
| --- | --- | --- |
| `elm_client_create` | Error number | Makes a lease client of an on-premises license server, or of the hosted service's leases when `license_key` is set. It does not contact the server. See the notes below. |
| `elm_client_acquire_lease` | Error number | Acquires a lease of a feature for one or more seats, gives a new `elm_lease`, and renews it in the background. See the notes below. |
| `elm_client_borrow_lease` | Error number | Borrows a lease for 1 to 3,162,240,000 seconds (100 years of 366 days) and gives a new `elm_lease`. See the notes below. |
| `elm_client_release_lease` | Error number | Returns a lease this client made; another client's lease is `ELM_INVALID_ARGUMENT`. See the notes below. |
| `elm_client_get_borrowed_leases` | Error number | Gives the saved borrows that are still valid as an array of new handles, freed with `elm_lease_list_free`. |
| `elm_client_reset_server_pin` | Error number | Deletes the pin of an on-premises server. See the notes below. |
| `elm_lease_id` | Error number | Gives the lease ID. |
| `elm_lease_feature_id` | Error number | Gives the lease's feature ID. |
| `elm_lease_expires_at` | Error number | Gives the expiry of the current lease token in UNIX seconds; a renewal moves it. |
| `elm_lease_seats` | `int32_t`; `-1` for `NULL` | The number of seats. |
| `elm_lease_is_borrow` | `int32_t`: `1` or `0`; `-1` for `NULL` | Whether the lease is a borrow. |
| `elm_lease_state` | `int32_t`: an `ELM_LEASE_*` value; `-1` for `NULL` | The state of the lease. |
| `elm_lease_last_error` | `int32_t`: an error number; `0` when none; `-1` for `NULL` | The error of the last failed renewal or reclaim, or of a return the server did not confirm. See the notes below. |

```c
int32_t elm_client_create(const elm_client_options* options, elm_client** out);
int32_t elm_client_acquire_lease(elm_client* client, const char* feature_id, const char* feature_version, int32_t count, elm_lease** out, int64_t* retry_after_seconds);
int32_t elm_client_borrow_lease(elm_client* client, const char* feature_id, int64_t period_seconds, const char* feature_version, int32_t count, elm_lease** out, int64_t* retry_after_seconds);
int32_t elm_client_release_lease(elm_client* client, elm_lease* lease);
int32_t elm_client_get_borrowed_leases(elm_client* client, elm_lease*** out, size_t* count);
int32_t elm_client_reset_server_pin(elm_client* client, const char* server_url, int32_t* deleted);
int32_t elm_lease_id(const elm_lease* lease, const char** out);
int32_t elm_lease_feature_id(const elm_lease* lease, const char** out);
int32_t elm_lease_expires_at(const elm_lease* lease, int64_t* out);
int32_t elm_lease_seats(const elm_lease* lease);
int32_t elm_lease_is_borrow(const elm_lease* lease);
int32_t elm_lease_state(const elm_lease* lease);
int32_t elm_lease_last_error(const elm_lease* lease);
```

Notes on `elm_client_create`:

- It opens the installation key, or creates it when there is none. A key that exists but cannot be read is `ELM_INSTALLATION_KEY_UNREADABLE`.
- It reads the machine fingerprints.
- In the machine scope, a folder that another user could read or replace is `ELM_INSTALLATION_KEY_UNREADABLE` too (see [where the key is stored](../explanation/devices-and-proofs.md#where-the-key-is-stored)).

Notes on `elm_client_acquire_lease`:

- It returns `ELM_REQUEST_MISMATCH` when the lease in the answer is not the answer to this request. The lease in that answer is neither kept nor returned.
- From an on-premises server, it returns `ELM_FEATURE_VERSION_NOT_LICENSED` when `feature_version` is outside the version range (`ver`) that the server license gives the feature, even if the server lent the lease. The client then asks the server to release it.
- When the answer does not come or is not taken, the client asks the server to release the lease, if any, that it issued for this request, before the function returns (see [When an answer is lost](../explanation/floating-licenses.md#when-an-answer-is-lost)).
  - To a server that takes the connection and does not answer, each request of the call waits 30 seconds for its answer. Not counting a wait for another operation of the same client, such as an automatic renewal, the call takes from about 30 to about 90 seconds:
    - About 60 seconds: the acquire, then its release.
    - About 90 seconds when a release is still owed from an earlier call: the call sends it first, before the acquire.
    - About 30 seconds while the client holds no server license (on premises) or no nonce from the server, as on its first call: the request that fetches one gets no answer, and the call sends no acquire or release.
  - A request that never left the device sends no release, so a call whose connection is refused returns at once.

Notes on `elm_client_borrow_lease`:

- The server can shorten the borrow to the end of the license or the feature.
- A borrow is not renewed and stays `ELM_LEASE_HELD` after its expiry: compare `elm_lease_expires_at` with the time.
- It returns `ELM_REQUEST_MISMATCH` and `ELM_FEATURE_VERSION_NOT_LICENSED` as `elm_client_acquire_lease` does.
- It releases a borrow whose answer does not come or is not taken, as `elm_client_acquire_lease` does. A borrow it cannot save is released too.

Notes on `elm_client_release_lease`:

- A lease that is not a borrow is `ELM_LEASE_RELEASED` afterwards even when the return failed.
- A borrow that the server does not take back keeps its state, its file, and its earlier `elm_lease_last_error`, and no callback is made.
- A lease already `ELM_LEASE_LOST` or `ELM_LEASE_RELEASED` is not sent again (`ELM_OK`).
- When the file of a released borrow cannot be deleted, the call still returns `ELM_OK` and the lease is `ELM_LEASE_RELEASED`.
- The rest is handled as in the .NET client (see `ReleaseLeaseAsync` in the [.NET API reference](dotnet-api.md#licenseclient)).

Notes on `elm_client_reset_server_pin`:

- `server_url` must be an absolute `http` or `https` URL, otherwise `ELM_INVALID_ARGUMENT`.
- `*deleted` is `1` when a pin was deleted. A client with a license key has no pin, so it is always `0` there.
- It also lets the client lease again from a server that went back to an earlier server license file (see [What a new file cannot take back](../how-to/renew-a-server-license.md#what-a-new-file-cannot-take-back)).

Notes on `elm_lease_last_error`:

- The error stays after a recovery.
- A borrow the server does not take back keeps its earlier error.

A lease handle can still be read after `elm_client_destroy`. [Floating licenses](../explanation/floating-licenses.md) explains leases, renewal, borrowing, and the server pin.

### Errors and version

| Function | Returns | What it does |
| --- | --- | --- |
| `elm_last_error_message` | `const char*` | The message of the last function on this thread that returns an error number: empty after a success. An `ELM_INVALID_ARGUMENT` message names the C argument or member, or says what is wrong with the value. |
| `elm_version` | `const char*` | The library's version, valid until the process ends. |

```c
const char* elm_last_error_message(void);
const char* elm_version(void);
```

### Release

| Function | Returns | What it does |
| --- | --- | --- |
| `elm_installation_free` | `void` | Frees an installation. |
| `elm_verifier_destroy` | `void` | Frees a verifier. |
| `elm_license_free` | `void` | Frees a license and its strings. |
| `elm_activation_destroy` | `void` | Stops the automatic refresh and frees the handle, in the steps below. The activation stays kept on the device. |
| `elm_lease_free` | `void` | Frees a lease handle without returning the lease. |
| `elm_lease_list_free` | `void` | Frees the array of `elm_client_get_borrowed_leases` and its handles, with the same count. Freeing an element first is undefined behavior. |
| `elm_client_destroy` | `void` | Returns the leases that are not borrows and frees the handle, in the steps below. Borrows stay. |
| `elm_string_free` | `void` | Clears and frees a string that a function says to free with it. |

```c
void elm_installation_free(elm_installation* installation);
void elm_verifier_destroy(elm_verifier* verifier);
void elm_license_free(elm_license* license);
void elm_activation_destroy(elm_activation* activation);
void elm_lease_free(elm_lease* lease);
void elm_lease_list_free(elm_lease** leases, size_t count);
void elm_client_destroy(elm_client* client);
void elm_string_free(char* text);
```

`elm_activation_destroy`:

1. Waits for running callbacks (no time bound).
2. Stops the automatic refresh, waiting up to 5 seconds for it.
3. Frees the handle.

`elm_client_destroy`:

1. Waits for running callbacks and for an operation in progress (no time bound).
2. Sends the releases still owed for acquisitions and borrows whose answer did not come or was not taken.
3. Returns the leases that are not borrows.
4. Frees the handle.

Steps 2 and 3 take at most 5 seconds in all.

## Handle types

Every handle is an opaque struct that the library allocates.

| Type | What it is | Made by | Freed by |
| --- | --- | --- | --- |
| `elm_installation` | This installation's key and the machine fingerprints for one product. | `elm_installation_open` | `elm_installation_free` |
| `elm_verifier` | A license verifier: the vendor's root keys and a clock guard. | `elm_verifier_create` | `elm_verifier_destroy` |
| `elm_license` | A verified license. Every string it returns is valid until it is freed. | `elm_verifier_verify` and the activation functions that give a license | `elm_license_free` |
| `elm_activation` | This installation's activation with the hosted service. | `elm_activation_create` | `elm_activation_destroy` |
| `elm_client` | A client of an on-premises license server or of the hosted service's leases. | `elm_client_create` | `elm_client_destroy` |
| `elm_lease` | A lease. Its state, expiry, and last error are read each time, since renewals change them. Freeing it does not return the lease. | `elm_client_acquire_lease`, `elm_client_borrow_lease`, `elm_client_get_borrowed_leases` | `elm_lease_free`, or `elm_lease_list_free` for a list |

## Callbacks

| Type | Signature | Called when |
| --- | --- | --- |
| `elm_state_callback` | `void (*)(void* user, int32_t previous, int32_t current, int32_t error, const char* message)` | The activation's state changes. `previous` and `current` are `ELM_STATE_*` values; `error` is `0` and `message` empty when there is no error. |
| `elm_lease_callback` | `void (*)(void* user, const char* lease_id, int32_t previous, int32_t current, int32_t error, const char* message)` | A lease changes state. `previous` and `current` are `ELM_LEASE_*` values; compare `lease_id` with `elm_lease_id`. See the notes below. |

- The strings are valid during the call only.
- `elm_state_callback`:
  - It runs on the thread that ends the operation that changed the state. That can be your own thread inside that call, or a library thread for the automatic refresh.
  - It may come before `elm_activation_create` returns, when a refresh is already due and you have no handle yet.
  - Inside it, `elm_activation_state`, `elm_activation_id`, and `elm_activation_check` may be called.
- `elm_lease_callback`:
  - It runs on a library thread: the one that ended a release's request, or the one of the automatic renewal.
  - A renewal that keeps failing reports `ELM_LEASE_RETRYING` to `ELM_LEASE_RETRYING` again with its error. An acquire and a renewal without an error report nothing.
  - Inside it, the `elm_lease_*` functions, `elm_lease_free`, `elm_lease_list_free`, and `elm_client_reset_server_pin` may be called.
- For both callbacks:
  - Do not leave a callback by a C++ exception or `longjmp`.
  - Do not take a lock that the thread calling into the library holds.
  - Return soon, since a callback can hold a library thread.
  - A thread that the callback starts is treated like any other thread.

## Structs

The members are in the order of the header. Each struct starts with `uint32_t struct_size`, set to `sizeof` the struct.

### `elm_installation_options`

Passed to `elm_installation_open`.

| Member | Type | Meaning |
| --- | --- | --- |
| `struct_size` | `uint32_t` | `sizeof(elm_installation_options)`. |
| `product_id` | `const char*` | Required. The product ID. |
| `scope` | `int32_t` | `ELM_SCOPE_USER` or `ELM_SCOPE_MACHINE`. |
| `directory` | `const char*` | `NULL` for the [default folder](../explanation/devices-and-proofs.md#where-the-key-is-stored) of the scope, or your own folder. An empty value, or one of only white space, is `ELM_INVALID_ARGUMENT`. |
| `create` | `int32_t` | `1`: create the key when there is none. `0` (default): open an existing key only; no key is `ELM_INSTALLATION_KEY_UNREADABLE`. |

### `elm_verifier_options`

Passed to `elm_verifier_create`.

| Member | Type | Meaning |
| --- | --- | --- |
| `struct_size` | `uint32_t` | `sizeof(elm_verifier_options)`. |
| `root_keys_pem` | `const char* const*` | The vendor's root public keys in PEM: 1 to 16. |
| `root_key_count` | `size_t` | The number of root keys. |
| `revoked_key_ids` | `const char* const*` | Key IDs revoked by the vendor: 0 to 1024. |
| `revoked_key_count` | `size_t` | The number of revoked key IDs. |
| `installation` | `const elm_installation*` | `NULL`, or the installation whose key signs the clock guard's state. The verifier keeps its own copy. |
| `clock_guard_path` | `const char*` | The clock guard's state file, or `NULL`. See the notes below. |
| `clock_skew_seconds` | `int32_t` | `0` for the default, 300; otherwise 1 to 3600. |
| `reject_trial_as_standard` | `int32_t` | `0` (default): a standard requirement also accepts a trial license. `1`: it does not. |

Notes on `clock_guard_path`:

- `NULL`: `clock` in the installation's folder, or no state without an installation.
- Without an installation the state file is not signed, so whoever can write it can reset the guard.
- An empty value, or one of only white space, is `ELM_INVALID_ARGUMENT`.
- The file is written as [`FileClockGuard`](dotnet-api.md#fileclockguard) writes it.

[Clock rollback detection and its limits](../explanation/license-files-and-verification.md#clock-rollback-detection-and-its-limits) explains the clock guard.

### `elm_requirement`

Passed to `elm_verifier_verify`: what the app requires of the license.

| Member | Type | Meaning |
| --- | --- | --- |
| `struct_size` | `uint32_t` | `sizeof(elm_requirement)`. |
| `product_id` | `const char*` | Required. The product ID. |
| `kind` | `int32_t` | An `ELM_KIND_*` value. |
| `feature_id` | `const char*` | `NULL` when no feature is required. |
| `feature_version` | `const char*` | `NULL`, or `major.minor[.patch]`. |
| `installation` | `const elm_installation*` | `NULL` for a license that is not node-locked. It must be of the same product (otherwise `ELM_INVALID_ARGUMENT`), and is used during the call only. |

### `elm_feature`

Written by `elm_license_feature`. You set `struct_size`; the library writes the other members. Its strings are valid until `elm_license_free`.

| Member | Type | Meaning |
| --- | --- | --- |
| `struct_size` | `uint32_t` | `sizeof(elm_feature)`, set by you. |
| `id` | `const char*` | The feature ID. |
| `version_range` | `const char*` | The licensed version range, or `NULL` when the feature has none. |
| `has_seats` | `int32_t` | `1` when the feature has a seat count. |
| `seats` | `int32_t` | The seat count, or `0`. |
| `has_expires_at` | `int32_t` | `1` when the feature has its own expiry. |
| `expires_at` | `int64_t` | The feature's expiry in UNIX seconds, or `0`. |

### `elm_activation_options`

Passed to `elm_activation_create`.

| Member | Type | Meaning |
| --- | --- | --- |
| `struct_size` | `uint32_t` | `sizeof(elm_activation_options)`. |
| `product_id` | `const char*` | Required. The product ID. |
| `service_url` | `const char*` | The URL of `elm-service`: `https`, or `http` on a loopback address. `NULL`: offline files only. |
| `root_keys_pem` | `const char* const*` | The vendor's root public keys in PEM: 1 to 16. |
| `root_key_count` | `size_t` | The number of root keys. |
| `revoked_key_ids` | `const char* const*` | Key IDs revoked by the vendor: 0 to 1024. |
| `revoked_key_count` | `size_t` | The number of revoked key IDs. |
| `scope` | `int32_t` | `ELM_SCOPE_USER` or `ELM_SCOPE_MACHINE`. |
| `directory` | `const char*` | `NULL` for the default folder of the scope, or your own folder. An empty value, or one of only white space, is `ELM_INVALID_ARGUMENT`. |
| `send_client_info` | `int32_t` | `1`: send the host and user names. |
| `app_version` | `const char*` | `NULL`, or the app's version: at most 64 bytes, without control characters. See the notes below. |
| `clock_skew_seconds` | `int32_t` | `0` for the default, 300; otherwise 1 to 3600. |
| `reject_trial_as_standard` | `int32_t` | `0` (default): `elm_activation_check` with `ELM_KIND_STANDARD` also accepts a trial license. `1`: it does not. |
| `on_state` | `elm_state_callback` | `NULL`, or the state callback. |
| `user` | `void*` | Passed to `on_state`. Make it ready before `elm_activation_create` and keep it valid until `elm_activation_destroy` returns. |

Notes on `app_version`:

- The control characters are U+0000 to U+001F, U+007F, and U+0080 to U+009F.
- The library checks only the length. A server refuses a request whose version holds a control character with `ELM_MALFORMED`.

### `elm_client_options`

Passed to `elm_client_create`.

| Member | Type | Meaning |
| --- | --- | --- |
| `struct_size` | `uint32_t` | `sizeof(elm_client_options)`. |
| `product_id` | `const char*` | Required. The product ID. |
| `server_url` | `const char*` | Required. `https` for an on-premises server; with a license key, `https`, or `http` on a loopback address. |
| `license_key` | `const char*` | `NULL`: an on-premises server. Otherwise the license key for leases of the hosted service. |
| `root_keys_pem` | `const char* const*` | The vendor's root public keys in PEM: 1 to 16. |
| `root_key_count` | `size_t` | The number of root keys. |
| `revoked_key_ids` | `const char* const*` | Key IDs revoked by the vendor: 0 to 1024. |
| `revoked_key_count` | `size_t` | The number of revoked key IDs. |
| `expected_server_license_id` | `const char*` | `NULL`, or the server license to pin. Not allowed with `license_key`. |
| `scope` | `int32_t` | `ELM_SCOPE_USER` or `ELM_SCOPE_MACHINE`. |
| `directory` | `const char*` | `NULL` for the default folder of the scope, or your own folder. An empty value, or one of only white space, is `ELM_INVALID_ARGUMENT`. |
| `send_client_info` | `int32_t` | `1`: send the host and user names. |
| `app_version` | `const char*` | `NULL`, or the app's version: at most 64 bytes, without control characters. See the notes below. |
| `clock_skew_seconds` | `int32_t` | `0` for the default, 300; otherwise 1 to 3600. |
| `reject_trial_as_standard` | `int32_t` | `0` or `1`. It has no effect: a client verifies only server licenses and lease tokens, never a standard requirement. |
| `on_lease` | `elm_lease_callback` | `NULL`, or the lease callback. |
| `user` | `void*` | Passed to `on_lease`. Keep it valid until `elm_client_destroy` returns. |

Notes on `app_version`:

- The control characters are U+0000 to U+001F, U+007F, and U+0080 to U+009F.
- The library checks only the length. A server refuses a request whose version holds a control character with `ELM_MALFORMED`.

## Constants

### Error numbers

`elasticlm.h` defines a macro for every error code, with the code's name and number (`ELM_NO_SEATS` is `40`). The [error codes](error-codes.md) page lists them all with their meanings.

| Numbers | Group |
| --- | --- |
| `0` to `24` | [Success, checks, and signed requests](error-codes.md#success-checks-and-signed-requests-0-to-24) |
| `30` to `44` | [Licenses, activations, and leases](error-codes.md#licenses-activations-and-leases-30-to-44) |
| `50` to `56` | [Authentication, limits, and administration](error-codes.md#authentication-limits-and-administration-50-to-56) |
| `90` and `99` | [Network and internal errors](error-codes.md#network-and-internal-errors-90-and-99) |

### License kinds

| Macro | Value | Kind |
| --- | --- | --- |
| `ELM_KIND_STANDARD` | `0` | A standard license. |
| `ELM_KIND_TRIAL` | `1` | A trial license. |
| `ELM_KIND_SERVER` | `2` | A server license for `elm-server`. |

### Key scopes

Where the installation key is kept.

| Macro | Value | Scope |
| --- | --- | --- |
| `ELM_SCOPE_USER` | `0` | The user scope. |
| `ELM_SCOPE_MACHINE` | `1` | The machine scope. |

### Activation states

| Macro | Value | State |
| --- | --- | --- |
| `ELM_STATE_NONE` | `0` | No activation is kept. |
| `ELM_STATE_ACTIVE` | `1` | An activation is kept and its last refresh, if any, succeeded. |
| `ELM_STATE_REFRESH_FAILING` | `2` | Refreshes fail; the kept license file is used until it ends. |
| `ELM_STATE_REFUSED` | `3` | The service refused the license: revoked, suspended, or expired. The kept file is used until it ends. |
| `ELM_STATE_CLONE_DETECTED` | `4` | The service found another copy of this installation, and the automatic refresh stops. The kept file is used until it ends. |

In `ELM_STATE_REFUSED` and `ELM_STATE_CLONE_DETECTED`, `elm_activation_check` still succeeds until the file's expiry and grace period, so the app decides what to do.

### Lease states

| Macro | Value | State |
| --- | --- | --- |
| `ELM_LEASE_HELD` | `0` | The lease is valid. A lease that is not a borrow is renewed in the background. |
| `ELM_LEASE_RETRYING` | `1` | The last renewal failed; the client tries again until the lease expires. |
| `ELM_LEASE_RECLAIMING` | `2` | The server did not know the lease after a restart; the client is reclaiming it. |
| `ELM_LEASE_LOST` | `3` | The lease is lost. The cases are below. |
| `ELM_LEASE_RELEASED` | `4` | The app released the lease, or `elm_client_destroy` returned it. |

A lease that is not a borrow becomes `ELM_LEASE_LOST` when:

- it expired before a renewal succeeded,
- its reclaim was refused,
- the hosted service no longer knew it, or
- a clone was detected.

A borrow:

- never becomes `ELM_LEASE_LOST` by expiring: it stays `ELM_LEASE_HELD`.
- is not returned by `elm_client_destroy`.
- is released only when the server takes it back or does not know it.

### Other macros

| Macro | Value | Meaning |
| --- | --- | --- |
| `ELM_ABI_VERSION` | `1` | The version of the ABI that the header declares. |
| `ELM_API` | `__declspec(dllimport)` on Windows, empty elsewhere | Marks each declared function. |
| `ELM_FUNCTION` | `ELM_FUNCTION(ret, name, args)` | Declares the function `name` and the pointer type `name_fn`. |
