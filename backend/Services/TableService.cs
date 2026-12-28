using System.Data;
using Dapper;
using SnookerClubApi.Data;
using SnookerClubApi.Models;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services
{
    public class TableService : ITableService
    {
        private readonly ITableRepository _tableRepository;
        private readonly IDbConnectionFactory _connectionFactory;

        public TableService(ITableRepository tableRepository, IDbConnectionFactory connectionFactory)
        {
            _tableRepository = tableRepository;
            _connectionFactory = connectionFactory;
        }

        public async Task<IEnumerable<Table>> GetAllTablesAsync()
        {
            return await _tableRepository.GetAllAsync();
        }

        public async Task<Table?> GetTableByIdAsync(int id)
        {
            return await _tableRepository.GetByIdAsync(id);
        }

        public async Task<Table> CreateTableAsync(Table table)
        {
            return await _tableRepository.CreateAsync(table);
        }

        public async Task<Table> UpdateTableAsync(Table table)
        {
            return await _tableRepository.UpdateAsync(table);
        }

        public async Task<bool> DeleteTableAsync(int id)
        {
            return await _tableRepository.DeleteAsync(id);
        }

        public async Task<bool> StartSessionAsync(int tableId, Session session)
        {
            using var connection = _connectionFactory.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                // Check if table is available
                var table = await _tableRepository.GetByIdAsync(tableId);
                if (table == null || table.Status != "available")
                    return false;

                // Create session
                var sessionSql = @"
                    INSERT INTO Sessions (TableId, CustomerId, CustomerName, CustomerPhone, MembershipPlan, StartTime, Status, CreatedDate, CreatedBy)
                    VALUES (@TableId, @CustomerId, @CustomerName, @CustomerPhone, @MembershipPlan, @StartTime, 'active', @CreatedDate, @CreatedBy);
                    SELECT CAST(SCOPE_IDENTITY() as int)";

                session.TableId = tableId;
                session.StartTime = DateTime.UtcNow;
                session.Status = "active";
                session.CreatedDate = DateTime.UtcNow;
                session.CreatedBy = "system";
                session.Id = await connection.QuerySingleAsync<int>(sessionSql, session, transaction);

                // Update table status
                await _tableRepository.UpdateStatusAsync(tableId, "occupied");

                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        public async Task<bool> EndSessionAsync(int tableId)
        {
            using var connection = _connectionFactory.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                // End session
                var endSessionSql = @"
                    UPDATE Sessions
                    SET EndTime = @EndTime, Status = 'ended', ModifiedDate = @ModifiedDate, ModifiedBy = @ModifiedBy
                    WHERE TableId = @TableId AND Status = 'active'";

                await connection.ExecuteAsync(endSessionSql, new { TableId = tableId, EndTime = DateTime.UtcNow, ModifiedDate = DateTime.UtcNow, ModifiedBy = "system" }, transaction);

                // Update table status
                await _tableRepository.UpdateStatusAsync(tableId, "available");

                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        public async Task<bool> PauseSessionAsync(int tableId)
        {
            using var connection = _connectionFactory.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                // Update session with paused time
                var pauseSessionSql = @"
                    UPDATE Sessions
                    SET PausedTime = PausedTime + DATEDIFF(MINUTE, StartTime, GETDATE()), ModifiedDate = @ModifiedDate, ModifiedBy = @ModifiedBy
                    WHERE TableId = @TableId AND Status = 'active'";

                await connection.ExecuteAsync(pauseSessionSql, new { TableId = tableId, ModifiedDate = DateTime.UtcNow, ModifiedBy = "system" }, transaction);

                // Update table status
                await _tableRepository.UpdateStatusAsync(tableId, "paused");

                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        public async Task<bool> ResumeSessionAsync(int tableId)
        {
            using var connection = _connectionFactory.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                // Update session start time
                var resumeSessionSql = @"
                    UPDATE Sessions
                    SET StartTime = GETDATE(), ModifiedDate = @ModifiedDate, ModifiedBy = @ModifiedBy
                    WHERE TableId = @TableId AND Status = 'active'";

                await connection.ExecuteAsync(resumeSessionSql, new { TableId = tableId, ModifiedDate = DateTime.UtcNow, ModifiedBy = "system" }, transaction);

                // Update table status
                await _tableRepository.UpdateStatusAsync(tableId, "occupied");

                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        public async Task<bool> TransferSessionAsync(int fromTableId, int toTableId)
        {
            using var connection = _connectionFactory.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                // Get current session
                var sessionSql = "SELECT * FROM Sessions WHERE TableId = @TableId AND Status = 'active'";
                var session = await connection.QueryFirstOrDefaultAsync<Session>(sessionSql, new { TableId = fromTableId }, transaction);

                if (session == null)
                    return false;

                // Check if target table is available
                var targetTable = await _tableRepository.GetByIdAsync(toTableId);
                if (targetTable == null || targetTable.Status != "available")
                    return false;

                // Update session table
                var updateSessionSql = "UPDATE Sessions SET TableId = @NewTableId, ModifiedDate = @ModifiedDate, ModifiedBy = @ModifiedBy WHERE Id = @SessionId";
                await connection.ExecuteAsync(updateSessionSql, new { NewTableId = toTableId, SessionId = session.Id, ModifiedDate = DateTime.UtcNow, ModifiedBy = "system" }, transaction);

                // Update table statuses
                await _tableRepository.UpdateStatusAsync(fromTableId, "available");
                await _tableRepository.UpdateStatusAsync(toTableId, "occupied");

                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        public async Task<bool> CreateReservationAsync(int tableId, Reservation reservation)
        {
            using var connection = _connectionFactory.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                // Check if table is available
                var table = await _tableRepository.GetByIdAsync(tableId);
                if (table == null || table.Status != "available")
                    return false;

                // Create reservation
                var reservationSql = @"
                    INSERT INTO Reservations (TableId, CustomerName, CustomerPhone, ReservationTime, Duration, Status, CreatedDate, CreatedBy)
                    VALUES (@TableId, @CustomerName, @CustomerPhone, @ReservationTime, @Duration, 'active', @CreatedDate, @CreatedBy);
                    SELECT CAST(SCOPE_IDENTITY() as int)";

                reservation.TableId = tableId;
                reservation.Status = "active";
                reservation.CreatedDate = DateTime.UtcNow;
                reservation.CreatedBy = "system";
                reservation.Id = await connection.QuerySingleAsync<int>(reservationSql, reservation, transaction);

                // Update table status
                await _tableRepository.UpdateStatusAsync(tableId, "reserved");

                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        public async Task<bool> CancelReservationAsync(int tableId)
        {
            using var connection = _connectionFactory.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                // Cancel reservation
                var cancelReservationSql = @"
                    UPDATE Reservations
                    SET Status = 'cancelled', ModifiedDate = @ModifiedDate, ModifiedBy = @ModifiedBy
                    WHERE TableId = @TableId AND Status = 'active'";

                await connection.ExecuteAsync(cancelReservationSql, new { TableId = tableId, ModifiedDate = DateTime.UtcNow, ModifiedBy = "system" }, transaction);

                // Update table status
                await _tableRepository.UpdateStatusAsync(tableId, "available");

                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }
    }
}
