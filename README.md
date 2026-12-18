![GitHub Release Downloads](https://img.shields.io/github/downloads/JDawgTechie/RemindDesk/total?color=a855f7&labelColor=1e293b)

# RemindDesk

RemindDesk is a Windows app for setting one-time and recurring reminders for appointments, tasks, and everyday events.

![RemindDesk showing a list of sample reminders and the details for a selected appointment](docs/images/reminddesk.png)

*Example reminders and the details for a selected appointment.*

## Download

Download the Windows ZIP from the [latest release](https://github.com/JDawgTechie/RemindDesk/releases/latest). Extract it to a folder you want to keep, then open `RemindDesk.exe`. It uses [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) or later. Use `SHA256SUMS.txt` from the release to verify the ZIP.

## Usage

1. Click **New Reminder** and enter a title. Add details if you need them.
2. In **When**, type a phrase like `tomorrow at three thirty PM` or `next Friday at 9 AM`. Check the date and time shown below the field, or use **Pick Date/Time** to select them.
3. Choose whether the reminder repeats and when you want to be notified. Click **Save**.
4. When a reminder appears, choose **Snooze** to be reminded later or **Dismiss** to clear the current alert. Select a reminder in the main window to edit or delete it.

**Dictate a reminder time**

Click **When** and say the day and time in your own words. You can include how often it repeats by saying something like “tomorrow at three thirty PM weekly” or “April 14th at nine AM annual.” Check the date, time, and repeat setting before saving.

For speech-to-text, I highly recommend [Handy](https://github.com/cjpais/Handy). You can also press **Windows + H** to start [Windows voice typing](https://support.microsoft.com/en-us/accessibility/windows/use-voice-typing-to-talk-instead-of-type-on-your-pc).

RemindDesk stays in the Windows notification area when you close its window. Open it again from the tray icon. You can change whether it starts with Windows in **Settings**.

## Requirements

### Requirements to run the application

- Windows 10 or Windows 11.
- [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) or later. Windows includes it on [supported versions](https://learn.microsoft.com/en-us/dotnet/framework/get-started/system-requirements#client-operating-systems).

### Requirements to build the application

- Windows with Visual Studio and the **.NET desktop development** workload.
- The **.NET Framework 4.8 targeting pack**, available in the Visual Studio Installer or the [.NET Framework 4.8 Developer Pack](https://dotnet.microsoft.com/download/dotnet-framework/net48).

## Build from source

On Windows, install Visual Studio with the .NET desktop development workload and the .NET Framework 4.8 targeting pack. Open `RemindDesk.sln` and build in Release configuration. The executable appears in `RemindDesk/bin/Release`.

## Licenses

[MIT License](LICENSE)
