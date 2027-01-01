/* Snooker Club Management System - SQL Server schema
   Run on an EMPTY database, SQL Server 2019 or later.

   Conventions
   - Status: 0 = Deleted on every table. 1 = the normal starting state. Others are listed per table.
   - No physical deletes. Every read filters Status <> 0.
   - CreatedBy / ModifiedBy are Users.UserId.
   - Dates are UTC. The app converts to Asia/Kathmandu for display.
   - VARCHAR by default. Money is DECIMAL(12,2). */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

-- ============ 1. USERS, ROLES, PERMISSIONS ============

CREATE TABLE Users (
    UserId INT IDENTITY(1,1) PRIMARY KEY,
    Username VARCHAR(50) NOT NULL,
    PasswordHash VARCHAR(255) NULL, -- NULL = cannot log in (system user)
    FullName VARCHAR(100) NOT NULL,
    Mobile VARCHAR(20) NULL,
    Email VARCHAR(100) NULL,
    MustChangePassword BIT NOT NULL DEFAULT 1,
    FailedLoginCount TINYINT NOT NULL DEFAULT 0,
    LockedUntil DATETIME2(0) NULL,
    LastLoginDate DATETIME2(0) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Active, 2=Inactive, 3=Suspended
);

CREATE TABLE Roles (
    RoleId INT IDENTITY(1,1) PRIMARY KEY,
    RoleName VARCHAR(50) NOT NULL,
    HierarchyLevel TINYINT NOT NULL, -- lower = higher rank; a user manages only levels below their own
    IsSystemRole BIT NOT NULL DEFAULT 0,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE Permissions (
    PermissionId INT IDENTITY(1,1) PRIMARY KEY,
    PermissionCode VARCHAR(60) NOT NULL, -- e.g. SESSION.CANCEL
    Module VARCHAR(40) NOT NULL,
    Description VARCHAR(200) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE RolePermissions (
    RolePermissionId INT IDENTITY(1,1) PRIMARY KEY,
    RoleId INT NOT NULL REFERENCES Roles(RoleId),
    PermissionId INT NOT NULL REFERENCES Permissions(PermissionId),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE UserRoles (
    UserRoleId INT IDENTITY(1,1) PRIMARY KEY,
    UserId INT NOT NULL REFERENCES Users(UserId),
    RoleId INT NOT NULL REFERENCES Roles(RoleId),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE RefreshTokens (
    RefreshTokenId BIGINT IDENTITY(1,1) PRIMARY KEY,
    UserId INT NOT NULL REFERENCES Users(UserId),
    TokenHash CHAR(64) NOT NULL UNIQUE, -- SHA-256 of the token, never the token
    ExpiresAt DATETIME2(0) NOT NULL,
    RevokedAt DATETIME2(0) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME()
);

-- ============ 2. MEMBERSHIP PLANS AND SCHEMES ============

CREATE TABLE MembershipGroups (
    MembershipGroupId INT IDENTITY(1,1) PRIMARY KEY,
    GroupName VARCHAR(50) NOT NULL, -- Customer, Employee
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE MembershipPlans (
    PlanId INT IDENTITY(1,1) PRIMARY KEY,
    MembershipGroupId INT NOT NULL REFERENCES MembershipGroups(MembershipGroupId),
    PlanCode VARCHAR(20) NOT NULL,
    PlanName VARCHAR(100) NOT NULL,
    ValidityDays INT NULL, -- NULL = never expires
    Fee DECIMAL(12,2) NOT NULL DEFAULT 0 CHECK (Fee >= 0),
    DefaultDiscountType TINYINT NOT NULL DEFAULT 1 CHECK (DefaultDiscountType IN (1,2)), -- 1=Percent, 2=Flat
    DefaultDiscountValue DECIMAL(12,2) NOT NULL DEFAULT 0 CHECK (DefaultDiscountValue >= 0),
    MaxSchemes TINYINT NOT NULL DEFAULT 1, -- how many schemes admin may attach
    RequiresKyc BIT NOT NULL DEFAULT 1,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1,
    CHECK (DefaultDiscountType = 2 OR DefaultDiscountValue <= 100)
);

CREATE TABLE Schemes (
    SchemeId INT IDENTITY(1,1) PRIMARY KEY,
    SchemeCode VARCHAR(20) NOT NULL,
    SchemeName VARCHAR(100) NOT NULL,
    AppliesTo TINYINT NOT NULL DEFAULT 1 CHECK (AppliesTo IN (1,2,3,4)), -- 1=Table, 2=Food and drink, 3=Retail, 4=Whole bill
    TriggerType TINYINT NOT NULL DEFAULT 1 CHECK (TriggerType IN (1,2,3)), -- 1=Always, 2=Every N completed sessions, 3=Amount spent
    TriggerValue DECIMAL(12,2) NULL,
    RewardType TINYINT NOT NULL CHECK (RewardType IN (1,2,3,4,5)), -- 1=Percent off, 2=Flat off, 3=Voucher, 4=Loyalty points, 5=Ticket/bonus
    RewardValue DECIMAL(12,2) NOT NULL DEFAULT 0 CHECK (RewardValue >= 0),
    VoucherValidityDays INT NULL,
    StartDate DATETIME2(0) NULL,
    EndDate DATETIME2(0) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1,
    CHECK (TriggerType = 1 OR TriggerValue > 0),
    CHECK (RewardType <> 1 OR RewardValue <= 100)
);

CREATE TABLE PlanSchemes (
    PlanSchemeId INT IDENTITY(1,1) PRIMARY KEY,
    PlanId INT NOT NULL REFERENCES MembershipPlans(PlanId),
    SchemeId INT NOT NULL REFERENCES Schemes(SchemeId),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

-- ============ 3. CUSTOMERS AND KYC ============

CREATE TABLE Customers (
    CustomerId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerCode VARCHAR(20) NOT NULL,
    FullName VARCHAR(100) NOT NULL,
    Mobile VARCHAR(20) NULL, -- a walk-in may refuse to give it
    AlternateMobile VARCHAR(20) NULL,
    Email VARCHAR(100) NULL,
    DateOfBirth DATE NULL,
    Gender TINYINT NULL, -- 1=Male, 2=Female, 3=Other
    Nationality VARCHAR(50) NULL,
    Occupation VARCHAR(100) NULL,
    EmergencyContactName VARCHAR(100) NULL,
    EmergencyContactMobile VARCHAR(20) NULL,
    PhotoPath VARCHAR(260) NULL,
    MarketingConsent BIT NOT NULL DEFAULT 0,
    KycStatus TINYINT NOT NULL DEFAULT 1 CHECK (KycStatus IN (1,2,3,4)), -- 1=Not submitted, 2=Pending, 3=Verified, 4=Rejected
    KycVerifiedBy INT NULL REFERENCES Users(UserId),
    KycVerifiedDate DATETIME2(0) NULL,
    IsAnonymous BIT NOT NULL DEFAULT 0, -- the one shared walk-in record
    Notes VARCHAR(500) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Active, 2=Inactive, 3=Suspended, 4=Blacklisted
);

CREATE TABLE CustomerAddresses (
    AddressId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId),
    AddressType TINYINT NOT NULL, -- 1=Current, 2=Permanent
    Province VARCHAR(50) NULL,
    District VARCHAR(50) NULL,
    Municipality VARCHAR(100) NULL,
    WardNo TINYINT NULL,
    Street VARCHAR(150) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE CustomerDocuments (
    DocumentId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId),
    DocumentType TINYINT NOT NULL, -- 1=Citizenship, 2=Passport, 3=Driving licence, 4=National ID, 5=Other
    DocumentNumber VARCHAR(50) NOT NULL, -- restrict to KYC permission
    IssuedPlace VARCHAR(100) NULL,
    IssuedDate DATE NULL,
    ExpiryDate DATE NULL,
    FilePath VARCHAR(260) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE Employees (
    EmployeeId INT IDENTITY(1,1) PRIMARY KEY,
    EmployeeCode VARCHAR(20) NOT NULL,
    UserId INT NULL REFERENCES Users(UserId), -- NULL = no system login
    CustomerId INT NULL REFERENCES Customers(CustomerId), -- set when the employee also plays, so benefits apply on bills
    FullName VARCHAR(100) NOT NULL,
    Mobile VARCHAR(20) NOT NULL,
    Designation VARCHAR(50) NULL,
    JoinDate DATE NOT NULL,
    LeaveDate DATE NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Active, 2=Inactive, 3=On leave, 4=Terminated
);

CREATE TABLE CustomerMemberships (
    CustomerMembershipId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId),
    PlanId INT NOT NULL REFERENCES MembershipPlans(PlanId),
    StartDate DATETIME2(0) NOT NULL,
    EndDate DATETIME2(0) NULL,
    FeeCharged DECIMAL(12,2) NOT NULL DEFAULT 0,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1, -- 1=Active, 2=Expired, 3=Cancelled, 4=Upgraded
    CHECK (EndDate IS NULL OR EndDate > StartDate)
);

-- A scheme given directly to a customer, employee or role. Plans use PlanSchemes.
CREATE TABLE SchemeAssignments (
    SchemeAssignmentId INT IDENTITY(1,1) PRIMARY KEY,
    SchemeId INT NOT NULL REFERENCES Schemes(SchemeId),
    CustomerId INT NULL REFERENCES Customers(CustomerId),
    EmployeeId INT NULL REFERENCES Employees(EmployeeId),
    RoleId INT NULL REFERENCES Roles(RoleId),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1,
    CHECK ((CASE WHEN CustomerId IS NULL THEN 0 ELSE 1 END)
         + (CASE WHEN EmployeeId IS NULL THEN 0 ELSE 1 END)
         + (CASE WHEN RoleId IS NULL THEN 0 ELSE 1 END) = 1)
);

-- ============ 4. SNOOKER TABLES, RESERVATIONS, SESSIONS ============

CREATE TABLE TableRates (
    TableRateId INT IDENTITY(1,1) PRIMARY KEY,
    RateName VARCHAR(50) NOT NULL,
    RatePerMinute DECIMAL(12,4) NOT NULL CHECK (RatePerMinute >= 0),
    MinimumType TINYINT NOT NULL CHECK (MinimumType IN (1,2)), -- 1=Time, 2=Amount
    MinimumMinutes INT NOT NULL DEFAULT 0 CHECK (MinimumMinutes >= 0),
    MinimumAmount DECIMAL(12,2) NOT NULL DEFAULT 0 CHECK (MinimumAmount >= 0),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE SnookerTables (
    TableId INT IDENTITY(1,1) PRIMARY KEY,
    TableNumber VARCHAR(10) NOT NULL,
    TableName VARCHAR(50) NULL,
    TableRateId INT NOT NULL REFERENCES TableRates(TableRateId),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=In service, 2=Maintenance, 3=Out of order. Occupied/Reserved are derived from sessions and reservations
);

CREATE TABLE TableReservations (
    ReservationId INT IDENTITY(1,1) PRIMARY KEY,
    ReservationCode VARCHAR(20) NOT NULL,
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId),
    TableId INT NOT NULL REFERENCES SnookerTables(TableId),
    StartTime DATETIME2(0) NOT NULL,
    EndTime DATETIME2(0) NOT NULL,
    CallerMobile VARCHAR(20) NULL,
    CancelReason VARCHAR(300) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1, -- 1=Reserved, 2=Arrived (session started), 3=Cancelled, 4=No-show
    CHECK (EndTime > StartTime)
);

CREATE TABLE TableSessions (
    SessionId INT IDENTITY(1,1) PRIMARY KEY,
    SessionCode VARCHAR(20) NOT NULL,
    TableId INT NOT NULL REFERENCES SnookerTables(TableId),
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId), -- who pays
    ReservationId INT NULL REFERENCES TableReservations(ReservationId),
    StartTime DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    EndTime DATETIME2(0) NULL,
    -- rate copied at start, so a later rate change never alters a running session
    RatePerMinute DECIMAL(12,4) NOT NULL,
    MinimumType TINYINT NOT NULL CHECK (MinimumType IN (1,2)),
    MinimumMinutes INT NOT NULL DEFAULT 0,
    MinimumAmount DECIMAL(12,2) NOT NULL DEFAULT 0,
    PlayedMinutes INT NULL,
    TableCharge DECIMAL(12,2) NULL,
    CancelReason VARCHAR(300) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1, -- 1=Running, 2=Stopped (awaiting payment), 3=Completed, 4=Cancelled
    CHECK (EndTime IS NULL OR EndTime >= StartTime),
    CHECK (Status NOT IN (2,3) OR (EndTime IS NOT NULL AND TableCharge IS NOT NULL)),
    CHECK (Status <> 4 OR LEN(LTRIM(RTRIM(ISNULL(CancelReason, '')))) > 0) -- reason is mandatory
);

CREATE TABLE SessionPlayers (
    SessionPlayerId INT IDENTITY(1,1) PRIMARY KEY,
    SessionId INT NOT NULL REFERENCES TableSessions(SessionId),
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

-- ============ 5. ITEMS, STOCK, PROCUREMENT ============

CREATE TABLE ItemCategories (
    CategoryId INT IDENTITY(1,1) PRIMARY KEY,
    CategoryName VARCHAR(50) NOT NULL,
    ItemType TINYINT NOT NULL CHECK (ItemType IN (1,2,3)), -- 1=Food and drink, 2=Retail, 3=Club asset (tables, cues, furniture)
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE Items (
    ItemId INT IDENTITY(1,1) PRIMARY KEY,
    CategoryId INT NOT NULL REFERENCES ItemCategories(CategoryId),
    ItemCode VARCHAR(20) NOT NULL,
    ItemName VARCHAR(100) NOT NULL,
    Unit VARCHAR(20) NOT NULL DEFAULT 'pcs',
    SellingPrice DECIMAL(12,2) NOT NULL DEFAULT 0 CHECK (SellingPrice >= 0),
    IsSellable BIT NOT NULL DEFAULT 1,
    IsStockTracked BIT NOT NULL DEFAULT 1, -- 0 for food cooked to order
    ReorderLevel DECIMAL(12,2) NOT NULL DEFAULT 0,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE Suppliers (
    SupplierId INT IDENTITY(1,1) PRIMARY KEY,
    SupplierName VARCHAR(100) NOT NULL,
    ContactPerson VARCHAR(100) NULL,
    Mobile VARCHAR(20) NULL,
    Email VARCHAR(100) NULL,
    Address VARCHAR(300) NULL,
    PanVatNumber VARCHAR(20) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE PurchaseOrders (
    PurchaseOrderId INT IDENTITY(1,1) PRIMARY KEY,
    PurchaseOrderNumber VARCHAR(20) NOT NULL,
    SupplierId INT NOT NULL REFERENCES Suppliers(SupplierId),
    OrderDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ReceivedDate DATETIME2(0) NULL,
    TotalAmount DECIMAL(12,2) NOT NULL DEFAULT 0,
    Notes VARCHAR(500) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Draft, 2=Ordered, 3=Partly received, 4=Received, 5=Cancelled
);

CREATE TABLE PurchaseOrderItems (
    PurchaseOrderItemId INT IDENTITY(1,1) PRIMARY KEY,
    PurchaseOrderId INT NOT NULL REFERENCES PurchaseOrders(PurchaseOrderId),
    ItemId INT NOT NULL REFERENCES Items(ItemId),
    OrderedQuantity DECIMAL(12,2) NOT NULL CHECK (OrderedQuantity > 0),
    ReceivedQuantity DECIMAL(12,2) NOT NULL DEFAULT 0 CHECK (ReceivedQuantity >= 0),
    UnitCost DECIMAL(12,2) NOT NULL CHECK (UnitCost >= 0),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

-- Stock on hand = SUM(Quantity). Append only: correct a mistake with a new row.
CREATE TABLE StockTransactions (
    StockTransactionId BIGINT IDENTITY(1,1) PRIMARY KEY,
    ItemId INT NOT NULL REFERENCES Items(ItemId),
    TransactionType TINYINT NOT NULL CHECK (TransactionType IN (1,2,3,4,5)), -- 1=Purchase, 2=Sale, 3=Adjustment, 4=Damage, 5=Return
    Quantity DECIMAL(12,2) NOT NULL CHECK (Quantity <> 0), -- positive in, negative out
    UnitCost DECIMAL(12,2) NULL,
    PurchaseOrderItemId INT NULL REFERENCES PurchaseOrderItems(PurchaseOrderItemId),
    OrderItemId INT NULL, -- FK added after OrderItems exists
    Notes VARCHAR(300) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

-- ============ 6. ORDERS (food, drink and retail) ============

CREATE TABLE Orders (
    OrderId INT IDENTITY(1,1) PRIMARY KEY,
    OrderNumber VARCHAR(20) NOT NULL,
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId),
    SessionId INT NULL REFERENCES TableSessions(SessionId), -- NULL = customer is waiting, eating only, or buying retail only
    CancelReason VARCHAR(300) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Open, 2=Served, 3=Billed, 4=Cancelled
);

CREATE TABLE OrderItems (
    OrderItemId INT IDENTITY(1,1) PRIMARY KEY,
    OrderId INT NOT NULL REFERENCES Orders(OrderId),
    ItemId INT NOT NULL REFERENCES Items(ItemId),
    Quantity DECIMAL(12,2) NOT NULL CHECK (Quantity > 0),
    UnitPrice DECIMAL(12,2) NOT NULL CHECK (UnitPrice >= 0), -- copied at order time
    Notes VARCHAR(200) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Ordered, 2=Preparing, 3=Served, 4=Cancelled
);

ALTER TABLE StockTransactions ADD CONSTRAINT FK_StockTransactions_OrderItems
    FOREIGN KEY (OrderItemId) REFERENCES OrderItems(OrderItemId);

-- ============ 7. TOURNAMENTS, DUELS, ACHIEVEMENTS ============

CREATE TABLE Tournaments (
    TournamentId INT IDENTITY(1,1) PRIMARY KEY,
    TournamentCode VARCHAR(20) NOT NULL,
    TournamentName VARCHAR(100) NOT NULL,
    Format TINYINT NOT NULL DEFAULT 1, -- 1=Knockout, 2=Round robin
    StartDate DATETIME2(0) NOT NULL,
    EndDate DATETIME2(0) NULL,
    RegistrationEndDate DATETIME2(0) NOT NULL,
    MaxParticipants SMALLINT NOT NULL DEFAULT 16 CHECK (MaxParticipants >= 2),
    EntryFee DECIMAL(12,2) NOT NULL DEFAULT 0,
    WinnerPrize DECIMAL(12,2) NOT NULL DEFAULT 0,
    RunnerUpPrize DECIMAL(12,2) NOT NULL DEFAULT 0,
    Rules VARCHAR(2000) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Planning, 2=Registration, 3=In progress, 4=Completed, 5=Cancelled
);

CREATE TABLE TournamentParticipants (
    ParticipantId INT IDENTITY(1,1) PRIMARY KEY,
    TournamentId INT NOT NULL REFERENCES Tournaments(TournamentId),
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId),
    SeedNumber SMALLINT NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Registered, 2=Confirmed, 3=Withdrawn, 4=Disqualified
);

CREATE TABLE TournamentMatches (
    MatchId INT IDENTITY(1,1) PRIMARY KEY,
    TournamentId INT NOT NULL REFERENCES Tournaments(TournamentId),
    RoundNumber TINYINT NOT NULL, -- 1 = first round; the UI names the last three Quarter, Semi, Final
    MatchNumber SMALLINT NOT NULL,
    Player1Id INT NULL REFERENCES TournamentParticipants(ParticipantId), -- NULL until the earlier round is decided
    Player2Id INT NULL REFERENCES TournamentParticipants(ParticipantId),
    WinnerId INT NULL REFERENCES TournamentParticipants(ParticipantId),
    Player1Frames TINYINT NULL,
    Player2Frames TINYINT NULL,
    NextMatchId INT NULL REFERENCES TournamentMatches(MatchId), -- where the winner goes
    NextMatchSlot TINYINT NULL CHECK (NextMatchSlot IN (1,2)),
    TableId INT NULL REFERENCES SnookerTables(TableId),
    ScheduledTime DATETIME2(0) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1, -- 1=Scheduled, 2=In progress, 3=Completed, 4=Bye, 5=Cancelled
    CHECK (WinnerId IS NULL OR WinnerId = Player1Id OR WinnerId = Player2Id)
);

CREATE TABLE Duels (
    DuelId INT IDENTITY(1,1) PRIMARY KEY,
    SessionId INT NULL REFERENCES TableSessions(SessionId),
    Player1Id INT NOT NULL REFERENCES Customers(CustomerId),
    Player2Id INT NOT NULL REFERENCES Customers(CustomerId),
    Player1Frames TINYINT NOT NULL DEFAULT 0,
    Player2Frames TINYINT NOT NULL DEFAULT 0,
    WinnerId INT NULL REFERENCES Customers(CustomerId),
    HighestBreak SMALLINT NULL,
    HighestBreakBy INT NULL REFERENCES Customers(CustomerId),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1, -- 1=In progress, 2=Completed, 3=Cancelled
    CHECK (Player1Id <> Player2Id),
    CHECK (WinnerId IS NULL OR WinnerId = Player1Id OR WinnerId = Player2Id)
);

CREATE TABLE Achievements (
    AchievementId INT IDENTITY(1,1) PRIMARY KEY,
    AchievementCode VARCHAR(30) NOT NULL,
    Title VARCHAR(100) NOT NULL,
    Metric TINYINT NOT NULL, -- 1=Sessions played, 2=Duels won, 3=Highest break, 4=Tournaments won
    TargetValue INT NOT NULL CHECK (TargetValue > 0),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE CustomerAchievements (
    CustomerAchievementId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId),
    AchievementId INT NOT NULL REFERENCES Achievements(AchievementId),
    AchievedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

-- ============ 8. INVOICES, PAYMENTS, VOUCHERS, POINTS ============

CREATE TABLE Invoices (
    InvoiceId INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceNumber VARCHAR(20) NOT NULL,
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId),
    InvoiceDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    SubTotal DECIMAL(12,2) NOT NULL DEFAULT 0,
    DiscountTotal DECIMAL(12,2) NOT NULL DEFAULT 0,
    TaxRate DECIMAL(5,2) NOT NULL DEFAULT 0, -- copied from settings
    TaxAmount DECIMAL(12,2) NOT NULL DEFAULT 0,
    RoundOff DECIMAL(5,2) NOT NULL DEFAULT 0,
    TotalAmount AS (SubTotal - DiscountTotal + TaxAmount + RoundOff) PERSISTED,
    CancelReason VARCHAR(300) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1, -- 1=Unpaid, 2=Partly paid, 3=Paid, 4=Cancelled, 5=Refunded
    CHECK (DiscountTotal >= 0 AND DiscountTotal <= SubTotal)
);

CREATE TABLE InvoiceLines (
    InvoiceLineId INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceId INT NOT NULL REFERENCES Invoices(InvoiceId),
    LineType TINYINT NOT NULL CHECK (LineType IN (1,2,3,4,5)), -- 1=Table, 2=Food and drink, 3=Retail, 4=Membership fee, 5=Tournament fee
    SessionId INT NULL REFERENCES TableSessions(SessionId),
    OrderItemId INT NULL REFERENCES OrderItems(OrderItemId),
    CustomerMembershipId INT NULL REFERENCES CustomerMemberships(CustomerMembershipId),
    ParticipantId INT NULL REFERENCES TournamentParticipants(ParticipantId),
    Description VARCHAR(200) NOT NULL,
    Quantity DECIMAL(12,2) NOT NULL DEFAULT 1,
    UnitPrice DECIMAL(12,2) NOT NULL,
    LineTotal DECIMAL(12,2) NOT NULL, -- before discount
    DiscountAmount DECIMAL(12,2) NOT NULL DEFAULT 0,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1,
    CHECK (DiscountAmount >= 0 AND DiscountAmount <= LineTotal)
);

CREATE TABLE Vouchers (
    VoucherId INT IDENTITY(1,1) PRIMARY KEY,
    VoucherCode VARCHAR(30) NOT NULL,
    SchemeId INT NOT NULL REFERENCES Schemes(SchemeId),
    CustomerId INT NULL REFERENCES Customers(CustomerId), -- NULL = anyone holding the code
    AppliesTo TINYINT NOT NULL CHECK (AppliesTo IN (1,2,3,4)), -- same codes as Schemes.AppliesTo
    DiscountType TINYINT NOT NULL CHECK (DiscountType IN (1,2)), -- 1=Percent, 2=Flat
    DiscountValue DECIMAL(12,2) NOT NULL CHECK (DiscountValue > 0),
    ExpiryDate DATETIME2(0) NULL,
    RedeemedInvoiceId INT NULL REFERENCES Invoices(InvoiceId),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Issued, 2=Redeemed, 3=Expired, 4=Cancelled
);

-- One row per discount applied, so any bill can be explained.
CREATE TABLE InvoiceDiscounts (
    InvoiceDiscountId INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceLineId INT NOT NULL REFERENCES InvoiceLines(InvoiceLineId),
    SourceType TINYINT NOT NULL CHECK (SourceType IN (1,2,3,4)), -- 1=Plan default, 2=Scheme, 3=Voucher, 4=Manual
    PlanId INT NULL REFERENCES MembershipPlans(PlanId),
    SchemeId INT NULL REFERENCES Schemes(SchemeId),
    VoucherId INT NULL REFERENCES Vouchers(VoucherId),
    Amount DECIMAL(12,2) NOT NULL CHECK (Amount >= 0),
    Reason VARCHAR(200) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

CREATE TABLE Payments (
    PaymentId INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceId INT NOT NULL REFERENCES Invoices(InvoiceId),
    PaymentMethod TINYINT NOT NULL CHECK (PaymentMethod IN (1,2,3,4)), -- 1=Cash, 2=Card, 3=Wallet/QR, 4=Bank transfer
    Amount DECIMAL(12,2) NOT NULL CHECK (Amount <> 0), -- negative = refund
    ReferenceNumber VARCHAR(50) NULL, -- transaction id only, never card details
    PaidAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Success, 2=Voided
);

-- Balance = SUM(Points)
CREATE TABLE LoyaltyPoints (
    LoyaltyPointId BIGINT IDENTITY(1,1) PRIMARY KEY,
    CustomerId INT NOT NULL REFERENCES Customers(CustomerId),
    Points INT NOT NULL CHECK (Points <> 0), -- positive earned, negative used or expired
    InvoiceId INT NULL REFERENCES Invoices(InvoiceId),
    SchemeId INT NULL REFERENCES Schemes(SchemeId),
    ExpiryDate DATETIME2(0) NULL,
    Notes VARCHAR(200) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

-- ============ 9. SETTINGS, NUMBERING, AUDIT ============

CREATE TABLE SystemSettings (
    SettingId INT IDENTITY(1,1) PRIMARY KEY,
    SettingKey VARCHAR(60) NOT NULL,
    SettingValue VARCHAR(500) NULL,
    DataType VARCHAR(10) NOT NULL, -- String, Integer, Decimal, Boolean
    Category VARCHAR(30) NOT NULL,
    Description VARCHAR(200) NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);

-- Invoice numbers must have no gaps: UPDATE this row inside the same transaction. IDENTITY can skip.
CREATE TABLE DocumentCounters (
    CounterKey VARCHAR(20) NOT NULL PRIMARY KEY,
    Prefix VARCHAR(10) NOT NULL,
    LastNumber INT NOT NULL DEFAULT 0
);

CREATE TABLE AuditTrail (
    AuditId BIGINT IDENTITY(1,1) PRIMARY KEY,
    TableName VARCHAR(60) NOT NULL,
    RecordId BIGINT NOT NULL,
    Action TINYINT NOT NULL, -- 1=Insert, 2=Update, 3=Status set to Deleted
    ChangesJson VARCHAR(MAX) NULL, -- changed columns only; leave out passwords and document numbers
    UserId INT NOT NULL REFERENCES Users(UserId),
    ActionDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME()
);
GO

-- ============ 10. INDEXES ============

-- Unique among rows that are not deleted, so a deleted code can be used again
CREATE UNIQUE INDEX UX_Users_Username ON Users(Username) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_Roles_Name ON Roles(RoleName) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_Permissions_Code ON Permissions(PermissionCode) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_RolePermissions ON RolePermissions(RoleId, PermissionId) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_UserRoles ON UserRoles(UserId, RoleId) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_Plans_Code ON MembershipPlans(PlanCode) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_Schemes_Code ON Schemes(SchemeCode) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_PlanSchemes ON PlanSchemes(PlanId, SchemeId) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_Customers_Code ON Customers(CustomerCode);
CREATE UNIQUE INDEX UX_Employees_Code ON Employees(EmployeeCode);
CREATE UNIQUE INDEX UX_SnookerTables_Number ON SnookerTables(TableNumber) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_Reservations_Code ON TableReservations(ReservationCode);
CREATE UNIQUE INDEX UX_Sessions_Code ON TableSessions(SessionCode);
CREATE UNIQUE INDEX UX_Items_Code ON Items(ItemCode) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_PurchaseOrders_Number ON PurchaseOrders(PurchaseOrderNumber);
CREATE UNIQUE INDEX UX_Orders_Number ON Orders(OrderNumber);
CREATE UNIQUE INDEX UX_Tournaments_Code ON Tournaments(TournamentCode);
CREATE UNIQUE INDEX UX_Participants ON TournamentParticipants(TournamentId, CustomerId) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_Matches ON TournamentMatches(TournamentId, RoundNumber, MatchNumber) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_CustomerAchievements ON CustomerAchievements(CustomerId, AchievementId) WHERE Status <> 0;
CREATE UNIQUE INDEX UX_Invoices_Number ON Invoices(InvoiceNumber);
CREATE UNIQUE INDEX UX_Vouchers_Code ON Vouchers(VoucherCode);
CREATE UNIQUE INDEX UX_Settings_Key ON SystemSettings(SettingKey) WHERE Status <> 0;

-- Business rules the database enforces
CREATE UNIQUE INDEX UX_Sessions_OneRunningPerTable ON TableSessions(TableId) WHERE Status = 1;
CREATE UNIQUE INDEX UX_Memberships_OneActive ON CustomerMemberships(CustomerId) WHERE Status = 1;

-- Lookups
CREATE INDEX IX_Customers_Mobile ON Customers(Mobile) WHERE Status <> 0;
CREATE INDEX IX_Customers_Name ON Customers(FullName) WHERE Status <> 0;
CREATE INDEX IX_CustomerAddresses_Customer ON CustomerAddresses(CustomerId);
CREATE INDEX IX_CustomerDocuments_Customer ON CustomerDocuments(CustomerId);
CREATE INDEX IX_Memberships_EndDate ON CustomerMemberships(EndDate) WHERE Status = 1;
CREATE INDEX IX_Reservations_TableTime ON TableReservations(TableId, StartTime, EndTime) WHERE Status = 1;
CREATE INDEX IX_Sessions_Customer ON TableSessions(CustomerId, StartTime);
CREATE INDEX IX_Sessions_Start ON TableSessions(StartTime);
CREATE INDEX IX_SessionPlayers_Session ON SessionPlayers(SessionId);
CREATE INDEX IX_Orders_Session ON Orders(SessionId);
CREATE INDEX IX_Orders_Customer ON Orders(CustomerId, Status);
CREATE INDEX IX_OrderItems_Order ON OrderItems(OrderId);
CREATE INDEX IX_StockTransactions_Item ON StockTransactions(ItemId) INCLUDE (Quantity);
CREATE INDEX IX_PurchaseOrderItems_Order ON PurchaseOrderItems(PurchaseOrderId);
CREATE INDEX IX_Invoices_Customer ON Invoices(CustomerId, InvoiceDate);
CREATE INDEX IX_Invoices_Date ON Invoices(InvoiceDate);
CREATE INDEX IX_InvoiceLines_Invoice ON InvoiceLines(InvoiceId);
CREATE INDEX IX_InvoiceDiscounts_Line ON InvoiceDiscounts(InvoiceLineId);
CREATE INDEX IX_Payments_Invoice ON Payments(InvoiceId);
CREATE INDEX IX_LoyaltyPoints_Customer ON LoyaltyPoints(CustomerId) INCLUDE (Points);
CREATE INDEX IX_AuditTrail_Record ON AuditTrail(TableName, RecordId);
GO

-- ============ 11. SEED DATA ============

-- User 1 is the system user. It has no password, so nobody can log in as it.
-- The app creates the first SuperAdmin on first run.
INSERT INTO Users (Username, FullName, CreatedBy, ModifiedBy) VALUES ('system', 'System', 1, 1);

INSERT INTO Roles (RoleName, HierarchyLevel, IsSystemRole, CreatedBy, ModifiedBy) VALUES
('SuperAdmin', 1, 1, 1, 1),
('Admin', 2, 1, 1, 1),
('Owner', 3, 1, 1, 1),
('Staff', 4, 1, 1, 1);

INSERT INTO MembershipGroups (GroupName, CreatedBy, ModifiedBy) VALUES ('Customer', 1, 1), ('Employee', 1, 1);

INSERT INTO MembershipPlans (MembershipGroupId, PlanCode, PlanName, RequiresKyc, CreatedBy, ModifiedBy)
VALUES (1, 'WALKIN', 'Walk-in', 0, 1, 1);

-- Shared record for customers who give no details
INSERT INTO Customers (CustomerCode, FullName, IsAnonymous, CreatedBy, ModifiedBy)
VALUES ('WALKIN', 'Walk-in Customer', 1, 1, 1);

INSERT INTO CustomerMemberships (CustomerId, PlanId, StartDate, CreatedBy, ModifiedBy)
VALUES (1, 1, SYSUTCDATETIME(), 1, 1);

INSERT INTO DocumentCounters (CounterKey, Prefix) VALUES
('INVOICE', 'INV-'), ('SESSION', 'SES-'), ('ORDER', 'ORD-'), ('RESERVATION', 'RES-'),
('CUSTOMER', 'CUS-'), ('EMPLOYEE', 'EMP-'), ('PURCHASE', 'PO-'), ('TOURNAMENT', 'TRN-');

INSERT INTO SystemSettings (SettingKey, SettingValue, DataType, Category, Description, CreatedBy, ModifiedBy) VALUES
('CLUB_NAME', NULL, 'String', 'General', 'Printed on invoices', 1, 1),
('CLUB_ADDRESS', NULL, 'String', 'General', 'Printed on invoices', 1, 1),
('CLUB_PAN_VAT', NULL, 'String', 'General', 'PAN or VAT number', 1, 1),
('CURRENCY', 'NPR', 'String', 'General', 'Currency code', 1, 1),
('TIME_ZONE', 'Asia/Kathmandu', 'String', 'General', 'Display time zone', 1, 1),
('TAX_RATE', '0', 'Decimal', 'Billing', 'Percent. Set after the VAT question is answered', 1, 1),
('RESERVATION_GRACE_MINUTES', '15', 'Integer', 'Booking', 'Minutes late before no-show', 1, 1),
('RESERVATION_MAX_DAYS', '7', 'Integer', 'Booking', 'How far ahead a table can be reserved', 1, 1);
GO
