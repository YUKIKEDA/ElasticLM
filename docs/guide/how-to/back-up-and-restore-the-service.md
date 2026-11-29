---
sidebar_position: 17
---

# Back up and restore the service

This guide is for the vendor's operator who runs `elm-service` on SQLite.

The service keeps its products, licenses, activations, API keys, and audit log in one database file. Losing it loses every activation. The guide:

- Copies the database with `elm-service backup` while the service runs.
- Says what else to keep.
- Checks a backup by running the service on it.
- Restores a backup, with what a restore takes back.

It starts where `elm-service` is running at `http://127.0.0.1:8080` with the settings of [Run the hosted activation service and activate a .NET app online](../tutorials/activate-an-app-online.md), whose database is the file `service.db`.

A PostgreSQL database is backed up with PostgreSQL's own `pg_dump`, not with this command.

<!-- steps:after page=docs/guide/tutorials/activate-an-app-online.md -->

## Before you start

Type the commands in the folder of the tutorial, with its `tools` folder on your `PATH`.

- If the service is stopped, start it again in a second terminal, as in [Start the service](../tutorials/activate-an-app-online.md#start-the-service).
- If `ELM_API_KEY` is not set, for example because you closed the terminal:
  1. Make a new API key with `elm-service setup --config service.json`.
  2. Read it into `ELM_API_KEY` as in [The first API key](../tutorials/activate-an-app-online.md#the-first-api-key).

  `elm-service setup` makes a new key each time it runs, also while the service runs. The keys it made before stay valid.

The licenses below use `<policy-id>`, the `id` of the tutorial's policy `Standard`. If you did not keep it, this command lists the policies with their names:

```shell
elm admin request GET /v1/admin/policies --url http://127.0.0.1:8080
```

## Create a license before the backup

To see later what the backup holds, create a license now:

<!-- steps:file path=license-a.json -->
```json
{"policyId":"<policy-id>","name":"customer-a","features":[{"code":"pro"}]}
```

<!-- steps:run capture=license-a pattern="([0-9a-f]{8}-[0-9a-f-]{27})" -->
```shell
elm admin request POST /v1/admin/licenses --body license-a.json --url http://127.0.0.1:8080
```

The `id` at the start of the answer is `<license-a>` below.

## Back up the database

Copy the database into the file `backup.db`, in the first terminal, while the service runs:

<!-- steps:run capture=schema-version pattern="schema version ([0-9]+)" -->
```shell
elm-service backup --config service.json --out backup.db
```

`elm-service backup` prints one line:

```text
backup: backup.db, schema version 13
```

- The copy is the whole database at one moment, also while the service writes to it. The service does not wait for it.
- The number is the newest schema version in the copy. An `elm-service` older than that version cannot use the copy.

Write down the time of the backup. A restore takes back everything after it, and the audit log is where you find what that was.

### What backup reads

`backup` reads and checks the same settings file as the service, and reads the secret files it names. It does not read the signing key, its certificates, the root public keys, or the signing key's passphrase. So it needs neither `ELM_SIGNING_PASSPHRASE` nor a running service.

A setting error, such as a rate limit out of range, stops it with exit code 2, as it stops the service.

### When backup ends with exit code 1

`backup` never overwrites a file and does not create folders. Give each backup a new name, such as one with the date.

| What you see | Cause |
| --- | --- |
| Exit code 1 and `The backup file 'backup.db' exists.` | A file of that name is already there. |
| Exit code 1 and a line that starts with `The backup file '<path>' cannot be written:` | The folder does not exist, or the file cannot be written there. |
| Exit code 1 and `The database file '<path>' does not exist.` | `database.connection` names a file that is not there. |
| Exit code 1 and `The database is not an elm-service database: the connection string names no database file.` | `database.connection` names no file, or an in-memory database. |
| Exit code 1 and a line that ends with `is not an elm-service database: it has no schema_migrations table.` | The file is not a database of `elm-service`, such as an empty file or a SQLite database of another program. |
| Exit code 1 and a line that ends with `is not an elm-service database: no migration was applied to it.` | The first migration failed when the service first started on this file. The file holds nothing to back up. |
| Exit code 1 and a line that starts with `The database cannot be used:` | SQLite cannot open or read the file, for example because it is not a database. The rest of the line gives SQLite's reason. |

The line of a file that cannot be written names the temporary file that `backup` could not create, `<path>.<random hex>.tmp`, beside the backup's name.

### Keep the backup safe

Keep the backup where only you can read and write it:

- It holds the names and the metadata of your customers' licenses, the addresses in the audit log, and the hashes of the API keys.
- A copy that someone changed and that you then restore would also let them add an administrator or an API key, the same as writing to the database.

Who can read and write the file depends on the system:

- On Linux and macOS, the file can be read and written by its owner only.
- On Windows, it takes the access rules of its folder. So put it in a folder that only your account can open. That also keeps others from swapping the file while `backup` writes it.

[Security model](../explanation/security-model.md#the-vendor) lists what the vendor must protect.

## Keep the files outside the database

The database does not hold the service's keys and settings. Keep these too, apart from the database's backups, and protect each as the [Secrets](../reference/service-configuration.md#secrets) of the configuration say:

- The signing key and its certificates, and its passphrase or `signing.passphraseFile`, kept apart from the key file.
- The root public keys of `trust.rootKeys`. The root private key belongs offline, never with the service's backups: see [Keep the root key safe](keep-the-root-key-safe.md).
- The nonce secret.
- With the admin UI's sign-in, the key-encryption key of `dataProtection.kekFile` and the web client secret of `oidc.webClientSecretFile`. Without the same key-encryption key, the service cannot read the sign-in keys in a restored database, and it does not start.
- The TLS certificate and key, if the service serves https itself.
- The settings file and the connection string's file.
- The usage log folder, if `usageLog.directory` is set.
- The `elm-service` archive of the version that made the backup, so that you can start a version that knows the copy's schema.

## Create a license after the backup

Create a second license, which the backup does not hold:

<!-- steps:file path=license-b.json -->
```json
{"policyId":"<policy-id>","name":"customer-b","features":[{"code":"pro"}]}
```

<!-- steps:run capture=license-b pattern="([0-9a-f]{8}-[0-9a-f-]{27})" -->
```shell
elm admin request POST /v1/admin/licenses --body license-b.json --url http://127.0.0.1:8080
```

Its `id` is `<license-b>` below.

## Check the backup by starting the service on it

To know that a backup works, start the service on it. The service writes to the file it runs on, its audit log included. So the file is then no longer as `backup` wrote it.

This guide's `backup.db` is only for trying. With a backup you keep, copy it first with the tools of your system, and start the service on the copy:

- In PowerShell: `Copy-Item backup.db check.db`
- In Bash or zsh: `cp backup.db check.db`

1. Change `database.connection` to the backup. This guide names `backup.db`. With a copy of a backup you keep, name the copy instead, such as `Data Source=check.db`:

<!-- steps:file path=database.connection -->
```text
Data Source=backup.db
```

2. Press Ctrl+C in the second terminal, and start the service there again. `ELM_SIGNING_PASSPHRASE` is still set in that terminal:

<!-- steps:background ready=http://127.0.0.1:8080/health -->
```shell
elm-service --config service.json
```

If the log shows this line before `service.started`, the service did not find the file and made a new, empty database:

```text
Schema versions applied: 1, 2, …
```

- **What to do:** Check the name in `database.connection`.
- A service on an empty database refuses every API key with 401, since it has none.

3. Read the first license:

<!-- steps:run capture=license-a-name pattern="(customer-a)" -->
```shell
elm admin request GET /v1/admin/licenses/<license-a> --url http://127.0.0.1:8080
```

`elm` prints the license `customer-a`.

4. Read the second one:

<!-- steps:run exit=1 capture=license-b-missing stream=stderr pattern="(ELM_LICENSE_NOT_FOUND)" -->
```shell
elm admin request GET /v1/admin/licenses/<license-b> --url http://127.0.0.1:8080
```

The backup has no such license. `elm` ends with exit code 1 and prints on standard error:

```text
error: the service answered 404.
{"type":"about:blank","title":"ELM_LICENSE_NOT_FOUND","status":404,"detail":"No license has this ID.","code":"ELM_LICENSE_NOT_FOUND"}
```

5. Check the audit log of the backup:

<!-- steps:run capture=audit-intact pattern="intact.:\s*(true)" -->
```shell
elm admin request POST /v1/admin/audit/verify --url http://127.0.0.1:8080
```

The answer holds `"intact":true`: the audit log is whole.

The API key in `ELM_API_KEY` works here because the tutorial made it before the backup.

When you are done, do one of these:

- Set `database.connection` back to `Data Source=service.db`, and restart the service.
- Or keep it running on this file, if that is the restore you want. Then make a new backup, since the file is now the live database.

## Restore a backup

The figure shows the steps of a restore, with the check after the start:

```mermaid
flowchart TD
    A["Save the audit log: GET /v1/admin/audit"] --> B["Stop the service"]
    B --> C["Move service.db, service.db-wal, and service.db-shm away"]
    C --> D["Copy the backup to service.db"]
    D --> E["Start an elm-service that knows the copy's schema version"]
    E --> F{"Does its log show Schema versions applied: 1, 2, …?"}
    F -- "Yes: it made an empty database" --> G["Stop it"]
    G --> D
    F -- "No" --> H["Read a license you know, and POST /v1/admin/audit/verify"]
    H --> I["Do again what the saved audit log shows after the backup"]
```

The steps start where the service runs on the database you replace. In this guide, that is `service.db`: set `database.connection` back to `Data Source=service.db` and restart the service first, as the end of [Check the backup by starting the service on it](#check-the-backup-by-starting-the-service-on-it) says.

To put a backup in the place of the database:

1. While the service still runs on the database you replace, save its audit log with [`GET /v1/admin/audit`](../reference/administration-api.md#get-v1adminaudit). It is the only record of what the backup does not hold.
   - A page of the answer holds at most 200 rows. Save the first page:

     ```shell
     elm admin request GET "/v1/admin/audit?limit=200" --url http://127.0.0.1:8080 > audit-1.json
     ```

   - If the answer holds `next`, get the next page with that number as `after`, into a new file. Repeat until an answer has no `next`:

     ```shell
     elm admin request GET "/v1/admin/audit?limit=200&after=<next>" --url http://127.0.0.1:8080 > audit-2.json
     ```

2. Stop the service with Ctrl+C.
3. Move `service.db` away, together with `service.db-wal` and `service.db-shm` beside it, if they are there.
   - In PowerShell, type `New-Item -ItemType Directory replaced | Out-Null` and then `Move-Item service.db* replaced`.
   - In Bash or zsh, type `mkdir replaced` and then `mv service.db* replaced/`.

   A service stopped with Ctrl+C usually leaves no `-wal` file. But one that was killed or crashed does, and SQLite would read an old `-wal` as part of the restored file and damage it.

   Give the folder a new name for each restore, such as `replaced-2`. `New-Item` and `mkdir` fail when the folder is already there.
4. Copy the backup to `service.db`. Keep `backup.db` as it is.
   - In PowerShell: `Copy-Item backup.db service.db`
   - In Bash or zsh: `cp backup.db service.db`
5. Start the service, with a version of `elm-service` that knows the copy's schema version: the version that made the backup, or a newer one. In this guide, start it in the second terminal, where `ELM_SIGNING_PASSPHRASE` is still set, with the command of [Check the backup by starting the service on it](#check-the-backup-by-starting-the-service-on-it):

   ```shell
   elm-service --config service.json
   ```

   It puts the file back into the write-ahead log mode that it uses.

   If its log shows `Schema versions applied: 1, 2, …`, it found no `service.db` and made an empty one. Stop it, and repeat step 4.
6. Check the restored database as you checked the backup:
   - Read a license you know.
   - Check the audit log with `POST /v1/admin/audit/verify`.
7. Do again what the saved audit log shows after the time of the backup:
   - Revoke and suspend the same licenses.
   - Revoke the same API keys.
   - Disable the same administrators.

## What a restore takes back

A restore brings back the database as it was at the backup, and everything since is gone:

| What happened since the backup | After the restore | What to do |
| --- | --- | --- |
| A license or an API key was created. | It is gone. A customer who has the license key of such a license gets `ELM_LICENSE_NOT_FOUND`. | Create the license again and give the customer its new license key. |
| A device refreshed its license file. | Under the default `cloneStrategy`, the service refuses the device's later refreshes with `ELM_CLONE_DETECTED` (note 1). | An administrator deactivates the activation, as in [Deactivate as the administrator](deactivate-a-device.md#deactivate-as-the-administrator), and the device activates again. See [Activation](../explanation/activation.md#clone-detection-with-the-sequence-number). |
| An activation was made. | It is gone. Its device's refreshes fail with `ELM_ACTIVATION_NOT_FOUND`. | The device must activate again. |
| A license was revoked or suspended, an API key revoked, or an administrator disabled. | It is active again: a key you stopped works again. | Stop it again as in step 7. |
| Audit entries were written. | They are gone: the audit log ends at the backup. Its check still passes, since the restored rows are whole. | — |
| Cloud leases were granted. | They are gone. The app's next renewal gets `ELM_UNKNOWN_LEASE`, and the lease is lost (note 2). | — |

Notes:

1. The device sends a sequence number that the restored database has not seen, and the service takes it as a copied installation. Under the policy's default `cloneStrategy`, `deny`, the service refuses every later refresh of the device, and the device stops refreshing.
2. The usage log, if `usageLog.directory` is set, still lists the leases.

## See also

- [`elm-service backup`](../reference/service-configuration.md#command-line-and-exit-codes): every argument and exit code.
- [Upgrade the service](upgrade-the-service.md): back up before each upgrade.
- [Security model](../explanation/security-model.md): what the database and its backups protect.
