---
sidebar_position: 15
---

# Publish with NativeAOT

This guide is for a developer who ships a .NET app that uses ElasticLM, and wants to publish it as one native executable with NativeAOT. Such an executable:

- Starts fast.
- Needs no .NET runtime on the user's machine.

The ElasticLM packages are made for this. They use no reflection or code generated at run time, so a NativeAOT publish of an app that references them has no warnings from them.

You start where you have finished [Issue a license and verify it in a .NET app](../tutorials/verify-a-license-offline.md), with:

- Its app in `app`.
- Its root public key `root.pub.pem`.
- Its license file `first.elmlic`.

<!-- steps:after page=docs/guide/tutorials/verify-a-license-offline.md -->

## Before you start

Type the commands in the folder of the tutorial.

NativeAOT compiles the app with the platform's native tools, which the .NET SDK does not bring:

- **Windows**: Visual Studio 2022 or later, or its Build Tools, with the workload "Desktop development with C++".
  - The publish also needs the Visual Studio Installer folder on `PATH`. The Visual Studio scripts that the publish runs call `vswhere.exe` from there by name.
  - To add it, type this in PowerShell, in the terminal where you publish:

    ```powershell
    $env:PATH = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer;$env:PATH"
    ```

- **Linux**: `clang` and the `zlib` development files, such as `sudo apt-get install clang zlib1g-dev` on Ubuntu.
- **macOS**: the Xcode command line tools: `xcode-select --install`.

[Build from source](https://github.com/YUKIKEDA/ElasticLM/blob/main/CONTRIBUTING.md#build-from-source) in `CONTRIBUTING.md` lists the same tools and the same `PATH` entry.

NativeAOT builds for the system it runs on: publish on Windows for Windows, on Linux for Linux, and on macOS for macOS.

## Turn on NativeAOT

Turn on NativeAOT for the app with the property `PublishAot`. Here the guide puts it in a new file `app/Directory.Build.props`, which every project in the folder `app` reads, so that the tutorial's project file stays as it is:

<!-- steps:file path=app/Directory.Build.props -->
```xml
<Project>
  <PropertyGroup>
    <PublishAot>true</PublishAot>
  </PropertyGroup>
</Project>
```

In your own app, you can instead add `<PublishAot>true</PublishAot>` to the `PropertyGroup` of its project file.

With `PublishAot`, the build also runs the analyzers that report code which NativeAOT cannot compile. So you see their warnings while you work, not only when you publish.

## Publish the app

Publish the app into the folder `publish`. The command sets two properties:

- `-p:TreatWarningsAsErrors=true` makes every warning of the build and of the NativeAOT compiler an error. So the command ends without an error only when there were none.
- `-p:WarningsNotAsErrors=NU1901%3BNU1902%3BNU1903%3BNU1904` keeps NuGet's warnings about packages with known vulnerabilities (NU1901 to NU1904) as warnings.
  - Otherwise a new advisory on a package of the .NET SDK would stop the publish until you update the SDK.
  - You should still read them.

<!-- steps:run -->
```shell
dotnet publish app -c Release -p:TreatWarningsAsErrors=true -p:WarningsNotAsErrors=NU1901%3BNU1902%3BNU1903%3BNU1904 -o publish
```

`%3B` is how a `-p` value writes `;`, which separates the codes. A plain `;` would end the command in the shell, or end the property, and `dotnet` would stop with `MSB1006`.

The first publish:

1. Downloads the NativeAOT compiler packages for your system.
2. Compiles the app and the parts of .NET it uses into native code.

How long it takes depends on your network and your machine. Later publishes use the packages that the first one downloaded.

The publish ends with a line such as `app -> …/publish/`.

### Publish for another processor

Without `-r`, `dotnet publish` builds for the system you run it on, such as `win-x64` on 64-bit Windows or `osx-arm64` on an Apple silicon Mac.

To build for another processor of the same system:

1. Add `-r` with its runtime identifier, such as `-r win-arm64`. The [.NET RID catalog](https://learn.microsoft.com/dotnet/core/rid-catalog) lists them.
2. Install the native tools for that processor too, such as the ARM64 build tools of Visual Studio, or a cross toolchain on Linux. [Cross-compilation](https://learn.microsoft.com/dotnet/core/deploying/native-aot/cross-compile) in the .NET documentation says which.

### If the publish stops with an error

- **A warning turned into an error.** The message names the code that NativeAOT cannot compile, or the package it comes from.
  - **What to do:** a warning from an ElasticLM package is a bug. Report it in the repository's [issues](https://github.com/YUKIKEDA/ElasticLM/issues).
  - For a warning from your own code or another package, [Native AOT deployment](https://learn.microsoft.com/dotnet/core/deploying/native-aot/) in the .NET documentation gives the limits of NativeAOT.
- **`vswhere.exe` is not found, on Windows.** The publish prints this error, followed by `error MSB3073` for `link.exe`:

  ```text
  'vswhere.exe' is not recognized as an internal or external command
  ```

  - **Cause:** the Visual Studio Installer folder is not on `PATH`, or the C++ workload is missing.
  - **What to do:** put the Visual Studio Installer folder on `PATH`, and install the workload "Desktop development with C++" if it is missing, as in [Before you start](#before-you-start). Then publish again.

## Run the published app

The folder `publish` holds:

- The app as one executable, `app` (`app.exe` on Windows).
- Its debug symbols beside it: `app.pdb` on Windows, `app.dbg` on Linux, `app.dSYM` on macOS.

Run it with the same arguments as in the tutorial:

<!-- steps:run -->
```shell
publish/app root.pub.pem first.elmlic
```

It prints the same line as `dotnet run` did:

<!-- steps:expect -->
```text
valid: license first-license, product acme-cad, feature pro
```

### Ship the app

The executable needs no .NET runtime. Copy it, without the debug symbols, to a machine of the same system and processor, and run it there.

On Linux, that machine also needs:

- A version of the C library (glibc) at least as new as that of the machine you published on.
- The ICU library for globalization, unless the app sets `InvariantGlobalization`.

[Native AOT deployment](https://learn.microsoft.com/dotnet/core/deploying/native-aot/) lists the requirements.

Keep the symbols of each release you ship, so that you can read the stack traces of crash reports.

Before you ship, embed the root public key in the code instead of reading `root.pub.pem` from a file, as the tutorial says. The text of the key can be a string constant, and NativeAOT keeps it in the executable.

## See also

- [Overview](../explanation/overview.md): what ships in the packages, and the systems they support.
- [.NET API](../reference/dotnet-api.md): every type the app uses.
- [Native AOT deployment](https://learn.microsoft.com/dotnet/core/deploying/native-aot/) in the .NET documentation: the limits of NativeAOT and the options of the publish.
