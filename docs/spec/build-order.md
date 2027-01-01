# Build order

Each phase ends with something that works. Finish one before starting the next.

- [ ] **1. Foundation.** Solution, connection factory, BaseEntity, repositories, error handling, logging, login, roles and permissions, first-run SuperAdmin, Electron shell.
      Done when: each role logs in and sees only what it may; an owner cannot create an admin.
- [ ] **2. Tables, sessions and billing.** Table and rate setup, live table board, start / stop / cancel, walk-in customer, invoice, payment, printed bill.
      Done when: a walk-in plays, pays and gets a bill; the minimum charge works both ways; a cancelled session bills nothing.
- [ ] **3. Customers, KYC and reservations.** Full KYC, document upload, verification, phone reservations.
      Done when: overlapping reservations are refused; a reservation becomes a session.
- [ ] **4. Food, drink, retail and stock.** Items, orders with or without a session, suppliers, purchase orders, stock.
      Done when: a waiting customer can order and pay; table and food appear on one bill; stock matches sales.
- [ ] **5. Memberships and schemes.** Plans, default discounts, schemes, vouchers, points, expiry, employee plans.
      Done when: every discount on a bill can be traced to its source.
- [ ] **6. Duels, achievements and tournaments.** Fixtures, byes, winners moving forward.
      Done when: a knockout with an odd number of players runs to a winner.
- [ ] **7. Reports, backup and installer.** Daily sales, table usage, dues, stock, automatic database backup, Windows installer.

## Open questions for the owner
Ask before building the phase shown.

| Phase | Question |
|---|---|
| 1 | One counter PC, or several on the same network? |
| 2 | Is the club VAT-registered? If yes, do prices include VAT? |
| 2 | Are there invoice rules from the tax office to follow? Confirm with the accountant. |
| 2 | Is time charged per minute, or rounded up to a block such as 5 or 15 minutes? |
| 2 | What are the real rates and minimums for each table? |
| 2 | Can a customer owe money, or must the bill be paid in full? |
| 2 | Is the bill printed on a thermal printer? What paper width? |
| 3 | Does a reservation need an advance payment? |
| 4 | If a session is cancelled after food was ordered, is the food still billed? (Assumed: yes) |
| 5 | Do a plan discount, a scheme and a voucher add together, or does only the best one apply? |
| 5 | What are the real plans, fees and discounts? |
| 5 | How are points earned, and what is a point worth? |

## Changed from the chat version
- .NET 8 became .NET 10. Microsoft ended .NET 8 support on 10 November 2026.
- Deleted is Status 0 on every table. Before, it was 5, 6 or 7 depending on the table.
- Orders no longer need a session. Before, a waiting customer could not order food.
- Food orders and retail sales share one Orders table and one Items list.
- Invoices have lines, so one bill can hold table time, food and retail.
- Tournament players can be empty until the earlier round is decided. Before, later rounds could not be created.
- Redis and AutoMapper are left out. One club does not need a cache server, and mapping by hand is short.
- Sample plans, prices and club details that Claude made up are removed.
