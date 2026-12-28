using System.Data;
using Dapper;
using SnookerClubApi.Data;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories
{
    public class ReservationRepository : IReservationRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public ReservationRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IEnumerable<Reservation>> GetAllAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM Reservations ORDER BY CreatedDate DESC";
            return await connection.QueryAsync<Reservation>(sql);
        }

        public async Task<Reservation?> GetByIdAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM Reservations WHERE Id = @Id";
            return await connection.QueryFirstOrDefaultAsync<Reservation>(sql, new { Id = id });
        }

        public async Task<Reservation> CreateAsync(Reservation reservation)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                INSERT INTO Reservations (TableId, CustomerName, CustomerPhone, ReservationTime, Duration, Status, CreatedDate, CreatedBy)
                VALUES (@TableId, @CustomerName, @CustomerPhone, @ReservationTime, @Duration, @Status, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            reservation.CreatedDate = DateTime.UtcNow;
            reservation.CreatedBy = "system";
            reservation.Id = await connection.QuerySingleAsync<int>(sql, reservation);
            return reservation;
        }

        public async Task<Reservation> UpdateAsync(Reservation reservation)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                UPDATE Reservations
                SET TableId = @TableId, CustomerName = @CustomerName, CustomerPhone = @CustomerPhone,
                    ReservationTime = @ReservationTime, Duration = @Duration, Status = @Status,
                    ModifiedDate = @ModifiedDate, ModifiedBy = @ModifiedBy
                WHERE Id = @Id";

            reservation.ModifiedDate = DateTime.UtcNow;
            reservation.ModifiedBy = "system";
            await connection.ExecuteAsync(sql, reservation);
            return reservation;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "DELETE FROM Reservations WHERE Id = @Id";
            var rowsAffected = await connection.ExecuteAsync(sql, new { Id = id });
            return rowsAffected > 0;
        }
    }
}
