---
sidebar_position: 18
---

# Upgrade the service

This guide is for the vendor's operator who runs `elm-service` on SQLite, on one node, and moves it to a new version.

- A new version may add database migrations, which it applies when it starts.
- There are no migrations back. Once a newer version has applied a migration to the database, an older version refuses it.

So the guide backs up first, then stops the service, replaces the executable, and starts it again.

It starts where `elm-service` is running at `http://127.0.0.1:8080` with the settings of [Run the hosted activation service and activate a .NET app online](../tutorials/activate-an-app-online.md).

The figure shows the order of the steps, and the way back:

```mermaid
flowchart TD
    B["elm-service backup: before-upgrade.db"] --> S["Stop the service"]
    S --> X["Extract the new archive into tools"]
    X --> T["Start elm-service: it applies the new migrations"]
    T --> Q["Check that it answers with your data: elm admin request GET /v1/admin/products/…"]
    Q --> C{"Do you stay on the new version?"}
    C -- "Yes" --> K["Keep before-upgrade.db until you are sure"]
    C -- "No" --> M{"Did the new version apply migrations?"}
    M -- "No" --> G["Stop the service, put the old executable back, and start it"]
    M -- "Yes" --> R["Save the audit log, stop the service, put the old executable back, restore before-upgrade.db, and start it"]
```

<!-- steps:after page=docs/guide/tutorials/activate-an-app-online.md -->

## Before you start

Type the commands in the folder of the tutorial, with its `tools` folder on your `PATH`.

If the service or the API key is missing:

- **The service is stopped:** start it again in a second terminal, as in [Start the service](../tutorials/activate-an-app-online.md#start-the-service).
- **`ELM_API_KEY` is not set**, for example because you closed the terminal:
  1. Make a new API key with `elm-service setup --config service.json`.
  2. Read it into `ELM_API_KEY` as in [The first API key](../tutorials/activate-an-app-online.md#the-first-api-key).

  `elm-service setup` makes a new key each time it runs, also while the service runs. The keys it made before stay valid.

### Note the version you run

`elm-service` has no `--version` option. The version is in the name of the archive it came from, such as `elm-service-<version>-<RID>.zip`.

1. Write down the version you run now.
2. Keep its archive until the new version has run for a while.

### Get the new version

1. Download the archive of the new version, `elm-service-<version>-<RID>`, from the [Releases page](https://github.com/YUKIKEDA/ElasticLM/releases).
2. Check it as described in [Checking a download](https://github.com/YUKIKEDA/ElasticLM/blob/main/SECURITY.md#checking-a-download) in `SECURITY.md`, as in the tutorial.
3. Read the release notes for changes to the settings.

This guide replaces `elm-service` only. The `elm` tool of the same release comes in its own archive, `elm-<version>-<RID>`, and is replaced the same way.

## Back up the database

`elm-service backup` never overwrites a file. If `before-upgrade.db` is there from an earlier upgrade, rename it first, for example to a name with the version that made it. Otherwise `backup` ends with exit code 1 and `The backup file 'before-upgrade.db' exists.`

Copy the database while the service still runs the old version:

<!-- steps:run capture=schema-version pattern="schema version ([0-9]+)" -->
```shell
elm-service backup --config service.json --out before-upgrade.db
```

`elm-service backup` prints the backup's file and its schema version, such as:

```text
backup: before-upgrade.db, schema version 13
```

Keep this file until you are sure that you stay on the new version. It is the only way back.

[Back up and restore the service](back-up-and-restore-the-service.md) says where to keep it and what else to keep.

## Replace the executable and start the service

1. Press Ctrl+C in the second terminal to stop the service.
2. Extract the new archive into the `tools` folder, over the old files, as in the tutorial:
   - On Windows:

     ```powershell
     Expand-Archive elm-service-<version>-<RID>.zip -DestinationPath tools -Force
     ```

   - On Linux and macOS:

     ```shell
     tar -xzf elm-service-<version>-<RID>.tar.gz -C tools
     ```

3. Start the service again in the second terminal, where `ELM_SIGNING_PASSPHRASE` is still set:

<!-- steps:background ready=http://127.0.0.1:8080/health -->
```shell
elm-service --config service.json
```

What the log shows:

- **The new version has migrations:** the service applies them when it starts. Its log says which, after the entries of the web host (the address, `Application started`, and `Content root path`):

  ```text
  info: elm-service[3]
        Schema versions applied: 14
  ```

- **No new migrations:** the log has no such line.
- **Either way:** it ends with the line `service.started`.

The settings file stays as it is, unless the release notes say otherwise.

### Check the service

Check that the service answers with your data, for example by reading the product of the tutorial. `<product-id>` is the `id` of your product, which `elm admin request GET /v1/admin/products --url http://127.0.0.1:8080` lists with the product's `code`:

<!-- steps:run capture=product-code pattern="(acme-cad)" -->
```shell
elm admin request GET /v1/admin/products/<product-id> --url http://127.0.0.1:8080
```

`elm` prints the product `acme-cad`.

### With several nodes

SQLite serves one node only. With PostgreSQL and several nodes:

- Back up the database with PostgreSQL's own `pg_dump`. `elm-service backup` copies SQLite only: on PostgreSQL it ends with exit code 2 and `Use pg_dump to back up a PostgreSQL database.`
- Move every node to the new version before the service is used again. A node of the older version does not start on a database that the new version migrated.

## Go back to the old version

There are no migrations back. An older version does not start on a database to which a newer version applied a migration that the older one does not know. It ends with exit code 1 and a line such as:

```text
The database has schema version 14, which this elm-service does not know; it is older than the database.
```

An upgrade without migrations leaves the database as the older version knows it. The older version starts on it as before.

To put the old version's executable back, extract the old version's archive, which you kept, into `tools` over the new version's files, as in step 2 of [Replace the executable and start the service](#replace-the-executable-and-start-the-service).

To go back without migrations:

1. Stop the service.
2. Put the old version's executable back into `tools`.
3. Start it.

To go back after migrations, follow [Restore a backup](back-up-and-restore-the-service.md#restore-a-backup) with `before-upgrade.db` where it names `backup.db`:

1. While the new version still runs, save its audit log, as in step 1 of the restore.
2. Stop the service.
3. Put the old version's executable back into `tools`.
4. Put `before-upgrade.db` in the place of `service.db`, as in steps 3 and 4 of the restore.
5. Start the old version, and check it and do again what the saved audit log shows, as in steps 5 to 7 of the restore.

Put the old executable back before the start. The restore's start runs the `elm-service` in `tools`: if that is still the new version, it applies its migrations to the restored file again.

Everything since the backup is then gone. [What a restore takes back](back-up-and-restore-the-service.md#what-a-restore-takes-back) lists it.

## See also

- [Back up and restore the service](back-up-and-restore-the-service.md): what a backup holds and how to restore it.
- [elm-service configuration](../reference/service-configuration.md#command-line-and-exit-codes): the exit codes of the service.
- [Logs](../reference/logs.md): the service's log entries, the applied schema versions included.
