# Snooker Club

Runs a snooker club: customers scan the QR code on a table and ask to play, staff approve, the timer runs,
staff stop the game and take payment at the counter.

| Folder | What it is |
| --- | --- |
| `backend` | .NET 10 API. Also serves the finished screens and creates its own database |
| `backend.Tests` | Automatic tests, run against a real SQL Server |
| `frontend` | Next.js screens for staff (`/`) and customers (`/table/?c=CODE`) |
| `docs/spec` | The original brief, requirements, flows and customer journey |

## Run it on the club PC

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js 22](https://nodejs.org) and SQL Server
(the free Express edition is enough).

1. Check `ConnectionStrings:DefaultConnection` in `backend/appsettings.json`. It expects a SQL Server instance called
   `MSSQLSERVER2019`. The app creates a **new** database, `SnookerClubManagement`; it never touches the old `SnookerClub` one.
   Do not put a password in that file. Use the `ConnectionStrings__DefaultConnection` environment variable instead.
2. Build the screens, and repeat this after every update:

   ```bash
   cd frontend
   npm ci
   npm run build
   ```

3. Start the app:

   ```bash
   cd backend
   dotnet run -c Release
   ```

4. Open <http://localhost:5000> **on that PC** and create the first account (SuperAdmin). Other computers cannot do this step.
5. Add a rate and your tables under *Tables & rates*, then fill in *Club settings*.

### Letting customers' phones in

Phones need a public `https` address that leads to port 5000 on the club PC. A tunnel such as Cloudflare Tunnel does this
without opening ports on the router. Run the tunnel program on the same PC, put its address in
*Club settings → Public web address*, and only then print the QR codes, because the address is inside every code.

Back up the `SnookerClubManagement` database regularly. All sessions, bills and payments are in it.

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
- [ ] Food and drink orders
- [ ] Waiting queue and reservations
- [ ] Members, KYC, discounts and stock
- [ ] Tournaments, loyalty points and reports

`frontend/components/upcoming` holds earlier screens for the unbuilt stages. They show sample data and are not connected.
