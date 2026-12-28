using System.Data;
using Dapper;
using SnookerClubApi.Data;
using SnookerClubApi.Models;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services
{
    public class BillingService : IBillingService
    {
        private readonly IBillRepository _billRepository;
        private readonly IDbConnectionFactory _connectionFactory;

        public BillingService(IBillRepository billRepository, IDbConnectionFactory connectionFactory)
        {
            _billRepository = billRepository;
            _connectionFactory = connectionFactory;
        }

        public async Task<IEnumerable<Bill>> GetAllBillsAsync()
        {
            return await _billRepository.GetAllAsync();
        }

        public async Task<Bill?> GetBillByIdAsync(int id)
        {
            return await _billRepository.GetByIdAsync(id);
        }

        public async Task<Bill> CreateBillAsync(Bill bill)
        {
            return await _billRepository.CreateAsync(bill);
        }

        public async Task<Bill> UpdateBillAsync(Bill bill)
        {
            return await _billRepository.UpdateAsync(bill);
        }

        public async Task<bool> DeleteBillAsync(int id)
        {
            return await _billRepository.DeleteAsync(id);
        }

        public async Task<IEnumerable<Bill>> GetBillsByCustomerIdAsync(int customerId)
        {
            return await _billRepository.GetByCustomerIdAsync(customerId);
        }

        public async Task<Bill?> GetPendingBillBySessionIdAsync(int sessionId)
        {
            return await _billRepository.GetPendingBillBySessionIdAsync(sessionId);
        }

        public async Task<Bill> GenerateBillForSessionAsync(int sessionId, string paymentMethod)
        {
            using var connection = _connectionFactory.CreateConnection();
            connection.Open();

            // Get session details
            var sessionSql = @"
                SELECT s.*, t.HourlyRate, c.MembershipPlan, c.Name as CustomerName, c.Phone as CustomerPhone
                FROM Sessions s
                LEFT JOIN Tables t ON s.TableId = t.Id
                LEFT JOIN Customers c ON s.CustomerId = c.Id
                WHERE s.Id = @SessionId";

            var session = await connection.QueryFirstOrDefaultAsync<dynamic>(sessionSql, new { SessionId = sessionId });
            if (session == null)
                throw new InvalidOperationException("Session not found");

            // Calculate session amount
            var sessionAmount = await CalculateSessionAmountAsync(sessionId);
            
            // Calculate membership discount
            var membershipDiscount = await CalculateMembershipDiscountAsync(session.CustomerId, sessionAmount);
            
            var subTotal = sessionAmount;
            var discountAmount = membershipDiscount;
            var taxAmount = subTotal * 0.10m; // 10% tax
            var totalAmount = subTotal - discountAmount + taxAmount;

            var bill = new Bill
            {
                SessionId = sessionId,
                CustomerId = session.CustomerId,
                CustomerName = session.CustomerName ?? "Walk-in Customer",
                CustomerPhone = session.CustomerPhone ?? "",
                SubTotal = subTotal,
                DiscountAmount = discountAmount,
                TaxAmount = taxAmount,
                TotalAmount = totalAmount,
                PaymentMethod = paymentMethod,
                Status = "pending",
                MembershipPlan = session.MembershipPlan,
                MembershipDiscount = membershipDiscount
            };

            return await _billRepository.CreateAsync(bill);
        }

        public async Task<Bill> PayBillAsync(int billId, string paymentMethod)
        {
            var bill = await _billRepository.GetByIdAsync(billId);
            if (bill == null)
                throw new InvalidOperationException("Bill not found");

            bill.Status = "paid";
            bill.PaymentMethod = paymentMethod;
            bill.PaidDate = DateTime.UtcNow;

            return await _billRepository.UpdateAsync(bill);
        }

        public async Task<decimal> CalculateSessionAmountAsync(int sessionId)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT s.*, t.HourlyRate
                FROM Sessions s
                LEFT JOIN Tables t ON s.TableId = t.Id
                WHERE s.Id = @SessionId";

            var session = await connection.QueryFirstOrDefaultAsync<dynamic>(sql, new { SessionId = sessionId });
            if (session == null)
                return 0;

            var startTime = session.StartTime;
            var endTime = session.EndTime ?? DateTime.UtcNow;
            var pausedTime = session.PausedTime;

            var totalMinutes = (endTime - startTime).TotalMinutes - pausedTime;
            var hours = Math.Ceiling(totalMinutes / 60.0);
            var amount = (decimal)hours * session.HourlyRate;

            return Math.Max(amount, 0);
        }

        public async Task<decimal> CalculateMembershipDiscountAsync(int customerId, decimal amount)
        {
            using var connection = _connectionFactory.CreateConnection();
            var sql = @"
                SELECT mp.DiscountPercentage
                FROM Customers c
                LEFT JOIN CustomerMemberships cm ON c.Id = cm.CustomerId
                LEFT JOIN MembershipPlans mp ON cm.MembershipPlanId = mp.Id
                WHERE c.Id = @CustomerId 
                AND cm.IsActive = 1 
                AND cm.ExpiryDate > GETDATE()
                AND mp.IsActive = 1";

            var discountPercentage = await connection.QueryFirstOrDefaultAsync<decimal?>(sql, new { CustomerId = customerId });
            
            if (discountPercentage.HasValue)
            {
                return amount * (discountPercentage.Value / 100);
            }

            return 0;
        }
    }
}
