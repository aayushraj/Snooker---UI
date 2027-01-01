# Flows

## Customer visit
```mermaid
flowchart TD
    A[Customer arrives] --> B{What do they want?}
    B -->|Play| C{Has a reservation?}
    B -->|Food or retail only| O[Create order without session]
    C -->|Yes| D[Confirm caller]
    C -->|No| E{Table free?}
    E -->|No| W[Customer waits]
    W -->|Orders food| O
    W -->|Table is free| F
    E -->|Yes| F{Gives details?}
    F -->|No| G[Use Walk-in Customer]
    F -->|Yes| H[Find or create customer]
    H --> I{Wants membership?}
    I -->|No| J[WalkIn plan]
    I -->|Yes| K[KYC, then assign plan]
    G --> S
    J --> S
    K --> S
    D --> S[Confirm and start session]
    S --> P[Playing: orders can be added]
    P --> T[Confirm and stop session]
    S -->|Started by mistake| X[Cancel with reason: no table charge]
    T --> V[Invoice]
    O --> V
    V --> Y[Payment and printed bill]
    Y --> Z[Update points, schemes and achievements]
```

## Session status
```mermaid
stateDiagram-v2
    [*] --> Running: start confirmed
    Running --> Stopped: stop confirmed, charge fixed
    Running --> Cancelled: reason given
    Stopped --> Completed: invoice paid
    Completed --> [*]
    Cancelled --> [*]
```
The table is free as soon as the session is Stopped, so the next customer does not wait for payment.

## Bill calculation
1. Table charge:
   - Minimum by time: `max(played minutes, minimum minutes) x rate per minute`
   - Minimum by amount: `max(played minutes x rate per minute, minimum amount)`
2. Add food, drink and retail lines.
3. Work out discounts per line: plan default, schemes, then vouchers. Save each in InvoiceDiscounts.
4. A line's discount can never exceed the line total.
5. Add tax and round off. The rules are open questions in build-order.md.

## Who can manage whom
```mermaid
flowchart TD
    SA[SuperAdmin: everything] --> AD[Admin: everything, configures roles]
    AD --> OW[Owner: application modules, procurement, creates staff]
    OW --> ST[Staff: permissions given to them]
```
A user can only create or edit users whose role ranks below their own.

## Main entities
```mermaid
erDiagram
    Users ||--o{ UserRoles : has
    Roles ||--o{ UserRoles : "given to"
    Roles ||--o{ RolePermissions : grants
    Permissions ||--o{ RolePermissions : "in"
    MembershipGroups ||--o{ MembershipPlans : contains
    MembershipPlans ||--o{ PlanSchemes : carries
    Schemes ||--o{ PlanSchemes : "used in"
    Schemes ||--o{ SchemeAssignments : "given directly"
    Customers ||--o{ CustomerMemberships : holds
    MembershipPlans ||--o{ CustomerMemberships : "taken as"
    Customers ||--o{ CustomerDocuments : "KYC"
    SnookerTables ||--o{ TableReservations : "booked by"
    TableReservations ||--o| TableSessions : becomes
    SnookerTables ||--o{ TableSessions : hosts
    Customers ||--o{ TableSessions : pays
    TableSessions |o--o{ Orders : "may have"
    Customers ||--o{ Orders : places
    Orders ||--|{ OrderItems : contains
    Items ||--o{ OrderItems : "sold as"
    Items ||--o{ StockTransactions : "moves in"
    Suppliers ||--o{ PurchaseOrders : supplies
    PurchaseOrders ||--|{ PurchaseOrderItems : contains
    Customers ||--o{ Invoices : receives
    Invoices ||--|{ InvoiceLines : contains
    InvoiceLines ||--o{ InvoiceDiscounts : explains
    Invoices ||--o{ Payments : "paid by"
    Tournaments ||--o{ TournamentParticipants : enters
    Tournaments ||--o{ TournamentMatches : schedules
```
