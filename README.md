# VoidFunkin

**An experimental, Linux-focused fork of [Voidstrap](https://github.com/KloBraticc/Voidstrap), bringing [Funkstrap](https://github.com/DawndreamerStudios/funkstrap)-inspired window controls and other features to Linux.**

> [!WARNING]
> VoidFunkin is an experimental project and may contain bugs or incomplete features. Please expect rough edges while development is ongoing.
>
> This is an unofficial community fork. It is not affiliated with, endorsed by, or maintained by the Voidstrap or Funkstrap developers.

## What is VoidFunkin?

VoidFunkin builds on Voidstrap's Roblox bootstrapper and customization foundation. Its main goal is to bring some of Funkstrap's window-management behavior to Linux, making it easier to control the Roblox game window while playing.

The project is still under active development. Features, compatibility, and behavior can change as the Linux-specific work evolves.

## Project status

- **Platform focus:** Linux.
- **Main goal:** Funkstrap-inspired window movement and related window controls.
- **Codebase:** C#/.NET, with native components and Git submodules.
- **Maturity:** Experimental. Bugs and incomplete behavior are expected.
- **Downloads:** There are currently no prebuilt releases published in this repository. Check [Releases](https://github.com/francog202020/VoidFunkin/releases) for future builds.

Some of the inherited application and build files still use the name **Voidstrap**. For example, the Linux build currently produces an executable named `Voidstrap`; this is inherited naming from the upstream project.

## Building from source

These instructions describe a Linux x64 build.

### Requirements

- Git
- The .NET SDK version specified in [`global.json`](global.json). The repository currently pins **.NET SDK 11.0.100-rc.1** and allows prerelease SDKs.
- Rust and Cargo for the native components
- A C/C++ build toolchain (for example, GCC and Make)
- A Linux desktop session
- The repository's Git submodules

On Debian or Ubuntu, the common native build tools can be installed with:

```bash
sudo apt-get update
sudo apt-get install build-essential
```

Install the .NET SDK and Rust using their official installation instructions:
- [.NET](https://dotnet.microsoft.com/download)
- [Rust](https://www.rust-lang.org/tools/install)

### Clone the repository

Clone with submodules enabled:

```bash
git clone --recurse-submodules https://github.com/francog202020/VoidFunkin.git
cd VoidFunkin
```

If you already cloned the repository without submodules, initialize them with:

```bash
git submodule update --init --recursive
```

### Build a Linux version

From the repository root, run:

```bash
bash ./build-linux.sh
```

The script checks for the required tools, initializes Git submodules, and publishes a self-contained Linux x64 build to `PublishedBuilds/Linux-x64`.

You can also choose the target architecture and build configuration:

```bash
bash ./build-linux.sh linux-arm64 Release
bash ./build-linux.sh linux-x64 Debug
```

Supported runtime IDs are `linux-x64` and `linux-arm64`. The published executable should be at `PublishedBuilds/<runtime-id>/Voidstrap`; run it with:

```bash
./PublishedBuilds/linux-x64/Voidstrap
```

## Linux compatibility notes

Linux window management depends on the desktop environment and compositor. Parts of the current window-control implementation use X11 APIs, so behavior can differ between X11, XWayland, and native Wayland sessions.

If a window-control feature does not work in your session, include your desktop environment, session type (X11 or Wayland), and relevant logs when reporting the problem.

## Contributing and bug reports

Bug reports, fixes, and improvements are welcome. Since this is an experimental fork, please include enough information to reproduce a problem:

- Your Linux distribution and desktop environment
- Whether your session is X11 or Wayland
- The steps that lead to the issue
- Relevant application logs or error messages

Please keep feedback constructive. The project is still a work in progress.

## Credits and project origins

VoidFunkin stands on the work of other open-source projects:

- **[Voidstrap](https://github.com/KloBraticc/Voidstrap)** — the project this fork is based on.
- **[Funkstrap](https://github.com/DawndreamerStudios/funkstrap)** — inspiration for the window movement and related behavior.
- **[Corestrap](https://github.com/selvoxel/corestrap)** — part of the upstream project's ancestry.

Please visit and support the original projects and their maintainers.

## License

VoidFunkin is based on Voidstrap. See the repository's [LICENSE](LICENSE) and the accompanying license and third-party notice files for the terms that apply to the code and bundled components. Third-party components retain their respective licenses.
