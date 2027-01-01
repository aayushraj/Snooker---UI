/* Customer self-service by QR code: customer phones, session requests, help requests.
   Text typed by customers is NVARCHAR so Nepali names are stored correctly. */

ALTER TABLE SnookerTables ADD QrCode VARCHAR(32) NULL;
GO
CREATE UNIQUE INDEX UX_SnookerTables_QrCode ON SnookerTables(QrCode) WHERE QrCode IS NOT NULL;

-- One row per customer phone. The phone holds the token in a cookie; only its hash is stored.
CREATE TABLE GuestDevices (
    GuestDeviceId INT IDENTITY(1,1) PRIMARY KEY,
    TokenHash CHAR(64) NOT NULL UNIQUE,
    ExpiresAt DATETIME2(0) NOT NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME()
);

ALTER TABLE TableSessions ADD
    GuestName NVARCHAR(100) NULL,
    GuestDeviceId INT NULL REFERENCES GuestDevices(GuestDeviceId), -- the phone that may see this session
    ChargeBlockMinutes INT NOT NULL CONSTRAINT DF_TableSessions_ChargeBlock DEFAULT 1, -- copied from settings at start
    StopRequestedAt DATETIME2(0) NULL, -- customer asked to stop; the session is still Running until staff confirm
    LinkCode VARCHAR(6) NULL, -- one-time code that connects another phone
    LinkCodeExpiresAt DATETIME2(0) NULL,
    LinkCodeAttempts TINYINT NOT NULL CONSTRAINT DF_TableSessions_LinkAttempts DEFAULT 0;
GO
CREATE INDEX IX_Sessions_Device ON TableSessions(GuestDeviceId, StartTime) WHERE GuestDeviceId IS NOT NULL;

CREATE TABLE SessionRequests (
    RequestId INT IDENTITY(1,1) PRIMARY KEY,
    TableId INT NOT NULL REFERENCES SnookerTables(TableId),
    GuestDeviceId INT NOT NULL REFERENCES GuestDevices(GuestDeviceId),
    GuestName NVARCHAR(100) NULL,
    ExpiresAt DATETIME2(0) NOT NULL,
    DecisionReason NVARCHAR(300) NULL,
    SessionId INT NULL REFERENCES TableSessions(SessionId), -- set when approved
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Pending, 2=Approved, 3=Rejected, 4=Cancelled by customer, 5=Expired
);
CREATE UNIQUE INDEX UX_SessionRequests_OnePendingPerDevice ON SessionRequests(GuestDeviceId) WHERE Status = 1;
CREATE INDEX IX_SessionRequests_Table ON SessionRequests(TableId) WHERE Status = 1;

CREATE TABLE HelpRequests (
    HelpRequestId INT IDENTITY(1,1) PRIMARY KEY,
    TableId INT NOT NULL REFERENCES SnookerTables(TableId),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1 -- 1=Open, 2=Handled
);
CREATE UNIQUE INDEX UX_HelpRequests_OneOpenPerTable ON HelpRequests(TableId) WHERE Status = 1;

INSERT INTO SystemSettings (SettingKey, SettingValue, DataType, Category, Description, CreatedBy, ModifiedBy) VALUES
('CHARGE_BLOCK_MINUTES', '1', 'Integer', 'Billing', 'Time is charged in blocks of this many minutes. 1 = per minute', 1, 1),
('REQUEST_EXPIRY_MINUTES', '10', 'Integer', 'Booking', 'A request to play expires after this many minutes', 1, 1),
('PUBLIC_URL', NULL, 'String', 'General', 'Web address printed in the QR codes', 1, 1);

INSERT INTO Permissions (PermissionCode, Module, Description, CreatedBy, ModifiedBy) VALUES
('SESSION.VIEW', 'Sessions', 'See the live table board', 1, 1),
('SESSION.START', 'Sessions', 'Start sessions and approve or reject requests', 1, 1),
('SESSION.STOP', 'Sessions', 'Stop sessions and create the bill', 1, 1),
('SESSION.CANCEL', 'Sessions', 'Cancel a session started by mistake, with a reason', 1, 1),
('SESSION.TRANSFER', 'Sessions', 'Move a session to another table', 1, 1),
('BILLING.VIEW', 'Billing', 'See bills', 1, 1),
('BILLING.PAY', 'Billing', 'Record payments', 1, 1),
('REPORT.VIEW', 'Reports', 'See takings', 1, 1),
('TABLE.MANAGE', 'Settings', 'Set up tables, rates and QR codes', 1, 1),
('SETTINGS.MANAGE', 'Settings', 'Change club and billing settings', 1, 1),
('USER.MANAGE', 'Access', 'Create and edit users of a lower rank', 1, 1),
('ROLE.MANAGE', 'Access', 'Choose what lower-ranked roles may do', 1, 1);

-- SuperAdmin and Admin have every permission in code, so a new permission never locks them out.
INSERT INTO RolePermissions (RoleId, PermissionId, CreatedBy, ModifiedBy)
SELECT r.RoleId, p.PermissionId, 1, 1 FROM Roles r CROSS JOIN Permissions p
WHERE (r.RoleName = 'Owner' AND p.PermissionCode <> 'ROLE.MANAGE')
   OR (r.RoleName = 'Staff' AND p.Module IN ('Sessions', 'Billing'));
GO
