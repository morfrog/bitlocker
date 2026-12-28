# BitLocker Manager

A small Windows app that lists your BitLocker drives, and unlocks or locks several at once.

## What it does

- Lists each drive's size, status, whether Windows unlocks it automatically, and whether it has a password. Click a column to sort by it, or use its filter button.
- Unlocks every locked drive you select, using a password or a 48-digit recovery key. **Ctrl+L** selects all locked drives.
- Locks drives. It never forces a drive closed while files are open.
- Turns off auto-unlock, so a drive stays locked after a restart until you unlock it. Windows Home can't do this, so there the app locks the drive each time Windows starts instead.
- Sets a password on a drive that has none. On Windows Home, the password works in this app only. See [how to make a password-protected drive on Windows Home](#making-a-password-protected-drive-on-windows-home).
- Works in English, German, French, Spanish, Italian, Brazilian Portuguese, Japanese and Simplified Chinese. It uses the same language as Windows unless you choose another in **Settings**.

> **Save your recovery keys first.** Without a password or recovery key, a locked drive can't be opened again. Windows often saves recovery keys to your [Microsoft account](https://account.microsoft.com/devices/recoverykey).

## Installing it

Run `BitLockerManager.msi`. It asks how the app should run:

- **Service and app** (recommended): a background service does the work. The app doesn't need administrator rights.
- **Standalone app**: there is no service, and the app asks for administrator rights every time you open it.

To switch later, uninstall it and run the installer again. On Windows Home, you will then need to set your drives' passwords again, so keep their recovery keys.

The last page can open the app for you.

Uninstalling the app turns off **Run at startup**, and drives are no longer locked when Windows starts. It keeps passwords that work in this app only, in case you install it again. To delete those too, remove each one first, as described in [Passwords on Windows Home](#passwords-on-windows-home), or delete the folder named there.

You can also run the app without installing it. It offers to install the service, or to run standalone.

## Making a password-protected drive on Windows Home

Windows Home has no option to turn on BitLocker for a drive you choose. If its Device Encryption feature is on, though, Windows can encrypt a new partition on your internal drive by itself. This app can then lock that partition and open it with a password.

**The limit on Windows Home:** Windows opens the drive by itself every time it starts, and Home can't turn that off. The app can lock it again straight away, but it's open for a few seconds first. Windows Pro doesn't have this limit.

**1. Check that Device Encryption is on.** Open **Settings > Privacy & security > Device encryption**. If it isn't listed, either you aren't signed in as an administrator or this PC doesn't support it. Without it, these steps won't work. Turning it on also encrypts your Windows drive, so make sure you can find that drive's recovery key too.

**2. Make the partition.** Back up anything important first, as this changes your main drive.

1. Right-click the Start button and choose **Disk Management**.
2. Right-click your **C:** partition, choose **Shrink Volume**, and enter the size you want the new drive to be, in MB (10240 is 10 GB).
3. Right-click the new **Unallocated** space, choose **New Simple Volume**, and follow the steps. Use NTFS, and give it a drive letter.

**3. Wait for Windows to encrypt it.** Open this app and press **Refresh** until the new drive's status is **Unlocked**. **Encrypting** means it hasn't finished. If it stays at **Not encrypted**, restart Windows and look again. Don't put anything private on it until it's encrypted.

**4. Save its recovery key.** Each drive has its own. Find it in your [Microsoft account](https://account.microsoft.com/devices/recoverykey), and keep a copy somewhere other than this PC. **Set password** shows the key ID to look for.

**5. Set a password.** Select the drive, press the arrow beside **Lock**, and choose **Set password**. If you installed the service, enter the drive's recovery key too, to show that it's yours. Then test it: press **Lock**, and unlock the drive with the password.

**6. Turn off auto-unlock.** Select the drive, choose **Turn off auto-unlock** from the same menu, and follow the steps. Because Windows Home refuses this, the drive is locked each time Windows starts instead. The service does that by itself. A standalone app does it when you sign in, so it turns on **Run at startup** and **Run minimised** in **Settings**. The Auto-unlock column then shows **Locks at startup**. To undo it, choose **Stop locking at startup**.

**7. Restart, and check that the drive is locked.** Then open this app to unlock it. If a program was using the drive as Windows started, it stays open, and the app tells you so when you open it.

With a standalone app, the drive stays open until you sign in to Windows, and if someone else signs in first, they can open what's on it. The service locks it whoever signs in. If you run a standalone app without installing it, Windows asks for administrator rights each time it starts.

Windows still keeps its own key for the drive on your Windows drive. Locking at startup keeps people out in everyday use, but it isn't as strong as really turning auto-unlock off.

Once it's unlocked, the drive is open to anyone using the PC, and to any program, until you lock it. Don't install programs on it, or keep files there that Windows needs when it starts.

The password works in this app only. See [Passwords on Windows Home](#passwords-on-windows-home) for what that means and how it's protected.

## How passwords are handled

The last password that worked is kept in memory, encrypted, until the app closes, so it can unlock the next drive. It is never saved to disk.

While you aren't editing it, the password box holds a fake of the same length, so that software reading the box can't see the real one. The real password returns when you focus or edit the box, or press the eye button, and is swapped out again after five seconds without typing.

This doesn't protect against software running as administrator, or while you are typing. Anyone at the keyboard can press the eye button.

### Passwords on Windows Home

Windows Home can't add passwords to drives. Instead, the app reads the drive's recovery key from Windows, encrypts it with your password and this PC's security chip (TPM), and saves it on this PC. When you type the password, the app decrypts the recovery key and unlocks the drive with that.

- It only works in this app, on this PC. With a standalone app, it also only works from the same Windows account. File Explorer and other PCs still ask for the recovery key.
- **Keep the recovery key somewhere else too.** If you forget the password, reinstall Windows, or the TPM is reset, it's the only way in.
- The files are in `C:\ProgramData\BitLocker drives`, which only administrators can open. Files are named by recovery key ID.
- To remove a password, choose **Set password** and enter the drive's recovery key as the new password. The app then offers to delete the one it saved.
- A copy of a file is useless on another PC, even with the right password.
- Software running as administrator on this PC could still try to guess the password, so use a long one. Each guess needs 512 MB of memory and takes about a second.
- Changing the password doesn't affect old copies of the file. On this PC, those still open with the old password until the drive's recovery key is replaced.

The key is encrypted with AES-256 and authenticated with HMAC-SHA256. Both keys need the password, stretched with scrypt (N = 2^19, r = 8, p = 1) and a random salt, and a random secret encrypted by an RSA key that never leaves the TPM. If the TPM can't be used, nothing is saved.

## How the service is protected

The app talks to the service over a named pipe, which only works on this PC.

- Before sending anything, the app checks with Windows that the pipe belongs to the installed service.
- The service checks which program is calling. It must be the app in the install folder, which only administrators can change. If the service is signed, the app must have the same signature.
- The app must also answer a random challenge, using a secret the service makes each time it starts.
- Anyone signed in to this PC can use the app to list drives, lock them, unlock them with the right password or key, and turn off auto-unlock.
- Setting a password, or stopping a drive from locking at startup, needs the drive's recovery key or its current password. The service checks this itself. After a wrong one, it waits a second before trying another.
- Signed builds refuse to load libraries that don't have the same signature.

This doesn't stop software running as administrator. Software running as you could still tamper with the app while it's open, or see what you type.

## Building

You need Windows, Visual Studio with the .NET desktop workload, and the .NET Framework 4.8 targeting pack. Open `Bitlocker.sln` and build it.

To make the installer, you also need the .NET SDK. The first build downloads the WiX Toolset 5 from nuget.org.

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

This makes `installer\bin\BitLockerManager.msi`. To sign the programs, libraries and installer, add `-Certificate` with the thumbprint of a code signing certificate in your Windows certificate store. Add `-TimestampServer` with your certificate provider's address too, so the signatures outlast the certificate. Without a certificate nothing is signed, and Windows shows an unknown publisher.

To install a build without the MSI, run `BitlockerService.exe /install` as administrator, with the app's files beside it. `/uninstall` removes the service.

## Deploying it

Administrators can set both choices on the command line:

```powershell
msiexec /i BitLockerManager.msi /qn MODE=standalone RUNNOW=0
```

- `MODE` is `service` or `standalone`. If you leave it out, an upgrade keeps the earlier choice, and a new install uses the service.
- `RUNNOW` is `1` to open the app afterwards, or `0` not to. If you leave it out, the app opens unless the user unticks the box, but a silent install doesn't open it. It never opens when the system account installs it, as many deployment tools do.

To uninstall it and also delete the passwords that work in this app only:

```powershell
msiexec /x BitLockerManager.msi /qn DELETEPASSWORDS=1
```

A silent install must be started as an administrator. Running the same installer again won't change the mode: uninstall it first.

## Releasing it

Change the version in `Version.cs`. The app, service and installer all use it.

## Tests

Run them from Test Explorer in Visual Studio. They use fake drives, so they need no administrator rights and never touch your real ones. They briefly open windows off screen, so avoid typing while they run.

They don't cover the calls into Windows itself. Try changes to those on a drive with nothing important on it.

## Translating it

The text is in `bitlocker.lib/Languages`, with one file for each language. Notes for translators are in `en.resx`. The translations haven't been checked by native speakers yet, so corrections are welcome.

To add a language, copy `en.resx`, name it after the language's code, such as `nl.resx`, translate the help into a file with the same name in `bitlocker/Help`, and add the code to `UserLanguage.Names`. The tests check that nothing is missing and that Alt letters don't clash.

The English help comes from this file, so change the translations in `bitlocker/Help` when you change it. The installer is only in English.

## Layout

| Folder | Contents |
|---|---|
| `bitlocker` | The app's windows |
| `bitlocker.service` | The Windows service |
| `bitlocker.lib` | Drive details, actions and error messages, used by both the service and a standalone app |
| `installer` | The MSI, and the script that builds and signs it |
| `BDEWrapper` | Calls to the Windows BitLocker provider. Based on [BDE Wrapper](BDEWrapper/Readme.txt), under the MIT License |
| `bitlocker.tests` | Tests |

## License

[MIT](LICENSE). `BDEWrapper` has [its own notice](BDEWrapper/Readme.txt), also MIT.
