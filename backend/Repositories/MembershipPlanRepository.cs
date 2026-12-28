// In Repositories/MembershipPlanRepository.cs
using Dapper;
using SnookerClubApi.Data;
using SnookerClubApi.Models;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace SnookerClubApi.Repositories
{
    public class MembershipPlanRepository : IMembershipPlanRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public MembershipPlanRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IEnumerable<MembershipPlan>> GetAllAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM MembershipPlans";
            return await connection.QueryAsync<MembershipPlan>(sql);
        }

        public async Task<IEnumerable<MembershipPlan>> GetActivePlansAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM MembershipPlans WHERE IsActive = 1";
            return await connection.QueryAsync<MembershipPlan>(sql);
        }

        public async Task<MembershipPlan?> GetByIdAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "SELECT * FROM MembershipPlans WHERE Id = @Id";
            return await connection.QueryFirstOrDefaultAsync<MembershipPlan>(sql, new { Id = id });
        }

        public async Task<MembershipPlan> CreateAsync(MembershipPlan membershipPlan)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"INSERT INTO MembershipPlans (...) VALUES (...); SELECT CAST(SCOPE_IDENTITY() as int)";
            membershipPlan.Id = await connection.QuerySingleAsync<int>(sql, membershipPlan);
            return membershipPlan;
        }

        public async Task<MembershipPlan> UpdateAsync(MembershipPlan membershipPlan)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"UPDATE MembershipPlans SET ... WHERE Id = @Id";
            await connection.ExecuteAsync(sql, membershipPlan);
            return membershipPlan;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "DELETE FROM MembershipPlans WHERE Id = @Id";
            var rowsAffected = await connection.ExecuteAsync(sql, new { Id = id });
            return rowsAffected > 0;
        }

        public async Task AddTierAsync(int planId, MembershipTier tier)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"INSERT INTO MembershipTiers (...) VALUES (...)";
            await connection.ExecuteAsync(sql, new { MembershipPlanId = planId });
        }

        public async Task UpdateTierAsync(MembershipTier tier)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"UPDATE MembershipTiers SET ... WHERE Id = @Id";
            await connection.ExecuteAsync(sql, tier);
        }

        public async Task RemoveTierAsync(int tierId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = "DELETE FROM MembershipTiers WHERE Id = @Id";
            await connection.ExecuteAsync(sql, new { Id = tierId });
        }
    }
}