using System.Data;
using Dapper;
using SnookerClubApi.Data;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories
{
    public class TableRepository : ITableRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public TableRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IEnumerable<Table>> GetAllAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT t.*,
                       s.Id as SessionId, s.CustomerName, s.CustomerPhone, s.MembershipPlan,
                       s.StartTime, s.PausedTime, s.TotalAmount, s.Discount,
                       r.Id as ReservationId, r.CustomerName as ReservationCustomerName,
                       r.CustomerPhone as ReservationCustomerPhone, r.ReservationTime, r.Duration
                FROM Tables t
                LEFT JOIN Sessions s ON t.Id = s.TableId AND s.Status = 'active'
                LEFT JOIN Reservations r ON t.Id = r.TableId AND r.Status = 'active'
                ORDER BY t.Id";

            var tableDictionary = new Dictionary<int, Table>();

            await connection.QueryAsync<Table, Session, Reservation, Table>(
                sql,
                (table, session, reservation) =>
                {
                    if (!tableDictionary.TryGetValue(table.Id, out var existingTable))
                    {
                        existingTable = table;
                        tableDictionary.Add(table.Id, existingTable);
                    }

                    if (session != null)
                    {
                        existingTable.CurrentSession = session;
                    }

                    if (reservation != null)
                    {
                        existingTable.Reservation = reservation;
                    }

                    return existingTable;
                },
                splitOn: "SessionId,ReservationId");

            return tableDictionary.Values;
        }

        public async Task<Table?> GetByIdAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT t.*,
                       s.Id as SessionId, s.CustomerName, s.CustomerPhone, s.MembershipPlan,
                       s.StartTime, s.PausedTime, s.TotalAmount, s.Discount,
                       r.Id as ReservationId, r.CustomerName as ReservationCustomerName,
                       r.CustomerPhone as ReservationCustomerPhone, r.ReservationTime, r.Duration
                FROM Tables t
                LEFT JOIN Sessions s ON t.Id = s.TableId AND s.Status = 'active'
                LEFT JOIN Reservations r ON t.Id = r.TableId AND r.Status = 'active'
                WHERE t.Id = @Id";

            Table? result = null;
            await connection.QueryAsync<Table, Session, Reservation, Table>(
                sql,
                (table, session, reservation) =>
                {
                    if (result == null)
                    {
                        result = table;
                    }

                    if (session != null)
                    {
                        result.CurrentSession = session;
                    }

                    if (reservation != null)
                    {
                        result.Reservation = reservation;
                    }

                    return result;
                },
                new { Id = id },
                splitOn: "SessionId,ReservationId");

            return result;
        }

        public async Task<Table> CreateAsync(Table table)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                INSERT INTO Tables (Name, Status, Location, HourlyRate, CreatedDate, CreatedBy)
                VALUES (@Name, @Status, @Location, @HourlyRate, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            table.CreatedDate = DateTime.UtcNow;
            table.CreatedBy = "system";
            table.Id = await connection.QuerySingleAsync<int>(sql, table);
            return table;
        }

        public async Task<Table> UpdateAsync(Table table)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                UPDATE Tables
                SET Name = @Name, Status = @Status, Location = @Location,
                    HourlyRate = @HourlyRate, ModifiedDate = @ModifiedDate, ModifiedBy = @ModifiedBy
                WHERE Id = @Id";

            table.ModifiedDate = DateTime.UtcNow;
            table.ModifiedBy = "system";
            await connection.ExecuteAsync(sql, table);
            return table;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "DELETE FROM Tables WHERE Id = @Id";
            var rowsAffected = await connection.ExecuteAsync(sql, new { Id = id });
            return rowsAffected > 0;
        }

        public async Task<IEnumerable<Table>> GetAvailableTablesAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM Tables WHERE Status = 'available' ORDER BY Id";
            return await connection.QueryAsync<Table>(sql);
        }

        public async Task<bool> UpdateStatusAsync(int id, string status)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "UPDATE Tables SET Status = @Status, ModifiedDate = @ModifiedDate, ModifiedBy = @ModifiedBy WHERE Id = @Id";
            var rowsAffected = await connection.ExecuteAsync(sql, new { Id = id, Status = status, ModifiedDate = DateTime.UtcNow, ModifiedBy = "system" });
            return rowsAffected > 0;
        }
    }
}
