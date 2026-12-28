using System.Data;
using Dapper;
using SnookerClubApi.Data;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories
{
    public class OrderRepository : IOrderRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public OrderRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IEnumerable<Order>> GetAllAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM Orders ORDER BY CreatedDate DESC";
            return await connection.QueryAsync<Order>(sql);
        }

        public async Task<Order?> GetByIdAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM Orders WHERE Id = @Id";
            return await connection.QueryFirstOrDefaultAsync<Order>(sql, new { Id = id });
        }

        public async Task<Order> CreateAsync(Order order)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                INSERT INTO Orders (TableId, CustomerId, CustomerName, Items, Total, Status, OrderType, CreatedDate, CreatedBy)
                VALUES (@TableId, @CustomerId, @CustomerName, @Items, @Total, @Status, @OrderType, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            order.CreatedDate = DateTime.UtcNow;
            order.CreatedBy = "system";
            order.Id = await connection.QuerySingleAsync<int>(sql, order);
            return order;
        }

        public async Task<Order> UpdateAsync(Order order)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                UPDATE Orders 
                SET TableId = @TableId, CustomerId = @CustomerId, CustomerName = @CustomerName, Items = @Items, 
                    Total = @Total, Status = @Status, OrderType = @OrderType,
                    ModifiedDate = @ModifiedDate, ModifiedBy = @ModifiedBy
                WHERE Id = @Id";

            order.ModifiedDate = DateTime.UtcNow;
            order.ModifiedBy = "system";
            await connection.ExecuteAsync(sql, order);
            return order;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "DELETE FROM Orders WHERE Id = @Id";
            var rowsAffected = await connection.ExecuteAsync(sql, new { Id = id });
            return rowsAffected > 0;
        }

        public async Task<IEnumerable<Order>> GetByTableIdAsync(int tableId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM Orders WHERE TableId = @TableId ORDER BY CreatedDate DESC";
            return await connection.QueryAsync<Order>(sql, new { TableId = tableId });
        }
    }
}
