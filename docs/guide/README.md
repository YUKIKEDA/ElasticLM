# ElasticLM documentation

ElasticLM lets the vendor of a .NET or C/C++ application issue licenses, check them on their customers' machines, and count concurrent use. This documentation is for the people who issue the licenses, the developers who build the checks into an app, and the administrators who run a license server. It assumes you know your own platform.

> **Status:** During the trial, ElasticLM is distributed as GitHub prereleases on the [Releases page](https://github.com/YUKIKEDA/ElasticLM/releases).
>
> Each prerelease includes this documentation as `elasticlm-docs-<version>.zip`, with the pages that describe that prerelease. Extract it, then open one of these files:
>
> - `index.html` for the English pages.
> - `ja/index.html` for the Japanese pages.
>
> [All pages](#all-pages) lists every page.

## How the documentation is organized

Each page is one of four kinds. Pick the kind that fits what you need now.

| Kind | Read it when |
| --- | --- |
| Tutorials | You are new and want to get something working, step by step. |
| How-to guides | You have a task in mind, such as rotating a signing key. |
| Reference | You need the exact name of a command, setting, field, or error code. |
| Explanation | You want to understand how a part works, why, and what it protects against. |

## Where to start

Read [Overview](explanation/overview.md) first, whoever you are. It names the parts and who runs each one. Then read the list for your role.

### If you issue licenses (the vendor)

You hold the keys that make every license valid, and you may run the hosted service.

1. [Issue a license and verify it in a .NET app](tutorials/verify-a-license-offline.md): a tutorial that creates the keys, issues a license, and checks it.
2. [Run the hosted activation service and activate a .NET app online](tutorials/activate-an-app-online.md): a tutorial that runs `elm-service` and creates a product, a trial, and a license in it.
3. [Run a license server and lease a floating license in a .NET app](tutorials/use-a-floating-license.md): a tutorial that issues a server license with seats and runs the server that lends them.
4. How-to guides for the licenses you sell:
   - [Set up a policy](how-to/set-up-a-policy.md): the rules of the licenses you sell.
   - [Offer a trial](how-to/offer-a-trial.md): trials.
5. How-to guides for devices:
   - [Activate a device without a network](how-to/activate-a-device-without-a-network.md): devices that never reach the service.
   - [Deactivate a device](how-to/deactivate-a-device.md): moving a license to another device.
6. How-to guides for your keys:
   - [Keep the root key safe](how-to/keep-the-root-key-safe.md): the key that certifies your signing keys.
   - [Rotate the signing key](how-to/rotate-the-signing-key.md): replacing the key with which the service signs.
7. How-to guides for revocation:
   - [Revoke a license](how-to/revoke-a-license.md): ending a license for good.
   - [Revoke a signing key](how-to/revoke-a-signing-key.md): a signing key that leaked.
8. [Renew a server license](how-to/renew-a-server-license.md): a how-to guide for issuing a server license again before it expires, and what a new file cannot take back.
9. [Activate a server license with elm-service](how-to/activate-a-server-license-with-elm-service.md): a how-to guide for selling server licenses through `elm-service`, so that the customer's server activates and renews its license there.
10. How-to guides for running `elm-service`:
    - [Limit request rates](how-to/limit-request-rates.md): the request limits of `elm-service`.
    - [Back up and restore the service](how-to/back-up-and-restore-the-service.md): backing it up on SQLite.
    - [Upgrade the service](how-to/upgrade-the-service.md): upgrading it on SQLite.
11. How-to guides for where `elm-service` runs:
    - [Run the service in a container](how-to/run-the-service-in-a-container.md): running `elm-service` from its image.
    - [Run the service on PostgreSQL](how-to/run-the-service-on-postgresql.md): running it on the database that several nodes share.
12. [Sign in with OIDC](how-to/sign-in-with-oidc.md): a how-to guide for letting administrators sign in with your identity provider instead of API keys.
13. [Trust chain](explanation/trust-chain.md): the root key, signing keys, and how to keep them safe.
14. [License files and verification](explanation/license-files-and-verification.md): what you issue and what an app checks.
15. [Activation](explanation/activation.md): how the hosted service binds licenses to devices.
16. [Floating licenses](explanation/floating-licenses.md): seats, leases, and server licenses.
17. [Security model](explanation/security-model.md): what is protected, what is not, and your duties.

### If you build ElasticLM into an app (the developer)

Your app embeds the root public keys and checks licenses, activations, or leases.

1. [Issue a license and verify it in a .NET app](tutorials/verify-a-license-offline.md): a tutorial that builds a .NET app that verifies a license offline.
2. [Run the hosted activation service and activate a .NET app online](tutorials/activate-an-app-online.md): a tutorial that builds a .NET app that starts a trial and activates with a license key.
3. [Run a license server and lease a floating license in a .NET app](tutorials/use-a-floating-license.md): a tutorial that builds a .NET app that leases and borrows seats from a license server.
4. [Issue a license and verify it in a C app](tutorials/verify-a-license-in-c.md): a tutorial that links `libelasticlm` into a C program that verifies a license offline, for apps that are not .NET.
5. How-to guides for when things fail:
   - [Handle errors](how-to/handle-errors.md): what your app does when an activation, a check, or a refresh fails.
   - [Run without a network](how-to/run-without-a-network.md): what your app does while the network is down.
6. [Publish with NativeAOT](how-to/publish-with-nativeaot.md): a how-to guide for shipping your app as one native executable.
7. How-to guides with the app's code:
   - [Activate a device without a network](how-to/activate-a-device-without-a-network.md): offline activation and refresh.
   - [Deactivate a device](how-to/deactivate-a-device.md): deactivation.
8. [Revoke a signing key](how-to/revoke-a-signing-key.md): a how-to guide for what your app's trust store must list when the vendor revokes a signing key.
9. [License files and verification](explanation/license-files-and-verification.md): what a license file carries and what your app checks.
10. [Devices and proofs](explanation/devices-and-proofs.md): the installation key that identifies a device.
11. Whichever your product uses:
    - [Activation](explanation/activation.md)
    - [Floating licenses](explanation/floating-licenses.md)
12. [Security model](explanation/security-model.md): what your app must check and what it cannot prevent.
13. The library your app embeds, with every type, function, and option:
    - [.NET API](reference/dotnet-api.md)
    - [C API](reference/c-api.md)

### If you run a license server for your organization (the customer's administrator)

You run `elm-server`, which lends your organization's seats.

1. [Run a license server and lease a floating license in a .NET app](tutorials/use-a-floating-license.md): a tutorial that sets up `elm-server` with a server license and checks what it lends.
2. [Renew a server license](how-to/renew-a-server-license.md): a how-to guide for loading the vendor's new server license into the running server.
3. [Activate a server license with elm-service](how-to/activate-a-server-license-with-elm-service.md): a how-to guide for activating your server with the vendor's license key, and renewing its license online or with files.
4. [Run elm-server as a system service](how-to/run-elm-server-as-a-system-service.md): a how-to guide for running the server:
   - under systemd, launchd, or the Windows service control manager;
   - with folders of its own;
   - on Linux and macOS, with an account of its own.
5. [Limit borrowing](how-to/limit-borrowing.md): a how-to guide for shorter borrows and seats kept for normal leases.
6. [Use your own TLS certificate](how-to/use-your-own-tls-certificate.md): a how-to guide for a certificate from your organization's CA, and what the apps' machines must then trust.
7. [Verify the usage log](how-to/verify-the-usage-log.md): a how-to guide for checking the server's signed log, and for keeping copies of it.
8. [Revoke a signing key](how-to/revoke-a-signing-key.md#revoke-the-key-on-license-servers): a how-to guide for what to set on your server when the vendor revokes a signing key.
9. [Floating licenses](explanation/floating-licenses.md): leases, borrowing, and what happens when the server restarts.
10. [Devices and proofs](explanation/devices-and-proofs.md): how clients prove who they are.
11. [Security model](explanation/security-model.md): what the server's key and logs protect.

### If you connect a sales or billing system (the vendor's systems)

Your system calls the hosted service's administration API with an API key.

1. [Run the hosted activation service and activate a .NET app online](tutorials/activate-an-app-online.md): a tutorial that creates a product, its policies, and a license through the administration API with an API key.
2. How-to guides for the calls your system makes:
   - [Set up a policy](how-to/set-up-a-policy.md): the calls that create policies.
   - [Offer a trial](how-to/offer-a-trial.md): the calls that create trials.
   - [Deactivate a device](how-to/deactivate-a-device.md): the calls that deactivate devices.
   - [Revoke a license](how-to/revoke-a-license.md): the calls that revoke licenses.
3. [Activation](explanation/activation.md): products, policies, licenses, and devices as the service sees them.
4. [Security model](explanation/security-model.md): API keys, roles, and the audit log.
5. [Administration API](reference/administration-api.md): every route your system calls, with its request and answer.

### Why it is built this way

To understand why ElasticLM is built the way it is, read [Design choices](explanation/design-choices.md).

### Reference

To look up an exact name, use one of these pages:

- [elm command reference](reference/elm-cli.md)
- [elm-server configuration](reference/server-configuration.md)
- [elm-service configuration](reference/service-configuration.md)
- [Administration API](reference/administration-api.md)
- [Device protocol](reference/device-protocol.md)
- [Token and file formats](reference/formats.md)
- [Error codes](reference/error-codes.md)
- [Logs](reference/logs.md)
- [.NET API](reference/dotnet-api.md)
- [C API](reference/c-api.md)

## All pages

Tutorials:

- [Issue a license and verify it in a .NET app](tutorials/verify-a-license-offline.md)
- [Run the hosted activation service and activate a .NET app online](tutorials/activate-an-app-online.md)
- [Run a license server and lease a floating license in a .NET app](tutorials/use-a-floating-license.md)
- [Issue a license and verify it in a C app](tutorials/verify-a-license-in-c.md)

How-to guides:

- [Set up a policy](how-to/set-up-a-policy.md)
- [Offer a trial](how-to/offer-a-trial.md)
- [Activate a device without a network](how-to/activate-a-device-without-a-network.md)
- [Deactivate a device](how-to/deactivate-a-device.md)
- [Keep the root key safe](how-to/keep-the-root-key-safe.md)
- [Rotate the signing key](how-to/rotate-the-signing-key.md)
- [Revoke a license](how-to/revoke-a-license.md)
- [Revoke a signing key](how-to/revoke-a-signing-key.md)
- [Use your own TLS certificate](how-to/use-your-own-tls-certificate.md)
- [Renew a server license](how-to/renew-a-server-license.md)
- [Limit borrowing](how-to/limit-borrowing.md)
- [Verify the usage log](how-to/verify-the-usage-log.md)
- [Handle errors](how-to/handle-errors.md)
- [Run without a network](how-to/run-without-a-network.md)
- [Publish with NativeAOT](how-to/publish-with-nativeaot.md)
- [Limit request rates](how-to/limit-request-rates.md)
- [Back up and restore the service](how-to/back-up-and-restore-the-service.md)
- [Upgrade the service](how-to/upgrade-the-service.md)
- [Run the service in a container](how-to/run-the-service-in-a-container.md)
- [Run the service on PostgreSQL](how-to/run-the-service-on-postgresql.md)
- [Sign in with OIDC](how-to/sign-in-with-oidc.md)
- [Activate a server license with elm-service](how-to/activate-a-server-license-with-elm-service.md)
- [Run elm-server as a system service](how-to/run-elm-server-as-a-system-service.md)

Reference:

- [elm command reference](reference/elm-cli.md)
- [elm-server configuration](reference/server-configuration.md)
- [elm-service configuration](reference/service-configuration.md)
- [Administration API](reference/administration-api.md)
- [Device protocol](reference/device-protocol.md)
- [Token and file formats](reference/formats.md)
- [Error codes](reference/error-codes.md)
- [Logs](reference/logs.md)
- [.NET API](reference/dotnet-api.md)
- [C API](reference/c-api.md)

Explanation:

- [Overview](explanation/overview.md)
- [Trust chain](explanation/trust-chain.md)
- [License files and verification](explanation/license-files-and-verification.md)
- [Activation](explanation/activation.md)
- [Floating licenses](explanation/floating-licenses.md)
- [Devices and proofs](explanation/devices-and-proofs.md)
- [Security model](explanation/security-model.md)
- [Design choices](explanation/design-choices.md)

## Elsewhere

- Reporting a vulnerability, and checking the files you download: [SECURITY.md](https://github.com/YUKIKEDA/ElasticLM/blob/main/SECURITY.md).
- The `elm-service` container image:
  - Building and checking it: [docs/container.md](https://github.com/YUKIKEDA/ElasticLM/blob/main/docs/container.md). A prerelease pushes no image.
  - Running it: [Run the service in a container](how-to/run-the-service-in-a-container.md).
