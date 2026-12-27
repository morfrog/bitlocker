# BitLocker drives

A small Windows app that lists your BitLocker drives, and unlocks or locks several at once.

## What it does

- Lists each drive's size, status, whether Windows unlocks it automatically, and whether it has a password. Click a column to sort by it, or use its filter button.
- Unlocks every locked drive you select, using a password or a 48-digit recovery key. **Ctrl+L** selects all locked drives.
- Locks drives. It never forces a drive closed while files are open.
- Turns off auto-unlock, so a drive stays locked after a restart until you unlock it.
- Sets a password on a drive that has none. Windows Home can't do this.

> **Save your recovery keys first.** Without a password or recovery key, a locked drive can't be opened again. Windows often saves recovery keys to your [Microsoft account](https://account.microsoft.com/devices/recoverykey).

## How passwords are handled

The last password that worked is kept in memory, encrypted, until the app closes, so it can unlock the next drive. It is never saved to disk.

While you aren't editing it, the password box holds a fake of the same length, so that software reading the box can't see the real one. The real password returns when you focus or edit the box, or press the eye button, and is swapped out again after five seconds without typing.

This doesn't protect against software running as administrator, or while you are typing. Anyone at the keyboard can press the eye button.

## Building

You need Windows, Visual Studio with the .NET desktop workload, and the .NET Framework 4.8 targeting pack. Open `Bitlocker.sln` and build it. The app asks for administrator rights, which Windows requires for managing BitLocker.

## Tests

Run them from Test Explorer in Visual Studio. They use fake drives, so they need no administrator rights and never touch your real ones. They briefly open windows off screen, so avoid typing while they run.

They don't cover the calls into Windows itself. Try changes to those on a drive with nothing important on it.

## Layout

| Folder | Contents |
|---|---|
| `bitlocker` | The app's windows |
| `bitlocker.lib` | Drive details, actions and error messages |
| `BDEWrapper` | Calls to the Windows BitLocker provider. Based on [BDE Wrapper](BDEWrapper/Readme.txt), under the MIT License |
| `bitlocker.tests` | Tests |
