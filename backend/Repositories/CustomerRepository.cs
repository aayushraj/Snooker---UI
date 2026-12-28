using Dapper;
using SnookerClubApi.Data;
using SnookerClubApi.Models;
using System.Data;
using System.Threading.Tasks;

namespace SnookerClubApi.Repositories
{
    public class CustomerRepository : ICustomerRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public CustomerRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<Customer> CreateAsync(Customer customer)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                INSERT INTO Customers (Name, Phone, Email, IsActive)
                VALUES (@Name, @Phone, @Email, @IsActive);
                SELECT CAST(SCOPE_IDENTITY() as int)";
            
            customer.Id = await connection.QuerySingleAsync<int>(sql, customer);
            return customer;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "DELETE FROM Customers WHERE Id = @Id";
            var rowsAffected = await connection.ExecuteAsync(sql, new { Id = id });
            return rowsAffected > 0;
        }

        public async Task<IEnumerable<Customer>> GetAllAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            return await connection.QueryAsync<Customer>("SELECT * FROM Customers");
        }

        public async Task<Customer> GetByIdAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            return await connection.QueryFirstOrDefaultAsync<Customer>(
                "SELECT * FROM Customers WHERE Id = @Id", 
                new { Id = id });
        }

        public async Task<Customer> GetByPhoneAsync(string phone)
        {
            using var connection = _connectionFactory.CreateConnection();
            return await connection.QueryFirstOrDefaultAsync<Customer>(
                "SELECT * FROM Customers WHERE Phone = @Phone", 
                new { Phone = phone });
        }

        public async Task<IEnumerable<Customer>> SearchAsync(string query)
        {
            using var connection = _connectionFactory.CreateConnection();
            return await connection.QueryAsync<Customer>(
                "SELECT * FROM Customers WHERE Name LIKE @Query OR Phone LIKE @Query",
                new { Query = $"%{query}%" });
        }

        public async Task<Customer> UpdateAsync(Customer customer)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                UPDATE Customers SET
                Name = @Name,
                Phone = @Phone,
                Email = @Email,
                IsActive = @IsActive
                WHERE Id = @Id";
            
            await connection.ExecuteAsync(sql, customer);
            return customer;
        }
    }
}