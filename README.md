# modterm

This is a GPU accelerated terminal emulator for Windows 11, running powershell, wsl, git-bash, cmd, etc.. It features VT emulation, truecolor, Kitty graphics, and a configurable glass-like UI built on WinUI and Win2D. It uses libghostty (`ghostty-vt`) for VT emulation and Windows ConPTY for pty support. It has an easy to use configuration and theming GUI launched from the context menu.

# Releases

[1.0](https://github.com/cjones234gh/modterm/releases/tag/v1.0) - Link to a binary installer, if you don't want to build from source.

# To Build from Source (IDE)

Clone this repo. The libghostty native library is restored from NuGet (`RoyalApps.RoyalTerminal.GhosttySharp.Native.Win64`).

Build modterm in Visual Studio with F5, or Cursor AI with F5. x64 is the supported architecture for libghostty.

# To Build from Source (command line):

powershell: `dotnet build .\modterm\modterm.csproj /property:Platform=x64`

git-bash: `dotnet build ./modterm/modterm.csproj /property:Platform=x64`

To launch:

powershell: `.\modterm\bin\x64\Debug\net8.0-windows10.0.19041.0\modterm.exe`

git-bash: `./modterm/bin/x64/Debug/net8.0-windows10.0.19041.0/modterm.exe`
