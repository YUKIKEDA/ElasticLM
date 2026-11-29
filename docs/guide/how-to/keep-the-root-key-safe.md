---
sidebar_position: 5
---

# Keep the root key safe

This guide is for the vendor who holds the root key, the key that certifies every signing key. It says where to keep the root key, how to keep copies, and how to check that a copy still works. [Root key](../explanation/trust-chain.md#root-key) explains what the root key does.

The root key needs care because of two risks:

- Anyone who has the root key file and its passphrase can certify a signing key of their own and make licenses that every app trusting the root key accepts.
- If both copies of the file, or the passphrase, are lost, you can certify no new signing key.

Both cases need an app update to recover from.

You start with these files, which [Issue a license and verify it in a .NET app](../tutorials/verify-a-license-offline.md) creates, as does [Issue a license and verify it in a C app](../tutorials/verify-a-license-in-c.md):

- A root key `root.key.pem`.
- Its public key `root.pub.pem`.
- The public key `signing.pub.pem` of a signing key that the root key certified.

<!-- steps:after page=docs/guide/tutorials/verify-a-license-offline.md -->

## Before you start

Open a terminal in the folder of the tutorial, and add its `tools` folder to your `PATH` there, as in the tutorial:

- In PowerShell on Windows, type `$env:PATH = "$PWD/tools;$env:PATH"`.
- In Bash or zsh, type `export PATH="$PWD/tools:$PATH"`.

Type the commands of this page in that terminal. Replace the file names with your own.

In the outputs below, the key IDs and the dates are fake. On your machine they are different.

## Record the root key's ID

The key ID is a short name computed from the public key. Every key certificate names the root key that certified it by this ID. So the ID tells you which root key a copy of `root.key.pem` holds.

Print it:

<!-- steps:run -->
```shell
elm key thumbprint root.pub.pem
```

`elm` prints the key ID:

```text
FAKE-ROOT-KEY-ID-000000000000000000000000R1
```

Write it down where you record your copies of the root key.

The public key and its ID are not secrets: every app holds the public key in its trust store.

## Keep the key offline

- **Where to keep it.** Keep `root.key.pem` in one of these places:
  - On a machine that has no network.
  - On removable media, such as a USB drive, that you connect only when you use the key.

  Never put it in any of these places:
  - On the machine that runs `elm-service`.
  - In a repository.
  - In a container image.
  - In a server's backup.
- **What to use it for.** Use it only for `elm key certify`:
  - To certify a new signing key, as in [Rotate the signing key](rotate-the-signing-key.md).
  - To renew the certificate of a signing key.

  No other command and no program of ElasticLM reads the root key.
- **A passphrase of its own.** Give the root key a passphrase of its own, which no signing key uses.
  - Whoever learns a signing key's passphrase, for example from the machine that runs the service, must not learn the root key's too.
  - The tutorials used one passphrase for every key only to keep the trial short.
  - `elm` cannot change the passphrase of a key file. So create the root key of your product with its own passphrase from the start, with `elm key root create` on the offline machine.
- **How to give the passphrase.** `elm` keeps the key encrypted with its passphrase, and asks for the passphrase each time it uses the key.
  - Type it when `elm` asks.
  - Do not write it in a script, and do not keep it in `ELM_KEY_PASSPHRASE` in a file or a terminal profile.
  - Keep it apart from the key file, so that whoever finds one does not also have the other.

## Keep two copies

1. Copy `root.key.pem` to two removable media, with the tools of your system, such as `Copy-Item` in PowerShell or `cp` in Bash.
2. Keep the two media in two different places, so that a fire or a theft does not take both.
3. Keep the passphrase so that it can be found again too: a copy without its passphrase is as lost as no copy.

Each copy is as secret as the original, and is encrypted with the same passphrase.

If every copy of the key, or its passphrase, is lost:

- You can certify no new signing key.
- The certificates of your signing keys run out within their periods.
- The only way back is a new root key, which needs an app update. [Replacing a root key](../explanation/trust-chain.md#replacing-a-root-key) gives the order.

If a copy may have been stolen together with its passphrase, see [When the root key leaks](../explanation/trust-chain.md#when-the-root-key-leaks).

## Check that a copy works

After you make a copy, and from time to time, check that the copy can still be read with the passphrase. To check it, certify the signing key's public key with it.

The figure shows the check:

```mermaid
flowchart TD
    U["Remove ELM_KEY_PASSPHRASE from the terminal"] --> C["elm key certify with the copy as --root"]
    C --> P{"Does elm print the certificate?"}
    P -- "no: an error, exit code 2" --> E["See the table at the end of this section"]
    P -- yes --> K{"Is root key ID: the key ID you recorded?"}
    K -- yes --> OK["The copy is the root key and the passphrase is right"]
    K -- no --> NO["The file holds another key, such as a signing key"]
    OK --> D["Delete check.cert"]
    NO --> DN["Delete check.cert"]
    DN --> X["This file is not the root key"]
    D --> B{"Have both copies passed?"}
    B -- "no: check the other copy" --> C
    B -- yes --> R["Delete root.key.pem from every machine that has a network"]
```

1. Remove `ELM_KEY_PASSPHRASE` from the terminal, so that `elm` asks for the passphrase and the check shows that you still know it.
   - In PowerShell, type `Remove-Item Env:ELM_KEY_PASSPHRASE -ErrorAction SilentlyContinue`. Without `-ErrorAction SilentlyContinue`, PowerShell prints an error when the variable is not set.
   - In Bash or zsh, type `unset ELM_KEY_PASSPHRASE`.
2. Certify the signing key's public key with the copy. In the command below:
   - Pass the path of the copy to `--root` instead of `root.key.pem`.
   - `--out check.cert` names a new file, since `elm` does not overwrite a file that exists without `--force`.
   - `--days 1` keeps the certificate's period short.

<!-- steps:run -->
```shell
elm key certify --root root.key.pem --public signing.pub.pem --out check.cert --days 1
```

`elm` asks for the passphrase and prints the certificate:

```text
Passphrase for 'root.key.pem':
certificate: check.cert
signing key ID: FAKE-SIGNING-KEY-ID-000000000000000000000S1
root key ID: FAKE-ROOT-KEY-ID-000000000000000000000000R1
uses: license
valid: 2026-01-15 09:30:00Z to 2026-01-16 09:30:00Z
```

The lines that must appear:

<!-- steps:expect -->
```text
certificate: check.cert
uses: license
```

3. Compare `root key ID:` with the key ID you recorded. When they are the same, the copy is the root key and the passphrase is right.

   `elm` cannot tell a root key from another private key. If you pass the file of a signing key, it certifies with that key, and `root key ID:` shows that key's ID instead. When the IDs differ, the file is not the root key.
4. Delete `check.cert`, whatever the comparison showed. Nothing uses it: the signing key already has its own certificate.
5. Repeat steps 2–4 with the other copy.
6. Once both copies pass this check, delete `root.key.pem` from every machine that has a network and holds a copy of it. From then on, the key lives only on the offline machine or the removable media.

### If the check fails

| What `elm` prints | What happened | What to do |
| --- | --- | --- |
| `error: The key 'root.key.pem' is not an encrypted P-256 private key, or the passphrase is wrong.` | The passphrase is wrong, or the file is not a private key, such as `root.pub.pem`. | Type the passphrase again. If it still fails, the copy is damaged: use the other copy, and make a new one from it. |
| `error: The file 'root.key.pem' does not exist.` | The path does not name the copy. | Check the path of the copy, and that its media is connected. |
| `error: The file 'check.cert' exists. Pass --force to overwrite it.` | A file from an earlier check is still there. | Delete it, and certify again. |

`elm` ends with exit code 2 in each case. [elm command reference](../reference/elm-cli.md#exit-codes) lists the exit codes.

## See also

- [Trust chain](../explanation/trust-chain.md): the root key, signing keys, key certificates, and what to do when a key leaks.
- [Security model](../explanation/security-model.md#the-vendor): what the vendor must do to keep licenses safe.
- [`elm key certify`](../reference/elm-cli.md#elm-key-certify) and [`elm key thumbprint`](../reference/elm-cli.md#elm-key-thumbprint): every option.
