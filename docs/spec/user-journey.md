# Snooker Club Management System
## User Journey Specification

**Document purpose:** Define the end-to-end journeys and interactions of customers, front-desk staff, employees, owners and administrators in the customer-driven, QR-enabled Snooker Club Management System. This document focuses on how the system is used and how business workflows progress. Separate documents will define the overall system requirements/architecture and the UI/UX design in detail.

**Instruction to Claude:** Treat this document as the user-journey and workflow specification. First inspect the existing project and understand its current functionality. Map the journeys below against the existing implementation, identify missing or conflicting workflows, and report your findings. Do not begin implementation or make assumptions about detailed UI design; those will be covered in separate documents.

---

# 1. Product Direction

The system is evolving from a staff-operated snooker management application into a **customer-driven snooker club platform**.

Previously, front-desk staff performed most actions: assigning tables, starting sessions, stopping sessions, adding orders and preparing bills.

The new experience introduces a customer-facing web interface. Customers scan a QR code attached to a table and use their mobile browser to request a session, join a queue, order food and beverages, monitor their session and review their bill.

Staff continue to supervise and manage operations through a separate operational interface. Owners and administrators retain management, configuration and reporting capabilities.

The frontend must support three main experiences:

1. **Customer interface:** Mobile-first, simple, fast and designed for customers using their own phones.
2. **Staff/front-desk interface:** Desktop/tablet-oriented operational workspace for managing live club activity.
3. **Owner/administrator interface:** Management, configuration, reporting and business administration.

These interfaces should feel like parts of one coherent product, not unrelated applications.

# 2. Core Experience and User Journey

## 2.1 Customer arrives and scans a table QR code

1. Each snooker table has a unique QR code.
2. The customer scans the QR code using their phone.
3. The browser opens the customer-facing web application at a route associated with that table.
4. The screen identifies the table and displays its current status.
5. The customer can request to play if the table is available, or join the waiting queue if it is occupied.
6. The customer can continue as a walk-in customer or identify themselves as an existing member, according to the club's configured policy.
7. The request appears on the staff dashboard.
8. The session is activated according to the configured operating mode:
   - Automatic activation after validation.
   - Staff approval required.
   - Hybrid activation, with automatic handling for eligible requests and staff review for exceptions.
9. Only after successful activation does the server-side session timer begin.
10. The customer's screen changes to the active-session view.

**Important:** Scanning a QR code must never start a session by itself. The customer must explicitly request a session, and the request must be validated and activated.

## 2.2 Customer is unable to play immediately

If the table is occupied:

1. The customer sees that the table is occupied.
2. The screen displays the option to join the queue.
3. The customer confirms the queue request.
4. The system displays their queue position and, if available, an estimated waiting time.
5. The customer can view queue status and cancel their request.
6. When their turn approaches, the system sends an in-browser notification or displays an appropriate notification in the customer interface.
7. When invited, the customer must claim the table within the configured time window.
8. If they do not claim it, the queue can move to the next eligible customer.

The interface must clearly distinguish between being in a queue, receiving an invitation and having an active session.

## 2.3 Customer plays and orders items

During an active session, the customer can:

- View the table number.
- View the session start time.
- See a live elapsed-time display.
- View the applicable playing rate and minimum charge.
- See the estimated playing charge.
- Browse food and beverage categories.
- Add products to a cart.
- Submit orders.
- Track order status.
- View items added to the bill.
- View applicable discounts and estimated totals.
- Request assistance.
- Request session termination.

The displayed bill is an estimate until the session is closed and the final server-side calculation is completed.

## 2.4 Customer requests to stop playing

1. The customer selects **Request to End Session**.
2. The interface displays a confirmation dialog.
3. The request is sent to the backend.
4. The customer sees a clear status such as **Waiting for staff confirmation**.
5. Staff confirm termination, or the configured automatic policy handles it.
6. The server records the actual end timestamp.
7. The final bill is calculated.
8. The customer sees the final invoice and payment status.
9. The session is closed after the required billing/payment workflow is completed.

The customer must not be able to directly edit the timer, end timestamp, prices, discounts or payment status.

# 3. Customer Journey: Customer-Facing Experience

## 3.1 Design principles

- Mobile-first and responsive.
- No application installation required.
- Clear and minimal navigation.
- Large, touch-friendly controls.
- Fast loading on ordinary mobile connections.
- Clear status labels and feedback.
- Avoid requiring account creation for ordinary walk-in use.
- Do not expose staff-only or administrative functionality.
- Support small screens without horizontal scrolling.

The customer should be able to understand the next available action immediately.

## 3.2 Customer screens

### A. Table landing screen

Display:

- Club identity and branding.
- Table number/name.
- Current table status.
- Applicable basic playing-rate information, if configured for public display.
- Primary action based on table status.

Possible actions:

- **Request to Play** when available.
- **Join Queue** when occupied.
- **View Queue Status** if the customer already has an active queue entry.
- **View Reservation** when the table is reserved and the customer has a valid reservation.
- **Ask Staff for Help** where appropriate.

Do not show controls that are invalid for the current table state.

### B. Customer identification screen or step

Support:

- Continue as walk-in.
- Identify as an existing member.
- Optional phone number or membership lookup, according to the club's rules.
- Minimal information collection.

Do not force full KYC during an ordinary walk-in session. Membership enrollment and KYC can be handled separately where required.

### C. Session request and waiting screen

Display:

- Selected table.
- Request status.
- Clear explanation of whether approval is pending.
- Cancel request action, if cancellation is permitted.
- Instructions for the customer.

### D. Queue screen

Display:

- Table number.
- Current queue position.
- Number of customers ahead.
- Estimated waiting time, only if supplied by the backend.
- Queue status.
- Cancel queue action.
- Claim-table action when invited.
- Claim deadline/countdown when supplied by the backend.

Do not fabricate waiting-time estimates in the frontend.

### E. Active session screen

This is the primary customer screen while playing.

Display:

- Table number.
- Session status.
- Elapsed playing time.
- Session start time.
- Current playing rate.
- Minimum charge information.
- Estimated playing charge.
- Food and beverage orders.
- Estimated bill total.
- Membership/discount information when applicable.

Actions:

- Browse menu.
- View cart.
- Place an order.
- Track orders.
- Request assistance.
- Request to end session.

The timer must be based on backend timestamps. The frontend may update the display every second, but must not be the source of truth for session duration or billing.

### F. Food and beverage menu

Include:

- Product categories.
- Product images where available.
- Product name and description.
- Price.
- Availability.
- Variants or add-ons where supported.
- Quantity controls.
- Special instructions.
- Add-to-cart action.

Unavailable products must not be orderable.

### G. Cart and order confirmation

Display:

- Selected products.
- Quantities.
- Unit prices.
- Subtotals.
- Applicable discounts, where known.
- Order notes.
- Total.

Before submission, allow the customer to review the order. After submission, show a clear confirmation and order reference/status.

### H. Order tracking

Show each order and its current status:

- Pending.
- Accepted.
- Preparing.
- Ready.
- Served.
- Cancelled.

Use real-time updates where available. Do not imply an order has been accepted or served before the backend confirms it.

### I. Bill and invoice screen

Before session closure, show an estimated bill with a clear **Estimate** label.

After session closure, show the final invoice with:

- Table/session charges.
- Food and beverage items.
- Merchandise, if included in the transaction.
- Discounts and promotions.
- Taxes/service charges, if configured.
- Total payable.
- Payment status.
- Payment method when available.
- Invoice reference.

Do not treat a customer viewing an invoice as proof of payment.

# 4. Staff and Front-Desk Journey

The staff interface should provide a real-time operational view of the club.

## 4.1 Front-desk dashboard

Create a clear overview of:

- Available tables.
- Occupied tables.
- Reserved tables.
- Tables awaiting activation.
- Pending session requests.
- Active sessions.
- Stop requests.
- Waiting queues.
- Pending food orders.
- Bills awaiting payment.

Use a visual table layout or table cards so staff can understand club status quickly.

Each table card should show:

- Table number.
- Current status.
- Customer/member name or walk-in reference, if available and appropriate.
- Session elapsed time when active.
- Queue count when applicable.
- Relevant pending action.

## 4.2 Session request handling

Staff should be able to:

- Review a new customer request.
- See the table and customer information supplied.
- Approve or reject a request where approval is required.
- See the reason or validation status where relevant.
- Avoid accidentally activating the same table twice.

Show confirmation dialogs for consequential actions.

## 4.3 Active session management

Staff should be able to:

- View active sessions.
- Open session details.
- Monitor elapsed time and estimated charges.
- View orders linked to a session.
- Request or confirm session termination.
- Handle exceptions with proper authorization.
- Cancel an accidentally started session by providing a mandatory reason.

## 4.4 Queue management

Staff should be able to:

- View queues by table and/or a general waiting list.
- See customer queue positions.
- Invite the next customer.
- Reorder, skip or remove entries where authorized.
- See invitation and claim status.
- Handle expired invitations.
- View queue history.

Any staff override should be recorded by the backend and visible in an appropriate activity history.

## 4.5 Orders and billing

Staff should be able to:

- Receive new orders.
- Accept or reject orders.
- Update preparation and serving status.
- View orders associated with sessions.
- Open bills.
- Apply only authorized adjustments.
- Record payments.
- Complete transactions.
- Generate or reprint invoices.

# 5. Owner and Administrator Journey

Preserve and extend the existing administrative interface for:

- Club configuration.
- Table configuration and QR-code management.
- Playing rates and minimum charges.
- Session activation policy.
- Queue and invitation rules.
- Menu and product management.
- Membership plans.
- Promotions and schemes.
- Customer management and KYC.
- Reservations.
- Employees, roles and permissions.
- Inventory and procurement.
- Merchandise.
- Tournaments.
- Payments and billing configuration.
- Reporting and analytics.

Do not put all configuration controls into the customer or front-desk interfaces.

# 6. Table and Session UI States

The frontend must represent backend states consistently.

Suggested table/session states:

| State | Customer-facing presentation | Staff-facing presentation |
|---|---|---|
| Available | Table available; request to play | Available |
| Session Requested | Request submitted | New request |
| Pending Approval | Waiting for confirmation | Approval required |
| Active | Playing; live session screen | Active session |
| Stop Requested | Waiting for staff confirmation | Stop request |
| Billing Pending | Final bill being prepared or awaiting payment | Billing pending |
| Completed | Session completed; invoice available | Completed |
| Cancelled | Request/session cancelled with suitable message | Cancelled with reason |

The frontend must not invent state transitions. Follow backend state and permitted actions.

Use clear status labels and consistent visual treatment throughout the application.

# 7. Real-Time Frontend Behaviour

The system requires real-time updates for:

- Table availability.
- Session requests and approvals.
- Session activation and termination.
- Queue position and invitations.
- Order creation and order status.
- Bill updates.
- Staff notifications.

Use the existing real-time technology if the project already has one. Otherwise, inspect the backend architecture and recommend an appropriate integration before implementing.

Handle:

- Temporary connection loss.
- Reconnection.
- Stale data.
- Duplicate event delivery.
- Loading states.
- Failed actions.
- Pending requests.

Show a connection status where it materially affects the customer or staff experience.

After reconnecting, refresh authoritative state from the backend. Do not rely solely on missed real-time events.

# 8. Role-Based Access to Journeys

Keep navigation appropriate to each user type.

### Customer

A simple flow, not a large administrative navigation menu:

- Table/session.
- Menu/orders.
- Bill.
- Help.

### Staff

Suggested navigation:

- Dashboard.
- Tables.
- Sessions.
- Queues.
- Orders.
- Billing.
- Reservations.
- Customers, where permitted.

### Owner/Administrator

Suggested navigation:

- Overview.
- Operations.
- Customers and memberships.
- Products and POS.
- Promotions.
- Inventory and procurement.
- Tournaments.
- Employees and access.
- Reports.
- Settings.

Adapt this structure to the existing application rather than introducing duplicate or unnecessary navigation.

# 9. Journey Feedback and Interaction Principles

- Maintain a professional snooker-club identity.
- Use a consistent design system for typography, spacing, colors, buttons, forms, cards and dialogs.
- Use clear hierarchy and readable contrast.
- Use status colors consistently, but do not rely on color alone.
- Provide loading, empty, success, warning and error states.
- Confirm high-impact actions.
- Prevent accidental duplicate submissions by disabling or guarding actions while requests are processing.
- Provide useful validation messages.
- Make tables, queue positions and session information easy to scan.
- Use responsive layouts for mobile, tablet and desktop.
- Ensure keyboard accessibility for staff desktop workflows.
- Avoid decorative complexity that makes operational tasks slower.

Do not redesign every screen merely for visual novelty. Improve usability and consistency while retaining proven existing components.

# 10. Important UX and Security Boundaries

The frontend is not the authority for business-critical operations.

- The backend determines whether a table is available.
- The backend validates session requests.
- The backend starts and stops sessions.
- The backend calculates playing charges.
- The backend validates discounts.
- The backend controls queue allocation.
- The backend confirms order and payment status.
- The backend enforces user permissions.

The frontend should display authoritative results and provide only actions permitted for the current user and state.

Never expose secrets, privileged API credentials or administrative actions in customer-facing code.

QR routes must not allow a customer to impersonate another customer, access another session, alter table identity or bypass authorization.

# 11. Existing Features to Preserve

The new customer-facing experience must not remove the original business capabilities.

Preserve and integrate:

- Walk-in customers.
- Registered customers and KYC.
- Membership plans and expiry.
- Default membership discounts.
- Additional schemes and promotional benefits.
- Loyalty points and vouchers.
- Reservations.
- Table session billing.
- Food and beverage POS.
- Merchandise sales.
- Inventory and procurement.
- Employee benefits.
- Role hierarchy and configurable permissions.
- Tournament management and player tracking.
- Owner dashboards and reports.

Where the existing implementation has different terminology or a working workflow, document the differences before changing it.

# 12. Journey Implementation Phases

Implement the frontend in manageable increments.

## Phase 1: Repository Assessment and UX Plan

- Inspect the existing frontend.
- Identify routes, layouts, components and design system.
- Identify existing API and real-time integration.
- Map current screens to the new requirements.
- Identify missing screens and required changes.
- Produce a proposed route map and component plan.
- Identify backend dependencies and unresolved API contracts.

Do not start a broad redesign before completing this assessment.

## Phase 2: Customer QR Experience

- QR table landing page.
- Table status.
- Customer identification/guest continuation.
- Session request.
- Pending approval state.
- Active session screen.
- Responsive mobile navigation.

## Phase 3: Queue Experience

- Join queue.
- Queue status and position.
- Invitation.
- Claim table.
- Expired invitation and cancellation states.

## Phase 4: Customer Orders and Billing

- Menu browsing.
- Cart.
- Order submission.
- Order tracking.
- Estimated bill.
- Final invoice and payment status.

## Phase 5: Staff Operations

- Operational dashboard.
- Table status board.
- Session request handling.
- Active session monitoring.
- Stop requests.
- Queue management.
- Order management.
- Billing workflow.

## Phase 6: Owner and Administration

- Integrate or update existing management screens.
- Ensure settings control customer and staff behaviour.
- Preserve membership, promotions, inventory, tournament and reporting capabilities.

## Phase 7: Quality and Refinement

- Responsive testing.
- Accessibility.
- Error and loading states.
- Real-time reconnection.
- Permission-based UI.
- Cross-browser testing.
- End-to-end customer and staff journeys.

# 13. Required First Response from Claude

Before changing code, return:

1. Summary of the existing system and implemented workflows.
2. Customer journeys from QR scan through session completion and payment.
3. Staff journeys for requests, sessions, queues, orders and billing.
4. Owner and administrator journeys for configuration and oversight.
5. Table, session, queue, order and payment state transitions.
6. Existing functionality that can support each journey.
7. Missing capabilities and backend dependencies.
8. Gaps, assumptions, edge cases and questions requiring a business decision.
9. A phased implementation plan.
10. Risks to existing functionality.

Do not fabricate backend endpoints or claim an integration exists unless it is present in the repository. If an endpoint is missing, identify the required contract clearly.

After presenting the assessment, wait for approval before making broad architectural or UI changes.

---

# 14. Definition of Frontend Success

The first usable release should allow a real customer to:

1. Scan a table QR code.
2. See the correct table and its availability.
3. Request a session or join a queue.
4. See request/approval status.
5. Enter an active session once activated.
6. See a live timer and estimated charges.
7. Order food or beverages.
8. Track their order.
9. Request to end the session.
10. See the final invoice and payment status.

At the same time, staff must be able to monitor and manage these actions through the operational dashboard.

The customer experience must be genuinely usable on a mobile phone, and the staff experience must remain efficient for day-to-day club operations.

**Final instruction:** This document defines user journeys and business workflows, not the complete system architecture or final UI/UX specification. Work with the existing project, inspect first, identify gaps and preserve working functionality. Do not use mock data to disguise missing backend functionality in a production workflow. Detailed system requirements, architecture and UI/UX will be documented separately.
