using System.Data;
using Dapper;

namespace SnookerClubApi.Data
{
    public class DbInitializer : IDbInitializer
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public DbInitializer(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task InitializeAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            connection.Open();

            // Create database schema
            await CreateTablesAsync(connection);
            
            // Seed data
            await SeedDataAsync(connection);
        }

        private async Task CreateTablesAsync(IDbConnection connection)
        {
            var createTablesSql = @"
                -- Tables
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='Tables' AND xtype='U')
                CREATE TABLE Tables (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    Name NVARCHAR(100) NOT NULL,
                    Status NVARCHAR(50) NOT NULL DEFAULT 'available',
                    Location NVARCHAR(100) NOT NULL,
                    HourlyRate DECIMAL(18,2) NOT NULL,
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100)
                );

                -- Customers
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='Customers' AND xtype='U')
                CREATE TABLE Customers (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    Name NVARCHAR(100) NOT NULL,
                    Phone NVARCHAR(20) NOT NULL,
                    Email NVARCHAR(100),
                    MembershipPlan NVARCHAR(50) NOT NULL DEFAULT 'walk-in',
                    TotalSessions INT DEFAULT 0,
                    TotalSpent DECIMAL(18,2) DEFAULT 0,
                    MembershipExpiryDate DATETIME2,
                    IsActive BIT DEFAULT 1,
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100)
                );

                -- Membership Plans
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='MembershipPlans' AND xtype='U')
                CREATE TABLE MembershipPlans (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    Name NVARCHAR(100) NOT NULL,
                    Description NVARCHAR(500),
                    DiscountPercentage DECIMAL(5,2) NOT NULL,
                    MonthlyFee DECIMAL(18,2) NOT NULL,
                    ValidityMonths INT NOT NULL,
                    IsActive BIT DEFAULT 1,
                    MaxSessionsPerMonth INT,
                    MinimumSpend DECIMAL(18,2) DEFAULT 0,
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100)
                );

                -- Customer Memberships
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='CustomerMemberships' AND xtype='U')
                CREATE TABLE CustomerMemberships (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    CustomerId INT NOT NULL,
                    MembershipPlanId INT NOT NULL,
                    StartDate DATETIME2 NOT NULL,
                    ExpiryDate DATETIME2 NOT NULL,
                    IsActive BIT DEFAULT 1,
                    AmountPaid DECIMAL(18,2) NOT NULL,
                    PaymentMethod NVARCHAR(50),
                    CancellationReason NVARCHAR(500),
                    CancelledDate DATETIME2,
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100),
                    FOREIGN KEY (CustomerId) REFERENCES Customers(Id),
                    FOREIGN KEY (MembershipPlanId) REFERENCES MembershipPlans(Id)
                );

                -- Sessions
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='Sessions' AND xtype='U')
                CREATE TABLE Sessions (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    TableId INT NOT NULL,
                    CustomerId INT,
                    CustomerName NVARCHAR(100),
                    CustomerPhone NVARCHAR(20),
                    MembershipPlan NVARCHAR(50),
                    StartTime DATETIME2 NOT NULL,
                    EndTime DATETIME2,
                    PausedTime INT DEFAULT 0,
                    TotalAmount DECIMAL(18,2) DEFAULT 0,
                    Discount DECIMAL(5,2) DEFAULT 0,
                    Status NVARCHAR(50) DEFAULT 'active',
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100),
                    FOREIGN KEY (TableId) REFERENCES Tables(Id),
                    FOREIGN KEY (CustomerId) REFERENCES Customers(Id)
                );

                -- Reservations
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='Reservations' AND xtype='U')
                CREATE TABLE Reservations (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    TableId INT NOT NULL,
                    CustomerName NVARCHAR(100) NOT NULL,
                    CustomerPhone NVARCHAR(20) NOT NULL,
                    ReservationTime DATETIME2 NOT NULL,
                    Duration INT NOT NULL,
                    Status NVARCHAR(50) DEFAULT 'active',
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100),
                    FOREIGN KEY (TableId) REFERENCES Tables(Id)
                );

                -- Item Categories
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='ItemCategories' AND xtype='U')
                CREATE TABLE ItemCategories (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    Name NVARCHAR(100) NOT NULL,
                    Description NVARCHAR(500),
                    IsActive BIT DEFAULT 1,
                    ImageUrl NVARCHAR(500),
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100)
                );

                -- Items
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='Items' AND xtype='U')
                CREATE TABLE Items (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    Name NVARCHAR(100) NOT NULL,
                    Description NVARCHAR(500),
                    CategoryId INT NOT NULL,
                    Price DECIMAL(18,2) NOT NULL,
                    CostPrice DECIMAL(18,2) NOT NULL,
                    StockQuantity INT DEFAULT 0,
                    MinimumStock INT DEFAULT 0,
                    Unit NVARCHAR(20) DEFAULT 'pieces',
                    IsActive BIT DEFAULT 1,
                    IsAccessory BIT DEFAULT 0,
                    ImageUrl NVARCHAR(500),
                    Barcode NVARCHAR(100),
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100),
                    FOREIGN KEY (CategoryId) REFERENCES ItemCategories(Id)
                );

                -- Orders (Updated to be independent of tables)
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='Orders' AND xtype='U')
                CREATE TABLE Orders (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    TableId INT, -- Made nullable
                    CustomerId INT, -- Added customer relationship
                    CustomerName NVARCHAR(100),
                    Items NVARCHAR(MAX), -- JSON string for backward compatibility
                    Total DECIMAL(18,2) NOT NULL,
                    Status NVARCHAR(50) DEFAULT 'pending',
                    OrderType NVARCHAR(20) DEFAULT 'table',
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100),
                    FOREIGN KEY (TableId) REFERENCES Tables(Id),
                    FOREIGN KEY (CustomerId) REFERENCES Customers(Id)
                );

                -- Order Items
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='OrderItems' AND xtype='U')
                CREATE TABLE OrderItems (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    OrderId INT NOT NULL,
                    ItemId INT NOT NULL,
                    Quantity INT NOT NULL,
                    UnitPrice DECIMAL(18,2) NOT NULL,
                    TotalPrice DECIMAL(18,2) NOT NULL,
                    Notes NVARCHAR(500),
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100),
                    FOREIGN KEY (OrderId) REFERENCES Orders(Id),
                    FOREIGN KEY (ItemId) REFERENCES Items(Id)
                );

                -- Bills
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='Bills' AND xtype='U')
                CREATE TABLE Bills (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    SessionId INT,
                    CustomerId INT,
                    CustomerName NVARCHAR(100) NOT NULL,
                    CustomerPhone NVARCHAR(20) NOT NULL,
                    SubTotal DECIMAL(18,2) NOT NULL,
                    DiscountAmount DECIMAL(18,2) DEFAULT 0,
                    TaxAmount DECIMAL(18,2) DEFAULT 0,
                    TotalAmount DECIMAL(18,2) NOT NULL,
                    PaymentMethod NVARCHAR(50),
                    Status NVARCHAR(50) DEFAULT 'pending',
                    PaidDate DATETIME2,
                    Notes NVARCHAR(500),
                    MembershipPlan NVARCHAR(50),
                    MembershipDiscount DECIMAL(18,2) DEFAULT 0,
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100),
                    FOREIGN KEY (SessionId) REFERENCES Sessions(Id),
                    FOREIGN KEY (CustomerId) REFERENCES Customers(Id)
                );

                -- Bill Items
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='BillItems' AND xtype='U')
                CREATE TABLE BillItems (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    BillId INT NOT NULL,
                    ItemId INT,
                    ItemName NVARCHAR(100) NOT NULL,
                    Quantity INT NOT NULL,
                    UnitPrice DECIMAL(18,2) NOT NULL,
                    TotalPrice DECIMAL(18,2) NOT NULL,
                    ItemType NVARCHAR(50) DEFAULT 'session',
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100),
                    FOREIGN KEY (BillId) REFERENCES Bills(Id),
                    FOREIGN KEY (ItemId) REFERENCES Items(Id)
                );

                -- Procurement
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='Procurements' AND xtype='U')
                CREATE TABLE Procurements (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    SupplierName NVARCHAR(100) NOT NULL,
                    SupplierContact NVARCHAR(100),
                    OrderDate DATETIME2 NOT NULL,
                    DeliveryDate DATETIME2,
                    TotalAmount DECIMAL(18,2) NOT NULL,
                    Status NVARCHAR(50) DEFAULT 'pending',
                    Notes NVARCHAR(500),
                    PaymentMethod NVARCHAR(50),
                    InvoiceNumber NVARCHAR(100),
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100)
                );

                -- Procurement Items
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='ProcurementItems' AND xtype='U')
                CREATE TABLE ProcurementItems (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    ProcurementId INT NOT NULL,
                    ItemId INT NOT NULL,
                    Quantity INT NOT NULL,
                    UnitPrice DECIMAL(18,2) NOT NULL,
                    TotalPrice DECIMAL(18,2) NOT NULL,
                    Notes NVARCHAR(500),
                    CreatedDate DATETIME2 DEFAULT GETDATE(),
                    CreatedBy NVARCHAR(100) DEFAULT 'system',
                    ModifiedDate DATETIME2,
                    ModifiedBy NVARCHAR(100),
                    FOREIGN KEY (ProcurementId) REFERENCES Procurements(Id),
                    FOREIGN KEY (ItemId) REFERENCES Items(Id)
                );";

            await connection.ExecuteAsync(createTablesSql);
        }

        private async Task SeedDataAsync(IDbConnection connection)
        {
            // Check if data already exists
            var tableCount = await connection.QuerySingleAsync<int>("SELECT COUNT(*) FROM Tables");
            if (tableCount > 0) return; // Data already seeded

            // Seed Membership Plans
            var insertMembershipPlansSql = @"
                INSERT INTO MembershipPlans (Name, Description, DiscountPercentage, MonthlyFee, ValidityMonths, MaxSessionsPerMonth, MinimumSpend) VALUES
                ('Walk-in', 'No membership - standard rates', 0.00, 0.00, 0, 0, 0.00),
                ('Basic', 'Basic membership with 5% discount', 5.00, 25.00, 12, 20, 50.00),
                ('Premium', 'Premium membership with 15% discount', 15.00, 50.00, 12, 40, 100.00),
                ('VIP', 'VIP membership with 25% discount', 25.00, 100.00, 12, 60, 200.00)";

            await connection.ExecuteAsync(insertMembershipPlansSql);

            // Seed Item Categories
            var insertCategoriesSql = @"
                INSERT INTO ItemCategories (Name, Description) VALUES
                ('Food & Beverages', 'Food and drink items'),
                ('Snooker Accessories', 'Sticks, gloves, chalk, etc.'),
                ('Equipment', 'Snooker equipment and supplies'),
                ('Consumables', 'Consumable items like chalk, tips')";

            await connection.ExecuteAsync(insertCategoriesSql);

            // Seed Items
            var insertItemsSql = @"
                INSERT INTO Items (Name, Description, CategoryId, Price, CostPrice, StockQuantity, MinimumStock, IsAccessory) VALUES
                ('Coffee', 'Hot coffee', 1, 3.50, 1.00, 100, 10, 0),
                ('Tea', 'Hot tea', 1, 2.50, 0.50, 100, 10, 0),
                ('Sandwich', 'Club sandwich', 1, 8.00, 3.00, 50, 5, 0),
                ('Snooker Stick', 'Professional snooker stick', 2, 150.00, 80.00, 20, 5, 1),
                ('Gloves', 'Snooker gloves', 2, 25.00, 10.00, 30, 5, 1),
                ('Chalk', 'Snooker chalk', 2, 5.00, 2.00, 100, 20, 1),
                ('Table Cloth', 'Professional table cloth', 3, 200.00, 120.00, 10, 2, 0),
                ('Cue Tips', 'Replacement cue tips', 4, 15.00, 8.00, 50, 10, 1)";

            await connection.ExecuteAsync(insertItemsSql);

            // Seed Tables
            var insertTablesSql = @"
                INSERT INTO Tables (Name, Status, Location, HourlyRate) VALUES
                ('Table 1', 'occupied', 'Main Hall', 25.00),
                ('Table 2', 'paused', 'Main Hall', 25.00),
                ('Table 3', 'available', 'VIP Room', 35.00),
                ('Table 4', 'reserved', 'Main Hall', 25.00),
                ('Table 5', 'available', 'Main Hall', 25.00),
                ('Table 6', 'occupied', 'VIP Room', 35.00)";

            await connection.ExecuteAsync(insertTablesSql);

            // Seed Customers
            var insertCustomersSql = @"
                INSERT INTO Customers (Name, Phone, Email, MembershipPlan, TotalSessions, TotalSpent) VALUES
                ('John Smith', '+1-555-0123', 'john.smith@email.com', 'Premium', 15, 450.00),
                ('Sarah Johnson', '+1-555-0124', 'sarah.johnson@email.com', 'VIP', 8, 320.00),
                ('Mike Wilson', '+1-555-0125', 'mike.wilson@email.com', 'Basic', 5, 125.00)";

            await connection.ExecuteAsync(insertCustomersSql);

            // Seed Customer Memberships
            var insertCustomerMembershipsSql = @"
                INSERT INTO CustomerMemberships (CustomerId, MembershipPlanId, StartDate, ExpiryDate, AmountPaid, PaymentMethod) VALUES
                (1, 3, DATEADD(MONTH, -2, GETDATE()), DATEADD(MONTH, 10, GETDATE()), 50.00, 'Credit Card'),
                (2, 4, DATEADD(MONTH, -1, GETDATE()), DATEADD(MONTH, 11, GETDATE()), 100.00, 'Cash'),
                (3, 2, DATEADD(MONTH, -3, GETDATE()), DATEADD(MONTH, 9, GETDATE()), 25.00, 'Credit Card')";

            await connection.ExecuteAsync(insertCustomerMembershipsSql);

            // Seed Sessions
            var insertSessionsSql = @"
                INSERT INTO Sessions (TableId, CustomerId, CustomerName, CustomerPhone, MembershipPlan, StartTime, TotalAmount, Discount) VALUES
                (1, 1, 'John Smith', '+1-555-0123', 'Premium', DATEADD(HOUR, -1, GETDATE()), 37.50, 10.00),
                (2, 2, 'Sarah Johnson', '+1-555-0124', 'VIP', DATEADD(HOUR, -2, GETDATE()), 42.50, 15.00),
                (6, 3, 'Mike Wilson', '+1-555-0125', 'Basic', DATEADD(MINUTE, -30, GETDATE()), 33.25, 5.00)";

            await connection.ExecuteAsync(insertSessionsSql);

            // Seed Reservations
            var insertReservationsSql = @"
                INSERT INTO Reservations (TableId, CustomerName, CustomerPhone, ReservationTime, Duration) VALUES
                (4, 'Mike Wilson', '+1-555-0126', DATEADD(HOUR, 2, GETDATE()), 2)";

            await connection.ExecuteAsync(insertReservationsSql);

            // Seed Orders
            var insertOrdersSql = @"
                INSERT INTO Orders (TableId, CustomerId, CustomerName, Items, Total, OrderType) VALUES
                (1, 1, 'John Smith', '[{""item"":""Coffee"",""quantity"":2,""price"":7.00}]', 7.00, 'table'),
                (2, 2, 'Sarah Johnson', '[{""item"":""Sandwich"",""quantity"":1,""price"":8.00}]', 8.00, 'table')";

            await connection.ExecuteAsync(insertOrdersSql);

            // Update table statuses based on sessions and reservations
            await connection.ExecuteAsync(@"
                UPDATE Tables SET Status = 'occupied' WHERE Id IN (1, 6);
                UPDATE Tables SET Status = 'paused' WHERE Id = 2;
                UPDATE Tables SET Status = 'reserved' WHERE Id = 4;");
        }
    }
}
