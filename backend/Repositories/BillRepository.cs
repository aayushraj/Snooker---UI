using System.Data;
using Dapper;
using SnookerClubApi.Data;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories
{
    public class BillRepository : IBillRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public BillRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IEnumerable<Bill>> GetAllAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT b.*, s.CustomerName as SessionCustomerName, s.CustomerPhone as SessionCustomerPhone
                FROM Bills b
                LEFT JOIN Sessions s ON b.SessionId = s.Id
                ORDER BY b.CreatedDate DESC";
            return await connection.QueryAsync<Bill>(sql);
        }

        public async Task<Bill?> GetByIdAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT b.*, s.CustomerName as SessionCustomerName, s.CustomerPhone as SessionCustomerPhone
                FROM Bills b
                LEFT JOIN Sessions s ON b.SessionId = s.Id
                WHERE b.Id = @Id";
            return await connection.QueryFirstOrDefaultAsync<Bill>(sql, new { Id = id });
        }

        public async Task<Bill> CreateAsync(Bill bill)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                INSERT INTO Bills (SessionId, CustomerId, CustomerName, CustomerPhone, SubTotal, DiscountAmount, TaxAmount, TotalAmount, PaymentMethod, Status, MembershipPlan, MembershipDiscount, CreatedDate, CreatedBy)
                VALUES (@SessionId, @CustomerId, @CustomerName, @CustomerPhone, @SubTotal, @DiscountAmount, @TaxAmount, @TotalAmount, @PaymentMethod, @Status, @MembershipPlan, @MembershipDiscount, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            bill.CreatedDate = DateTime.UtcNow;
            bill.CreatedBy = "system";
            bill.Id = await connection.QuerySingleAsync<int>(sql, bill);
            return bill;
        }

        public async Task<Bill> UpdateAsync(Bill bill)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                UPDATE Bills 
                SET SessionId = @SessionId, CustomerId = @CustomerId, CustomerName = @CustomerName, CustomerPhone = @CustomerPhone,
                    SubTotal = @SubTotal, DiscountAmount = @DiscountAmount, TaxAmount = @TaxAmount, TotalAmount = @TotalAmount,
                    PaymentMethod = @PaymentMethod, Status = @Status, PaidDate = @PaidDate, Notes = @Notes,
                    MembershipPlan = @MembershipPlan, MembershipDiscount = @MembershipDiscount,
                    ModifiedDate = @ModifiedDate, ModifiedBy = @ModifiedBy
                WHERE Id = @Id";

            bill.ModifiedDate = DateTime.UtcNow;
            bill.ModifiedBy = "system";
            await connection.ExecuteAsync(sql, bill);
            return bill;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "DELETE FROM Bills WHERE Id = @Id";
            var rowsAffected = await connection.ExecuteAsync(sql, new { Id = id });
            return rowsAffected > 0;
        }

        public async Task<IEnumerable<Bill>> GetByCustomerIdAsync(int customerId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM Bills WHERE CustomerId = @CustomerId ORDER BY CreatedDate DESC";
            return await connection.QueryAsync<Bill>(sql, new { CustomerId = customerId });
        }

        public async Task<IEnumerable<Bill>> GetBySessionIdAsync(int sessionId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM Bills WHERE SessionId = @SessionId ORDER BY CreatedDate DESC";
            return await connection.QueryAsync<Bill>(sql, new { SessionId = sessionId });
        }

        public async Task<Bill?> GetPendingBillBySessionIdAsync(int sessionId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM Bills WHERE SessionId = @SessionId AND Status = 'pending'";
            return await connection.QueryFirstOrDefaultAsync<Bill>(sql, new { SessionId = sessionId });
        }
    }
}
