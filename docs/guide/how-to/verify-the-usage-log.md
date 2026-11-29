---
sidebar_position: 12
---

# Verify the usage log

This guide is for a customer's administrator, or an auditor, who checks that the usage log of an `elm-server` is complete and unchanged: before handing it to the vendor, for an audit, or after a doubt about the server. The server writes every lease, borrow, return, and administrator action to the log, with the refusals counted each minute, and signs it with its installation key; [Logs](../reference/logs.md#usage-log) describes its files. The guide starts where you have finished [Run a license server and lease a floating license in a .NET app](../tutorials/use-a-floating-license.md), whose `elm-server` has written a log.

<!-- steps:after page=docs/guide/tutorials/use-a-floating-license.md -->

## Before you start

Type the commands in the folder of the tutorial, with its `tools` folder on your `PATH`. The steps below use the server's data folder `server-data`, which holds the log, and the root public key `root.pub.pem`, which verifies the server license that the log starts with.

Does the server need to run?

- To verify the log, the server does not need to run: `elm log verify` reads the files only.
- To sign the newest lines first, as below, it must run. If it is stopped, start it again:
  - In a second terminal, as in [Start the server](../tutorials/use-a-floating-license.md#start-the-server).
  - For a server that runs as a service, with its service manager ([Run elm-server as a system service](run-elm-server-as-a-system-service.md#stop-the-server-and-check-its-records)).

The examples use the values of the tutorial: the product `acme-cad` and the data folder `server-data`. Replace them with your own. The log is in the data folder unless the setting `log.usage` puts it elsewhere.

The figure shows the steps of this guide and what the exit code of the check means:

```mermaid
flowchart TD
    R{"Is the server running?"}
    R -- yes --> SEAL["elm server seal signs the newest lines"]
    R -- no --> START{"Start it again?"}
    START -- yes --> SEAL
    START -- "no: the last lines of the newest file may show as a warning" --> V
    SEAL --> V["elm log verify reads the files"]
    V --> X{"Exit code?"}
    X -- "0" --> OK["Intact, also when the output has warning: lines"]
    X -- "1" --> BAD["NOT INTACT: one line for each issue"]
    X -- "2" --> RUN["The command could not run"]
```

## Sign the newest lines

The server signs its log in blocks: after 100 lines, after 60 seconds, and when it stops. Make it sign the lines that it has not signed yet:

<!-- steps:run -->
```shell
elm server seal --data server-data
```

`elm` prints nothing and ends with exit code 0.

- The server goes on writing to the same file.
- The count of refusals of the current minute is written at the end of the minute, not by this step.

Without this step, the last lines of the newest file may not be signed yet, and the check below shows them as a warning.

## Verify the log

Verify the usage log in the data folder:

- `--product` names the server license's product.
- `--trust` names the root public key that the vendor's server license is checked against.

<!-- steps:run -->
```shell
elm log verify server-data --product acme-cad --trust root.pub.pem
```

`elm` checks each file, oldest first, and the chain from each file to the next, and prints:

```text
file: usage-20260115T093000000Z.jsonl: server license floating-server
intact: 1 file(s), 9 event line(s)
```

What the output says:

- The `file:` line names each file and the server licenses whose keys signed it.
- The names and numbers are those of your log. The server starts a new file at each start and at each UTC day.
- Exit code 0 means intact, also when the output has `warning:` lines.

### Check a log you receive

When you receive a log from someone else, add `--license <ID>`. `<ID>` is the ID of the server license that the log should come from:

- The vendor finds it as `license ID:` in the output of `elm license issue`.
- The customer's administrator finds it as `license:` in the output of `elm server status`.

A file with any line signed under another server license is then an error, and the result is `NOT INTACT:` with exit code 1.

### Get the result as JSON

To get the result as JSON, for a script:

<!-- steps:run -->
```shell
elm log verify server-data --product acme-cad --trust root.pub.pem --json
```

<!-- steps:expect -->
```text
  "intact": true,
```

The JSON also has:

- `files` and `entries`: the numbers of files and of event lines.
- `issues`: the list of issues, each with its `file`, `line`, `severity`, and `message`.
- `licenses`: each file with `licenseIds`, an array of the server licenses that signed it, in the order they first signed.

### Verify the record of borrows

The server also keeps a record of its borrows in the same folder, signed in the same way. Verify it with `--stream borrows`:

<!-- steps:run -->
```shell
elm log verify server-data --product acme-cad --trust root.pub.pem --stream borrows
```

It prints `intact:` in the same form.

## Read a failed check

When a check fails, `elm`:

1. Prints one line for each issue, with the file and the line where it found it.
2. Prints `NOT INTACT:`.
3. Ends with exit code 1.

For example, after a line before a signature was edited:

```text
error: usage-20260115T093000000Z.jsonl:2: The lines before the signature were changed, added, or removed.
NOT INTACT: 1 file(s), 0 event line(s)
```

### Other errors

Other errors are, for example:

- A missing file between two files.
- A file that another server's key signed.
- A server license that does not verify.

A missing file is reported as:

```text
The file follows '<name>', not '<previous file>': a file is missing.
```

- `<name>` is the file that the first line of the file names as the one before it (`nothing` when it names none).
- `<previous file>` is the file given before it.

When the names match but the file before was replaced by another file under its name, the line is:

```text
The file follows another file named '<previous file>': that file was replaced or cut.
```

### Warnings

Warnings do not fail the check, but say what to look at:

- Lines after the last signature, which a crash or an edit can leave.
- A chain that starts again with `chain.reset`, with its reason.

[Verifying the usage log](../reference/logs.md#verifying-the-usage-log) lists every error and warning.

### When the command cannot run

Exit code 2 means that the command could not run, for example because a path is not a file or folder.

## Keep copies of the finished files

### What the check cannot find

- The check cannot find that the newest file was deleted, or cut after its last signature: there is no later file to compare it with.
- Nor can it find that the oldest files were deleted: it takes the first file it is given as the start of the chain.
- While the server is stopped, the newest files can be deleted, and the newest one cut right after a signature line, without a trace. The next start continues the chain from the files that are left.

### When a file is finished

A file is finished once the running server has started the next file. That file's first line holds the hash of the earlier file's last signature. So a change made to the earlier file after that shows, unless the next file starts with `chain.reset` ([Logs](../reference/logs.md#signed-lines-and-the-chain)).

### Copy the finished files

1. Copy the finished files regularly to a place that the server's machine cannot change, such as a share where files cannot be overwritten. Or hand them to whoever audits them.
2. Verify the copy there.
3. Compare it with the server's files later.

A copy that is verified there, and compared with the server's files later, shows a file that was deleted or changed afterwards, also among the oldest ones.

### What this does not protect against

This does not protect against an administrator with root on the server: with the server's key, they can rewrite the log before it is copied. [Security model](../explanation/security-model.md#on-the-customers-license-server) lists this.

### Delete old files

The server deletes no log file itself. Delete the old ones once you have kept the copies that you need.

## See also

- [Usage log](../reference/logs.md#usage-log): its files, lines, events, signatures, and chain.
- [`elm log verify`](../reference/elm-cli.md#elm-log-verify) and [`elm server seal`](../reference/elm-cli.md#elm-server-seal): every option.
- [Running `elm-server`](../explanation/floating-licenses.md#running-elm-server): what the log is for.
