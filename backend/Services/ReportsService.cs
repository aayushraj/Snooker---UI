using System.Data;
using Dapper;
using SnookerClubApi.Data;

namespace SnookerClubApi.Services
{
    public class ReportsService : IReportsService
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public ReportsService(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<object> GetDailyRevenueReportAsync(DateTime date)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT 
                    COUNT(DISTINCT b.Id) as TotalBills,
                    SUM(b.TotalAmount) as TotalRevenue,
                    SUM(b.DiscountAmount) as TotalDiscounts,
                    SUM(b.TaxAmount) as TotalTax,
                    COUNT(DISTINCT b.CustomerId) as UniqueCustomers,
                    AVG(b.TotalAmount) as AverageBillAmount
                FROM Bills b
                WHERE CAST(b.CreatedDate AS DATE) = @Date
                AND b.Status = 'paid'";

            var result = await connection.QueryFirstOrDefaultAsync<dynamic>(sql, new { Date = date.Date });
            return result ?? new { TotalBills = 0, TotalRevenue = 0, TotalDiscounts = 0, TotalTax = 0, UniqueCustomers = 0, AverageBillAmount = 0 };
        }

        public async Task<object> GetMonthlyRevenueReportAsync(int year, int month)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT 
                    DAY(b.CreatedDate) as Day,
                    COUNT(DISTINCT b.Id) as TotalBills,
                    SUM(b.TotalAmount) as DailyRevenue,
                    COUNT(DISTINCT b.CustomerId) as UniqueCustomers
                FROM Bills b
                WHERE YEAR(b.CreatedDate) = @Year 
                AND MONTH(b.CreatedDate) = @Month
                AND b.Status = 'paid'
                GROUP BY DAY(b.CreatedDate)
                ORDER BY Day";

            var dailyData = await connection.QueryAsync<dynamic>(sql, new { Year = year, Month = month });
            
            var summarySql = @"
                SELECT 
                    COUNT(DISTINCT b.Id) as TotalBills,
                    SUM(b.TotalAmount) as TotalRevenue,
                    SUM(b.DiscountAmount) as TotalDiscounts,
                    COUNT(DISTINCT b.CustomerId) as UniqueCustomers
                FROM Bills b
                WHERE YEAR(b.CreatedDate) = @Year 
                AND MONTH(b.CreatedDate) = @Month
                AND b.Status = 'paid'";

            var summary = await connection.QueryFirstOrDefaultAsync<dynamic>(summarySql, new { Year = year, Month = month });

            return new
            {
                Summary = summary ?? new { TotalBills = 0, TotalRevenue = 0, TotalDiscounts = 0, UniqueCustomers = 0 },
                DailyData = dailyData
            };
        }

        public async Task<object> GetCustomerReportAsync(DateTime? startDate = null, DateTime? endDate = null)
        {
            using var connection = _connectionFactory.CreateConnection();
            var whereClause = "";
            var parameters = new DynamicParameters();

            if (startDate.HasValue && endDate.HasValue)
            {
                whereClause = "WHERE c.CreatedDate BETWEEN @StartDate AND @EndDate";
                parameters.Add("@StartDate", startDate.Value);
                parameters.Add("@EndDate", endDate.Value);
            }

            var sql = $@"
                SELECT 
                    c.MembershipPlan,
                    COUNT(c.Id) as CustomerCount,
                    AVG(c.TotalSessions) as AvgSessions,
                    AVG(c.TotalSpent) as AvgSpent,
                    SUM(c.TotalSpent) as TotalSpent
                FROM Customers c
                {whereClause}
                GROUP BY c.MembershipPlan
                ORDER BY TotalSpent DESC";

            var result = await connection.QueryAsync<dynamic>(sql, parameters);
            return result;
        }

        public async Task<object> GetTableUtilizationReportAsync(DateTime? startDate = null, DateTime? endDate = null)
        {
            using var connection = _connectionFactory.CreateConnection();
            var whereClause = "";
            var parameters = new DynamicParameters();

            if (startDate.HasValue && endDate.HasValue)
            {
                whereClause = "AND s.StartTime BETWEEN @StartDate AND @EndDate";
                parameters.Add("@StartDate", startDate.Value);
                parameters.Add("@EndDate", endDate.Value);
            }

            var sql = $@"
                SELECT 
                    t.Name as TableName,
                    t.Location,
                    COUNT(s.Id) as TotalSessions,
                    SUM(DATEDIFF(MINUTE, s.StartTime, ISNULL(s.EndTime, GETDATE()))) as TotalMinutes,
                    AVG(DATEDIFF(MINUTE, s.StartTime, ISNULL(s.EndTime, GETDATE()))) as AvgSessionMinutes,
                    SUM(s.TotalAmount) as TotalRevenue
                FROM Tables t
                LEFT JOIN Sessions s ON t.Id = s.TableId {whereClause}
                GROUP BY t.Id, t.Name, t.Location
                ORDER BY TotalRevenue DESC";

            var result = await connection.QueryAsync<dynamic>(sql, parameters);
            return result;
        }

        public async Task<object> GetMembershipReportAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT 
                    mp.Name as PlanName,
                    COUNT(cm.Id) as ActiveMemberships,
                    COUNT(CASE WHEN cm.ExpiryDate < GETDATE() THEN 1 END) as ExpiredMemberships,
                    AVG(cm.AmountPaid) as AvgAmountPaid,
                    SUM(cm.AmountPaid) as TotalRevenue
                FROM MembershipPlans mp
                LEFT JOIN CustomerMemberships cm ON mp.Id = cm.MembershipPlanId
                WHERE mp.IsActive = 1
                GROUP BY mp.Id, mp.Name
                ORDER BY TotalRevenue DESC";

            var result = await connection.QueryAsync<dynamic>(sql);
            return result;
        }

        public async Task<object> GetInventoryReportAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT 
                    ic.Name as CategoryName,
                    i.Name as ItemName,
                    i.StockQuantity,
                    i.MinimumStock,
                    i.Price,
                    i.CostPrice,
                    (i.StockQuantity * i.Price) as StockValue,
                    CASE WHEN i.StockQuantity <= i.MinimumStock THEN 'Low Stock' ELSE 'In Stock' END as StockStatus
                FROM Items i
                LEFT JOIN ItemCategories ic ON i.CategoryId = ic.Id
                WHERE i.IsActive = 1
                ORDER BY i.StockQuantity ASC";

            var result = await connection.QueryAsync<dynamic>(sql);
            return result;
        }

        public async Task<object> GetProcurementReportAsync(DateTime? startDate = null, DateTime? endDate = null)
        {
            using var connection = _connectionFactory.CreateConnection();
            var whereClause = "";
            var parameters = new DynamicParameters();

            if (startDate.HasValue && endDate.HasValue)
            {
                whereClause = "WHERE p.OrderDate BETWEEN @StartDate AND @EndDate";
                parameters.Add("@StartDate", startDate.Value);
                parameters.Add("@EndDate", endDate.Value);
            }

            var sql = $@"
                SELECT 
                    p.SupplierName,
                    COUNT(p.Id) as TotalOrders,
                    SUM(p.TotalAmount) as TotalSpent,
                    AVG(p.TotalAmount) as AvgOrderValue,
                    p.Status
                FROM Procurements p
                {whereClause}
                GROUP BY p.SupplierName, p.Status
                ORDER BY TotalSpent DESC";

            var result = await connection.QueryAsync<dynamic>(sql, parameters);
            return result;
        }

        public async Task<object> GetTopCustomersReportAsync(int top = 10)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT TOP (@Top)
                    c.Name,
                    c.Phone,
                    c.MembershipPlan,
                    c.TotalSessions,
                    c.TotalSpent,
                    COUNT(b.Id) as TotalBills,
                    AVG(b.TotalAmount) as AvgBillAmount
                FROM Customers c
                LEFT JOIN Bills b ON c.Id = b.CustomerId
                GROUP BY c.Id, c.Name, c.Phone, c.MembershipPlan, c.TotalSessions, c.TotalSpent
                ORDER BY c.TotalSpent DESC";

            var result = await connection.QueryAsync<dynamic>(sql, new { Top = top });
            return result;
        }

        public async Task<object> GetSessionReportAsync(DateTime? startDate = null, DateTime? endDate = null)
        {
            using var connection = _connectionFactory.CreateConnection();
            var whereClause = "";
            var parameters = new DynamicParameters();

            if (startDate.HasValue && endDate.HasValue)
            {
                whereClause = "WHERE s.StartTime BETWEEN @StartDate AND @EndDate";
                parameters.Add("@StartDate", startDate.Value);
                parameters.Add("@EndDate", endDate.Value);
            }

            var sql = $@"
                SELECT 
                    s.Status,
                    COUNT(s.Id) as SessionCount,
                    AVG(DATEDIFF(MINUTE, s.StartTime, ISNULL(s.EndTime, GETDATE()))) as AvgDurationMinutes,
                    SUM(s.TotalAmount) as TotalRevenue,
                    AVG(s.TotalAmount) as AvgSessionAmount
                FROM Sessions s
                {whereClause}
                GROUP BY s.Status
                ORDER BY SessionCount DESC";

            var result = await connection.QueryAsync<dynamic>(sql, parameters);
            return result;
        }
    }
}
