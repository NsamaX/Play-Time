# PlayTime

A lightweight Windows tray app that tracks how many hours you spend in your programs. Runs quietly in the background, detects your installed apps automatically, and counts play time per day.

## Screenshots

![Screenshot](Screenshot.png)

## Features

- **Automatic Tracking**: Polls running processes every few seconds and accumulates time per day for each tracked program.
- **Accurate Process Matching**: Matches by full executable path, so different programs sharing an .exe name are never counted against each other.
- **App Discovery**: Scans the Start Menu to list installed programs — pick which ones to track with a click, or add any `.exe` manually.
- **System Tray**: Minimizes to the tray and keeps counting; single-instance, so re-launching just reopens the window.
- **Start with Windows**: Optional auto-start (registered under the current user's Run key), launching minimized.
- **Tamper-Resistant Data**: The data file is HMAC-signed; on a signature mismatch it keeps a backup and recovers your history instead of discarding it.
- **Native Dark UI**: Custom-drawn, DPI-aware WinForms interface with a dark title bar.

## Installation

1. **Clone the Repository**
   ```bash
   git clone https://github.com/NsamaX/Play-Time.git
   ```

2. **Prerequisites**
   - Windows 10 / 11
   - .NET Framework 4.8 (runtime ships with Windows; the Developer Pack is only needed to silence build-time targeting-pack warnings)

3. **Build**
   No Visual Studio required — build with the MSBuild bundled in the .NET Framework:
   ```bash
   "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe" PlayTime.csproj /t:Rebuild /p:Configuration=Release
   ```
   The output is written to `bin\Release\PlayTime.exe`.

4. **Run**
   ```bash
   bin\Release\PlayTime.exe
   ```
   Pass `/minimized` to start hidden in the tray (used by the Start-with-Windows option).

## License

This project is licensed under the **MIT License**.
