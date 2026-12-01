# OLIVER Android Simulator

Windows desktop app (C# / WPF / .NET 8) that drives the **official Android Emulator**. It downloads and installs the Android SDK, Platform-Tools, Emulator and x86_64 system images from inside the app, manages virtual devices, installs APKs and exposes a safe ADB console.

## Run
1. Build via GitHub Actions (push, **Run workflow**, or publish a release) and download the `OLIVER-Android-Simulator` artifact, or build locally:
   `dotnet publish OliverAndroidSimulator.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish`
2. Start `OLIVER Android Simulator.exe` -> **SDK Setup** -> **Auto Setup**. It installs Java 17 (only if none is found), command-line tools, Platform-Tools, Emulator and a compatible image into `%LocalAppData%\Android\Sdk` (no admin rights needed).
3. **Virtual Devices** -> create a phone -> **Start**.

## Requirements
Windows 10/11 x64, CPU virtualization enabled (BIOS/UEFI) and Windows Hypervisor Platform enabled. OLIVER only diagnoses this (Virtualization page); it never changes BIOS settings.

## Layout
`Views/` XAML UI · `ViewModels/` MVVM logic · `Models/` data · `Services/` SDK, AVD, Emulator, ADB, virtualization · `Helpers/` commands, process utils · `Assets/Styles.xaml` neon dark theme.
Settings: `%AppData%\OLIVER\settings.json` · Logs: `%AppData%\OLIVER\logs\oliver.log`.
