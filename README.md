# Snooker Club

Runs a snooker club: customers scan the QR code on a table and ask to play, staff approve, the timer runs,
staff stop the game and take payment at the counter.

| Folder | What it is |
| --- | --- |
| `backend` | .NET 10 API. Also serves the finished screens and creates its own database |
| `backend.Tests` | Automatic tests, run against a real SQL Server |
| `frontend` | Next.js screens for staff (`/`) and customers (`/table/?c=CODE`) |
| `club-pc` | Installs, updates and restores the app on the club PC |
| `docs/spec` | The original brief, requirements, flows and customer journey |

## Run it at the club

[club-pc/README.md](club-pc/README.md) explains, step by step, how to install the app on the club PC, give it a public web
address, keep backups and update it.

## Try it without installing anything

GitHub Codespaces gives you a temporary computer in the browser. Use it only for testing: its data goes when it is deleted.

1. On GitHub, switch to this branch and choose *Code → Codespaces → Create codespace*. The first time takes several minutes.
2. When the setup says "Ready", type this in the terminal and create the first account when asked:

   ```bash
   bash .devcontainer/start.sh
   ```

3. In the *Ports* tab, open the address of port 5000 and log in.
4. To scan QR codes with a phone, right-click port 5000 and choose *Port Visibility → Public*. Anyone with the address can
   then open the login page, so use a strong password and set it back to *Private* when you finish.

Delete the codespace on <https://github.com/codespaces> when you no longer need it.

## Develop

You need the .NET 10 SDK, Node.js 22 and SQL Server. The app creates its own database, `SnookerClubManagement`. Check the server
name in `backend/appsettings.json`, or set `ConnectionStrings__DefaultConnection`. Never put a password in that file.

Run `dotnet run` in `backend` and `npm run dev` in `frontend`, then open <http://localhost:3000>.
Set `API_URL` if the API is not at `http://localhost:5000`.

Database changes go in a new numbered file in `backend/Database`. Never edit one that has already been used:
each file is applied once, in order, when the app starts.

### Tests

The tests create temporary databases and delete them afterwards, so the login must be allowed to create databases:

```bash
export SNOOKER_TEST_SQL='Server=.\MSSQLSERVER2019;Trusted_Connection=True;TrustServerCertificate=True'
dotnet test backend.Tests
```

## What is built

- [x] Login, roles and permissions, live updates
- [x] A full visit: scan, request, approve, timer, stop, bill, payment, receipt
- [x] Each rate is by the minute or by the frame, decided in the setup; moving a game to a table with another rate asks first, then continues at that rate, and the customer is told
- [x] Food and drinks: menu, orders from the phone (also for people who are not playing) or through the staff, one bill with the game (no pictures yet)
- [x] One waiting list for the club (join by phone or through the staff, invitation with a time limit) and reservations taken by the staff
- [x] Members: registration, identity check with documents, plans with a fee and a discount, extra discounts with a reason. A phone can only say "I am a member"; the staff check it
- [x] Goods for sale and stock: what arrives, is sold, lost or counted. ID pictures are kept in the database, so they are in its backups
- [ ] Tournaments, schemes, vouchers, loyalty points and reports
