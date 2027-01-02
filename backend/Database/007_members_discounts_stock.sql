/* Customers with an identity check, membership plans, discounts on bills, and stock. */

-- Names and addresses may be in Nepali.
DROP INDEX IX_Customers_Name ON Customers;
ALTER TABLE Customers ALTER COLUMN FullName NVARCHAR(100) NOT NULL;
ALTER TABLE Customers ALTER COLUMN Occupation NVARCHAR(100) NULL;
ALTER TABLE Customers ALTER COLUMN EmergencyContactName NVARCHAR(100) NULL;
ALTER TABLE Customers ALTER COLUMN Notes NVARCHAR(500) NULL;
CREATE INDEX IX_Customers_Name ON Customers(FullName) WHERE Status <> 0;
ALTER TABLE CustomerAddresses ALTER COLUMN Province NVARCHAR(50) NULL;
ALTER TABLE CustomerAddresses ALTER COLUMN District NVARCHAR(50) NULL;
ALTER TABLE CustomerAddresses ALTER COLUMN Municipality NVARCHAR(100) NULL;
ALTER TABLE CustomerAddresses ALTER COLUMN Street NVARCHAR(150) NULL;
ALTER TABLE CustomerDocuments ALTER COLUMN DocumentNumber NVARCHAR(50) NOT NULL;
ALTER TABLE CustomerDocuments ALTER COLUMN IssuedPlace NVARCHAR(100) NULL;
ALTER TABLE MembershipPlans ALTER COLUMN PlanName NVARCHAR(100) NOT NULL;
ALTER TABLE InvoiceDiscounts ALTER COLUMN Reason NVARCHAR(200) NULL;
ALTER TABLE Invoices ALTER COLUMN CancelReason NVARCHAR(300) NULL;
ALTER TABLE Suppliers ALTER COLUMN SupplierName NVARCHAR(100) NOT NULL;
ALTER TABLE PurchaseOrders ALTER COLUMN Notes NVARCHAR(500) NULL;
ALTER TABLE StockTransactions ALTER COLUMN Notes NVARCHAR(300) NULL;

ALTER TABLE Customers ADD KycRejectReason NVARCHAR(300) NULL;
ALTER TABLE MembershipPlans ADD DiscountScope TINYINT NOT NULL CONSTRAINT DF_Plans_Scope DEFAULT 1
    CONSTRAINT CK_Plans_Scope CHECK (DiscountScope IN (1,2,3)); -- 1=Table time, 2=and food and drinks, 3=and goods from the shop
ALTER TABLE TableSessions ADD MemberClaim NVARCHAR(30) NULL; -- the phone or member number a customer typed; the staff check it

-- An extra discount on the whole bill, kept so that the bill can be worked out again.
ALTER TABLE Invoices ADD
    ManualDiscountType TINYINT NULL CHECK (ManualDiscountType IN (1,2)), -- 1=Percent, 2=Amount
    ManualDiscountValue DECIMAL(12,2) NULL CHECK (ManualDiscountValue > 0),
    ManualDiscountReason NVARCHAR(200) NULL;

-- Pictures of documents are kept here and not in a folder: they are in every backup, and no web address leads to them.
CREATE TABLE DocumentFiles (
    DocumentFileId INT IDENTITY(1,1) PRIMARY KEY,
    DocumentId INT NOT NULL REFERENCES CustomerDocuments(DocumentId),
    ContentType VARCHAR(50) NOT NULL,
    Content VARBINARY(MAX) NOT NULL,
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId)
);
CREATE INDEX IX_DocumentFiles_Document ON DocumentFiles(DocumentId);
CREATE INDEX IX_InvoiceLines_Membership ON InvoiceLines(CustomerMembershipId) WHERE CustomerMembershipId IS NOT NULL;
CREATE INDEX IX_StockTransactions_OrderItem ON StockTransactions(OrderItemId) WHERE OrderItemId IS NOT NULL;

INSERT INTO DocumentCounters (CounterKey, Prefix) VALUES ('PLAN', 'PLN-');

INSERT INTO Permissions (PermissionCode, Module, Description, CreatedBy, ModifiedBy) VALUES
('CUSTOMER.MANAGE', 'Members', 'Register customers, give them a plan and find them for a game', 1, 1),
('KYC.VERIFY', 'Members', 'See ID documents, approve identities and remove customers', 1, 1),
('PLAN.MANAGE', 'Members', 'Change the membership plans and their discounts', 1, 1),
('DISCOUNT.GIVE', 'Billing', 'Give an extra discount on a bill', 1, 1),
('STOCK.MANAGE', 'Stock', 'Receive goods, count and correct the stock', 1, 1);

INSERT INTO RolePermissions (RoleId, PermissionId, CreatedBy, ModifiedBy)
SELECT r.RoleId, p.PermissionId, 1, 1 FROM Roles r CROSS JOIN Permissions p
WHERE (r.RoleName = 'Owner' AND p.PermissionCode IN ('CUSTOMER.MANAGE', 'KYC.VERIFY', 'PLAN.MANAGE', 'DISCOUNT.GIVE', 'STOCK.MANAGE'))
   OR (r.RoleName = 'Staff' AND p.PermissionCode = 'CUSTOMER.MANAGE');
GO
