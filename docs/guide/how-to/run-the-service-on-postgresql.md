---
sidebar_position: 20
---

# Run the service on PostgreSQL

This guide is for the vendor's operator who runs `elm-service` on PostgreSQL: the database that several nodes of the service can share, where SQLite serves one node only.

The guide:

- Prepares a database and a role for the service.
- Moves the settings of [Run the hosted activation service and activate a .NET app online](../tutorials/activate-an-app-online.md) to PostgreSQL.
- Backs the database up with `pg_dump` and restores it with `pg_restore`.
- Says what several nodes share and in which order they move to a new version.

To try it, the guide starts PostgreSQL in a container on a Linux host with Docker. In other setups:

- On Windows or macOS, follow it in a Linux virtual machine, or in a Linux distribution of WSL with Docker in it.
- With a PostgreSQL server of your own, skip the container and run the same SQL there.

<!-- steps:after page=docs/guide/tutorials/activate-an-app-online.md -->

## Before you start

- Type the commands in the folder of the tutorial, with its `tools` folder on your `PATH`.
- If you followed the tutorial on Windows or macOS, `tools` needs the tutorial's Linux archives (`-linux-x64.tar.gz` or `-linux-arm64.tar.gz`) there. Download them from the same release, check them, and extract them into `tools` on the Linux host, as the tutorial does for its archives.
- In a virtual machine or WSL, copy the tutorial folder there with its keys and files, and set `ELM_SIGNING_PASSPHRASE` in its terminal as in [Start the service](../tutorials/activate-an-app-online.md#start-the-service).
- The service runs in a second terminal, as in [Start the service](../tutorials/activate-an-app-online.md#start-the-service), with `ELM_SIGNING_PASSPHRASE` set there.
- `elm-service` works with PostgreSQL 15 to 18.

The service does not move the tutorial's data from SQLite. It starts on PostgreSQL with an empty database, and you create the products, policies, and licenses there again.

## Start a PostgreSQL server to try

1. Check that port 5432 is free. `ss -ltn 'sport = :5432'` prints only its header line when the port is free.
   - If a PostgreSQL of your own already listens on port 5432, use another host port, such as `-p 127.0.0.1:5433:5432`, and that port in the connection string below.
2. Start PostgreSQL 18 in a container, on the host's loopback address only. The password is for trying only: never use such a value on a server you keep.

<!-- steps:run -->
```shell
docker run -d --name elm-postgres -p 127.0.0.1:5432:5432 -e POSTGRES_PASSWORD=try-only-postgres postgres:18@sha256:edb0c08dc33befd0262ab3b5cf1c4f3f8cfd8b09e88c05b45adee29d6761ddb6
docker exec elm-postgres sh -c 'until pg_isready -q -h 127.0.0.1 -U postgres; do sleep 1; done'
```

The second line waits until the server takes connections over TCP: the container first prepares its data with a server that does not listen there.

## Create the role and the database

The service connects as its own role, which owns its database and nothing else.

1. Write the SQL into a file, with a password of your own in place of `try-only-elm`. Use the same password in the connection strings below:

<!-- steps:file path=create-elm.sql -->
```sql
CREATE ROLE elm LOGIN PASSWORD 'try-only-elm';
CREATE DATABASE elm OWNER elm;
CREATE DATABASE elm_restored OWNER elm;
```

The second database, `elm_restored`, is for trying a restore below.

2. Run the file in the container with `psql`:

<!-- steps:run -->
```shell
docker cp create-elm.sql elm-postgres:/tmp/
docker exec elm-postgres psql -U postgres -v ON_ERROR_STOP=1 -f /tmp/create-elm.sql
```

On a server of your own, run it with your administrator's role:

```shell
psql -h <host> -U <admin-role> -v ON_ERROR_STOP=1 -f create-elm.sql
```

The service creates its tables in the database itself, when it runs `setup` or starts.

## Point the service at PostgreSQL

1. Replace the content of `database.connection` with the connection string of PostgreSQL:

<!-- steps:file path=database.connection -->
```text
Host=127.0.0.1;Port=5432;Database=elm;Username=elm;Password=try-only-elm
```

2. The file holds the role's password. On Linux and macOS, make it readable by its owner only:

   ```shell
   chmod 600 database.connection
   ```

3. In `service.json`, change `database.provider` to `postgres`:

<!-- steps:file path=service.json -->
```json
{
  "database": {
    "provider": "postgres",
    "connectionFile": "database.connection"
  },
  "signing": {
    "key": "signing.key.pem",
    "certificates": ["signing.cert"]
  },
  "trust": {
    "rootKeys": ["root.pub.pem"]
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

### A server over a network

The connection string is Npgsql's, as in [elm-service configuration](../reference/service-configuration.md#database). The server to try listens on the host's loopback address, so the connection needs no TLS.

For a server you reach over a network, set these, as in the example below:

- `SSL Mode=VerifyFull`.
- `Root Certificate` to the PEM file of the CA that signed the server's certificate.

```text
Host=db.example.com;Port=5432;Database=elm;Username=elm;Password=example-password;SSL Mode=VerifyFull;Root Certificate=/etc/elm-service/db-ca.pem
```

`setup` and the service stop with exit code 2 in these cases:

- For a server on another machine, `SSL Mode` is not `VerifyFull`, `VerifyCA`, or `Disable`.
- For any server, the loopback address included, `Root Certificate`, `SSL Certificate`, or `SSL Key` names a file that does not exist.

[PostgreSQL over a network](../reference/service-configuration.md#postgresql-over-a-network) says what each mode checks, and where Npgsql looks for the CA without `Root Certificate`.

### Set up and start the service

1. Prepare the new database and make its first API key, as in the tutorial:

<!-- steps:run capture=pg-api-key env=ELM_API_KEY -->
```shell
elm-service setup --config service.json
```

`setup` creates the tables in `elm` and prints a new API key on its first line.

2. Read the key into `ELM_API_KEY` as in [The first API key](../tutorials/activate-an-app-online.md#the-first-api-key). The tutorial's key lives in the SQLite database and does not work here.
3. Press Ctrl+C in the second terminal, and start the service there again. `ELM_SIGNING_PASSPHRASE` is still set in that terminal:

<!-- steps:background ready=http://127.0.0.1:8080/health -->
```shell
elm-service --config service.json
```

Its line `service.started` now says `database Postgres`.

4. Create the product again, in the first terminal:

<!-- steps:run capture=pg-product-id pattern="([0-9a-f]{8}-[0-9a-f-]{27})" -->
```shell
elm admin request POST /v1/admin/products --body product.json --url http://127.0.0.1:8080
```

Its `id` is `<pg-product-id>` below.

## Back up with pg_dump

`elm-service backup` copies a SQLite database only. For PostgreSQL, use PostgreSQL's `pg_dump`, which takes a consistent copy while the service runs.

- Use a `pg_dump` of the server's major version or newer: here, the one in the server's container.
- Write the copy in the custom format (`-Fc`), which `pg_restore` reads.

Write the copy, and copy it out of the container:

<!-- steps:run -->
```shell
docker exec elm-postgres pg_dump -U elm -d elm -Fc -f /tmp/elm.dump
docker cp elm-postgres:/tmp/elm.dump elm.dump
```

On a server of your own, run this on a machine with PostgreSQL's client tools:

```shell
pg_dump -h <host> -U elm -d elm -Fc -f elm.dump
```

- Keep the copy where only you can read it, as [Back up and restore the service](back-up-and-restore-the-service.md#back-up-the-database) says for the SQLite file: it holds the same data.
- Keep the files outside the database too, as that guide lists.

## Restore with pg_restore

1. Restore the copy into the second database. `--no-owner` makes the restoring role, `elm`, the owner of what it creates:

<!-- steps:run -->
```shell
docker exec elm-postgres pg_restore -U elm -d elm_restored --no-owner /tmp/elm.dump
```

2. To check it, point the service at `elm_restored`:

<!-- steps:file path=database.connection -->
```text
Host=127.0.0.1;Port=5432;Database=elm_restored;Username=elm;Password=try-only-elm
```

3. Press Ctrl+C in the second terminal, and start the service there again:

<!-- steps:background ready=http://127.0.0.1:8080/health -->
```shell
elm-service --config service.json
```

4. Read the product back:

<!-- steps:run capture=pg-product-code pattern="(acme-cad)" -->
```shell
elm admin request GET /v1/admin/products/<pg-product-id> --url http://127.0.0.1:8080
```

`elm` prints the product `acme-cad`.

When you are done trying, do one of these:

- Point `database.connection` back at `Database=elm`, and restart the service.
- Or go back to the tutorial's SQLite with `Data Source=service.db` and `"provider": "sqlite"`.

### Restore in production

A restore takes back everything since the backup, as [What a restore takes back](back-up-and-restore-the-service.md#what-a-restore-takes-back) lists.

1. Save the audit log first, as [Restore a backup](back-up-and-restore-the-service.md#restore-a-backup) says.
2. Stop every node.
3. Restore into an empty database, in one of these ways:
   - Drop the database and create it again.
   - Or create a new one and change the connection string of every node.
4. Start the nodes again.

## Run several nodes

Every node of the service connects to the same database, and holds the same:

- nonce secret (`nonce.secretFile`), so that a nonce from one node passes on another;
- signing key and its certificates, with its passphrase;
- root public keys and revoked key IDs (`trust`);
- key encryption key of the admin UI's sign-in (`dataProtection.kekFile`), when the admin UI's sign-in is on.

What differs per node, and how to put the nodes together:

- Each node has its own `node.name`, so that each writes its own usage log file.
- Put the nodes behind one load balancer whose address is in `publicUrls` of every node.
- Set the rate limits per node, as [Limit request rates](limit-request-rates.md#several-nodes-and-restarts) says.

The figure shows the nodes and what they share:

```mermaid
flowchart LR
    C["Apps, elm, and the admin UI"] --> LB["Load balancer, whose address is in publicUrls"]
    LB --> N1["elm-service node, with a node.name of its own"]
    LB --> N2["elm-service node, with a node.name of its own"]
    N1 --> DB[("PostgreSQL database")]
    N2 --> DB
    SAME["The same on every node: nonce secret, signing key with its certificates and passphrase, trust, and dataProtection.kekFile when the admin UI's sign-in is on"] -.- N1
    SAME -.- N2
```

## Upgrade several nodes

A new version applies its database migrations when it starts. It does that under a lock of PostgreSQL that lets one node migrate while the others wait.

After a migration, a node of the older version does not start on the database. It ends with exit code 1 and this line:

```text
The database has schema version <n>, which this elm-service does not know; it is older than the database.
```

So:

1. Back up the database with `pg_dump`, as above.
2. Stop every node.
3. Start one node with the new version, and wait for its `service.started`. It applies the migrations, and its log lists them under `Schema versions applied`.
4. Start the other nodes with the new version.

Stop every node of the older version before the first node of the new version starts. Then no node of the older version works on the database while it is migrated.

To go back to the older version, restore the backup of step 1 into an empty database and start the older version, as [Upgrade the service](upgrade-the-service.md#go-back-to-the-old-version) says.

## Stop and remove the PostgreSQL container

The container of this guide is for trying only.

1. Stop the service.
2. Stop the container: `docker stop elm-postgres`.
3. Remove it together with its data volume, which holds the databases and the roles' password hashes: `docker rm -v elm-postgres`.
4. Delete `elm.dump` and `create-elm.sql` from the tutorial folder too.

## See also

- [`database`](../reference/service-configuration.md#database) and [`node`](../reference/service-configuration.md#node) in the `elm-service` configuration.
- [Back up and restore the service](back-up-and-restore-the-service.md): what a backup holds and what a restore takes back.
- [Run the service in a container](run-the-service-in-a-container.md): the image, with the settings in a volume.
