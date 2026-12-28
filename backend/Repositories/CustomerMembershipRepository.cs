using Dapper;
using SnookerClubApi.Data;
using SnookerClubApi.Models;
using System.Data;
using System.Threading.Tasks;

namespace SnookerClubApi.Repositories
{
    public class CustomerMembershipRepository : ICustomerMembershipRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public CustomerMembershipRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<CustomerMembership> CreateAsync(CustomerMembership membership)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                INSERT INTO CustomerMemberships 
                (CustomerId, MembershipPlanId, StartDate, ExpiryDate, IsActive, CurrentTierId, GamesPlayed)
                VALUES 
                (@CustomerId, @MembershipPlanId, @StartDate, @ExpiryDate, @IsActive, @CurrentTierId, @GamesPlayed);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            membership.Id = await connection.QuerySingleAsync<int>(sql, membership);
            return membership;
        }

        public async Task<CustomerMembership> UpdateAsync(CustomerMembership membership)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                UPDATE CustomerMemberships SET
                CustomerId = @CustomerId,
                MembershipPlanId = @MembershipPlanId,
                StartDate = @StartDate,
                ExpiryDate = @ExpiryDate,
                IsActive = @IsActive,
                CurrentTierId = @CurrentTierId,
                GamesPlayed = @GamesPlayed
                WHERE Id = @Id";

            await connection.ExecuteAsync(sql, membership);
            return membership;
        }

        public async Task<CustomerMembership?> GetActiveMembershipAsync(int customerId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT * FROM CustomerMemberships 
                WHERE CustomerId = @CustomerId 
                AND IsActive = 1 
                AND ExpiryDate > GETUTCDATE()";

            return await connection.QueryFirstOrDefaultAsync<CustomerMembership>(sql, new { CustomerId = customerId });
        }

        public async Task<bool> DeactivateMembershipAsync(int membershipId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "UPDATE CustomerMemberships SET IsActive = 0 WHERE Id = @Id";
            var rowsAffected = await connection.ExecuteAsync(sql, new { Id = membershipId });
            return rowsAffected > 0;
        }

        public async Task<CustomerMembership?> GetByIdAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM CustomerMemberships WHERE Id = @Id";
            return await connection.QueryFirstOrDefaultAsync<CustomerMembership>(sql, new { Id = id });
        }
        public async Task<CustomerMembership> UpgradeTierAsync(int customerId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT cm.* FROM CustomerMemberships cm
                INNER JOIN MembershipTiers mt ON cm.CurrentTierId = mt.Id
                WHERE cm.CustomerId = @CustomerId AND cm.IsActive = 1
                ORDER BY mt.GamesRequired DESC";
            
            return await connection.QueryFirstOrDefaultAsync<CustomerMembership>(sql, new { CustomerId = customerId });
        }



        public async Task ActivateMembershipAsync(int customerId, int membershipPlanId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                INSERT INTO CustomerMemberships 
                (CustomerId, MembershipPlanId, StartDate, ExpiryDate, IsActive, CurrentTierId, GamesPlayed)
                VALUES 
                (@CustomerId, @MembershipPlanId, GETUTCDATE(), DATEADD(YEAR, 1, GETUTCDATE()), 1, 1, 0)";
            
            await connection.ExecuteAsync(sql, new { CustomerId = customerId, MembershipPlanId = membershipPlanId });
        }

        public async Task RecordGamePlayedAsync(int customerMembershipId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "UPDATE CustomerMemberships SET GamesPlayed = GamesPlayed + 1 WHERE Id = @Id";
            await connection.ExecuteAsync(sql, new { Id = customerMembershipId });
        }

        public async Task UpdateTierAsync(int customerMembershipId, int newTierId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "UPDATE CustomerMemberships SET CurrentTierId = @TierId WHERE Id = @Id";
            await connection.ExecuteAsync(sql, new { Id = customerMembershipId, TierId = newTierId });
        }
    }
}