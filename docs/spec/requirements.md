# Requirements

Taken from the owner's brief (`original-brief.txt`). "User" means the staff member at the counter.

## Customers and KYC
- A customer may refuse to give details. Use the shared Walk-in Customer record.
- Every customer is on a plan. Walk-ins are on the WalkIn plan, with a default discount of 0.
- Full KYC is required for membership plans: personal details, contact, addresses, ID documents, verification status.

## Tables and sessions
- Starting a session asks for confirmation, then assigns the table and starts the timer.
- Admin sets a minimum per rate, by **time** or by **amount**. The customer pays at least that minimum.
- Stopping a session asks for confirmation, fixes the time, and opens the invoice.
- A session started by mistake can be cancelled. A reason is mandatory and nothing is billed for the table.
- A table has only one running session at a time.
- The rate is copied to the session at the start. Later rate changes do not affect it.

## Reservations
- Customers reserve by phone if the table is free for that time. The user selects the customer or creates one.
- On arrival the user confirms the caller and starts the session from the reservation.

## Food, drink and retail
- A customer can order while playing, while waiting for a table, or without playing at all.
- Waiting customers can pay for their order and leave.
- The club sells apparel, cues, accessories and other merchandise from stock.
- Table time, food and retail can go on one invoice.

## Plans and schemes
- A plan has one default discount (percent or flat) and may carry extra schemes. Admin sets how many.
- Plans expire. Plans belong to groups, such as Customer and Employee.
- A scheme can target customers, employees, roles or plans.
- A scheme can give a discount, voucher, points, ticket or bonus.
- A scheme can trigger after a number of sessions played, so the system tracks play history.
- Schemes apply to table charges by default. Admin can create schemes for food or retail.

## Users and roles
- Order of rank: SuperAdmin, Admin, Owner, Staff.
- SuperAdmin and Admin have every permission by default.
- Owner gets application permissions only. An owner can create staff, but not administrators.
- Admin configures roles and can give that right to other users.

## Procurement and stock
- The owner buys tables, cues, chairs, furniture and goods for sale, and adds them to stock.
- Users link stock to the related modules. Selling an item reduces stock.

## Competition
- Two-player duels and player achievements.
- Loyalty points.
- Tournaments with existing or new customers. The system makes the fixtures and moves winners forward to quarter-final, semi-final and final.
