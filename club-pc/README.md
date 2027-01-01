# Put the app on the club PC and online

The app and its database run on the club PC. Cloudflare Tunnel gives them a public web address, without opening
anything on the router. Customers can use their own mobile data or the club Wi-Fi.

The PC needs Windows 10 or 11 and must stay on while the club is open.

## 1. Install three free programs

| Program | Notes |
| --- | --- |
| [SQL Server Express](https://www.microsoft.com/sql-server/sql-server-downloads) | Choose *Express*, then *Basic*. Skip this if the PC already has SQL Server |
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | Choose *SDK*, Windows, x64 |
| [Node.js](https://nodejs.org) | The *LTS* version |

## 2. Install the app

1. On GitHub, open the branch you want, choose *Code → Download ZIP*, and extract it, for example to `C:\snooker`.
2. Right-click the Start button and choose *Terminal (Admin)* or *Windows PowerShell (Admin)*.
3. Go to the extracted folder, the one that contains `club-pc`:

   ```powershell
   cd C:\snooker
   ```

4. Run the setup:

   ```powershell
   powershell -ExecutionPolicy Bypass -File club-pc\setup.ps1
   ```

   If it says the PC has more than one SQL Server, run it again with the name to use, for example
   `-SqlInstance SQLEXPRESS` at the end.

5. The browser opens <http://localhost:5000>. Create the first account there. Use a long password: the login page will be
   on the internet.

The setup makes the app start together with Windows, lets only this PC reach it directly, and turns off sleep while the PC is
plugged in.

## 3. Get a web address

1. Create a free account at [Cloudflare](https://dash.cloudflare.com) and buy a domain there, or move the DNS of one you have.
2. In the Cloudflare dashboard, open *Networking → Tunnels* and create a tunnel. Choose Windows.
3. Cloudflare shows a command that installs its program and one that ends in a long code. Run both in the admin window on the club PC.
   The long code is a secret: anyone who has it can pretend to be your club PC.
4. In the tunnel, choose *Add route → Published application*:
   - Hostname: for example `play` and your domain
   - Service: `http://localhost:5000`
5. Turn off the Wi-Fi on your phone and open `https://play.your-domain.com`. You should see the login page.
6. Log in, open *Club settings*, and put that address in *Public web address*.
7. Only now print the QR codes under *Tables & rates*. The address is inside every code.

Staff can use the same address on their own phones and tablets.

## 4. Keep a second copy of the backups

While it runs, the app saves a backup to `C:\SnookerClubBackups` every 4 hours and keeps them for 30 days. If the disk breaks or
the PC is stolen, those are gone too, so give it a second place, such as a USB drive or a OneDrive folder:

```powershell
powershell -ExecutionPolicy Bypass -File club-pc\setup.ps1 -CopyBackupsTo "D:\SnookerBackups"
```

The *Dashboard* shows a warning when a backup or the second copy fails. Backups contain customers' names, so keep them private.

## Update the app

Download and extract the new ZIP and run `setup.ps1` again, when nobody is playing. It remembers your choices, saves a backup
and keeps all data. Customers are cut off for about a minute at the end.

## Put a backup back

This removes everything recorded after that backup. The present data is saved first. On a new PC, do steps 1 and 2 before this.

```powershell
powershell -ExecutionPolicy Bypass -File club-pc\restore.ps1 "D:\SnookerBackups\SnookerClub-20270101-130000.bak"
```

## When something is wrong

| Problem | What to do |
| --- | --- |
| The app does not open on the PC | Restart the PC and wait three minutes. Still wrong: *Event Viewer → Windows Logs → Application*, newest red lines |
| It opens on the PC but not on phones | Check the internet, then the tunnel's status in the Cloudflare dashboard |
| No internet | Staff can keep working on the PC at <http://localhost:5000> |
