/* Food and drinks: a menu, orders from phones and from the counter, and their place on the bill. */

-- Names may be in Nepali.
ALTER TABLE ItemCategories ALTER COLUMN CategoryName NVARCHAR(50) NOT NULL;
ALTER TABLE Items ALTER COLUMN ItemName NVARCHAR(100) NOT NULL;
ALTER TABLE InvoiceLines ALTER COLUMN Description NVARCHAR(200) NOT NULL;
ALTER TABLE Orders ALTER COLUMN CancelReason NVARCHAR(300) NULL;

ALTER TABLE Items ADD
    Description NVARCHAR(200) NULL,
    IsAvailable BIT NOT NULL CONSTRAINT DF_Items_IsAvailable DEFAULT 1; -- 0 = sold out for now

-- Orders.Status is now: 1=New, 2=Preparing, 3=Ready, 4=Served, 5=Cancelled. An order is billed when it has an InvoiceId.
ALTER TABLE Orders ADD
    TableId INT NULL REFERENCES SnookerTables(TableId), -- the QR code that was scanned; while playing, the table of the session counts
    GuestDeviceId INT NULL REFERENCES GuestDevices(GuestDeviceId),
    GuestName NVARCHAR(100) NULL,
    Notes NVARCHAR(200) NULL,
    InvoiceId INT NULL REFERENCES Invoices(InvoiceId),
    ClientKey UNIQUEIDENTIFIER NULL; -- made by the phone, so that sending an order twice creates it once
GO
CREATE UNIQUE INDEX UX_Orders_ClientKey ON Orders(ClientKey) WHERE ClientKey IS NOT NULL;
CREATE INDEX IX_Orders_Device ON Orders(GuestDeviceId) WHERE GuestDeviceId IS NOT NULL;
CREATE INDEX IX_Orders_Invoice ON Orders(InvoiceId) WHERE InvoiceId IS NOT NULL;

INSERT INTO DocumentCounters (CounterKey, Prefix) VALUES ('ITEM', 'ITM-');

INSERT INTO Permissions (PermissionCode, Module, Description, CreatedBy, ModifiedBy) VALUES
('ORDER.MANAGE', 'Orders', 'Take, serve, cancel and bill food and drink orders', 1, 1),
('MENU.MANAGE', 'Settings', 'Change the menu and its prices', 1, 1);

INSERT INTO RolePermissions (RoleId, PermissionId, CreatedBy, ModifiedBy)
SELECT r.RoleId, p.PermissionId, 1, 1 FROM Roles r CROSS JOIN Permissions p
WHERE (r.RoleName = 'Owner' AND p.PermissionCode IN ('ORDER.MANAGE', 'MENU.MANAGE'))
   OR (r.RoleName = 'Staff' AND p.PermissionCode = 'ORDER.MANAGE');
GO
