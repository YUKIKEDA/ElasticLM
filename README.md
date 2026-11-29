English | [日本語](README.ja.md)

# ElasticLM

A software licensing platform for .NET and C/C++ applications. Vendors issue signed licenses. Apps verify them offline, activate them through a hosted service, or lease floating (concurrent) seats from an on-premises license server. Every part is NativeAOT-compatible, and each executable ships as a single binary. All cryptography comes from .NET's own libraries.

> **Status:** During the trial, ElasticLM is distributed as GitHub prereleases on the [Releases page](https://github.com/YUKIKEDA/ElasticLM/releases).

## What it does

- **Offline verification.** A license file carries two things: a license token signed with ECDSA P-256, and the certificate of the key that signed it. Your app checks both against the root keys it embeds, with no network.
- **Activation.** The hosted service `elm-service`:
  - binds a license to a device's installation key;
  - counts devices against the license's limit;
  - refreshes short-lived tokens;
  - handles offline activation by file exchange;
  - handles trials.
- **Floating licenses.** The on-premises server `elm-server`, or `elm-service`, leases seats for a short time and renews them automatically. Seats can be borrowed for use away from the network. The usage logs of both servers are signed. `elm-service` writes one only when `usageLog.directory` is set.
- **Operation.** `elm-service`:
  - has an administration API and an admin UI;
  - signs in administrators with OIDC;
  - keeps an audit log;
  - runs on SQLite or PostgreSQL.

## What you get

| Deliverable | Form | Used by |
| --- | --- | --- |
| `ElasticLM.Licensing` | NuGet package: offline verification | Apps |
| `ElasticLM.Client` | NuGet package: activation, leases, borrowing, trials | Apps |
| `libelasticlm` | NativeAOT shared library and C header | C and C++ apps |
| `elm-server` | On-premises floating license server, single binary | The customer's administrator |
| `elm-service` | Hosted activation service with the admin UI, single binary and container image | The vendor |
| `elm` | CLI for keys, licenses, the administration API, and on-premises servers | The vendor and the customer's administrator |

Builds are made for `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `linux-musl-x64`, `osx-arm64`, and `osx-x64`.

## Try it

Get `elm` from the newest release marked "Pre-release" on the [Releases page](https://github.com/YUKIKEDA/ElasticLM/releases): the archive `elm-<version>-<RID>` for your system. Check it first as [Checking a download](SECURITY.md#checking-a-download) describes. The tutorial [Issue a license and verify it in a .NET app](docs/guide/tutorials/verify-a-license-offline.md) gives each step.

With `elm` on your path, create a root key, a signing key certified by it, and a license. Then verify the license.

`elm` encrypts each private key with a passphrase. It reads the passphrase from `ELM_KEY_PASSPHRASE`, or asks for it when the variable is not set.

<!-- steps:run -->
```shell
elm key root create --out root.key.pem --public-out root.pub.pem
elm key signing create --out signing.key.pem --public-out signing.pub.pem
elm key certify --root root.key.pem --public signing.pub.pem --use license --out signing.cert
elm license issue --signing-key signing.key.pem --certificate signing.cert --product acme-cad --license-id first-license --feature pro --expires 2099-12-31T00:00:00Z --trust root.pub.pem --out first.elmlic
elm license verify first.elmlic --trust root.pub.pem --product acme-cad --feature pro
```

The root key only certifies signing keys. Keep `root.key.pem` offline. Your app embeds `root.pub.pem` and verifies `first.elmlic` the way the last command does.

## Documentation

The user documentation is in [`docs/guide/`](docs/guide/README.md), and in Japanese in [`docs/guide.ja/`](docs/guide.ja/README.md). It explains how ElasticLM works, how its parts trust each other, and what it protects against.

Each prerelease also includes the documentation as `elasticlm-docs-<version>.zip`, which describes that prerelease.

Security reports go through [`SECURITY.md`](SECURITY.md).

## License

[MIT](LICENSE)
