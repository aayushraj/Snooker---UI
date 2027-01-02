using SnookerClubApi.Repositories;

namespace SnookerClubApi.Models;

/// <summary>Columns every business table has. Status 0 always means deleted.</summary>
public abstract class BaseEntity
{
    public DateTime CreatedDate { get; set; }
    public int CreatedBy { get; set; }
    public DateTime ModifiedDate { get; set; }
    public int ModifiedBy { get; set; }
    public int Status { get; set; }
}

public class User : BaseEntity
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string? PasswordHash { get; set; }
    public string FullName { get; set; } = "";
    public string? Mobile { get; set; }
    public bool MustChangePassword { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockedUntil { get; set; }
    public DateTime? LastLoginDate { get; set; }
}

public class Role : BaseEntity
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = "";
    public int HierarchyLevel { get; set; }
    public bool IsSystemRole { get; set; }
}

public class TableRate : BaseEntity
{
    public int TableRateId { get; set; }
    public string RateName { get; set; } = "";
    public int ChargeBy { get; set; }
    public decimal RatePerFrame { get; set; }
    public decimal RatePerMinute { get; set; }
    public int MinimumType { get; set; }
    public int MinimumMinutes { get; set; }
    public decimal MinimumAmount { get; set; }
}

/// <summary>A snooker table together with its current rate.</summary>
public class SnookerTable : BaseEntity
{
    public int TableId { get; set; }
    public string TableNumber { get; set; } = "";
    public string? TableName { get; set; }
    public int TableRateId { get; set; }
    public string QrCode { get; set; } = "";
    public string RateName { get; set; } = "";
    public int ChargeBy { get; set; }
    public decimal RatePerFrame { get; set; }
    public decimal RatePerMinute { get; set; }
    public int MinimumType { get; set; }
    public int MinimumMinutes { get; set; }
    public decimal MinimumAmount { get; set; }

    public string Label => string.IsNullOrWhiteSpace(TableName) ? $"Table {TableNumber}" : TableName;
}

public static class TableStatus { public const int InService = 1, Maintenance = 2, OutOfOrder = 3; }

public class TableSession : BaseEntity
{
    public int SessionId { get; set; }
    public string SessionCode { get; set; } = "";
    public int TableId { get; set; }
    public int CustomerId { get; set; }
    public int? ReservationId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int? TableRateId { get; set; }
    public int ChargeBy { get; set; }
    public decimal RatePerFrame { get; set; }
    public int Frames { get; set; }
    public decimal RatePerMinute { get; set; }
    public int MinimumType { get; set; }
    public int MinimumMinutes { get; set; }
    public decimal MinimumAmount { get; set; }
    public int ChargeBlockMinutes { get; set; }
    public int? PlayedMinutes { get; set; }
    public decimal? TableCharge { get; set; }
    public string? CancelReason { get; set; }
    public string? GuestName { get; set; }
    public int? GuestDeviceId { get; set; }
    /// <summary>What the customer typed to say they are a member, until the staff answer.</summary>
    public string? MemberClaim { get; set; }
    public DateTime? StopRequestedAt { get; set; }
    public string? LinkCode { get; set; }
    public DateTime? LinkCodeExpiresAt { get; set; }
    public int LinkCodeAttempts { get; set; }

    /// <summary>What was played at other rates before the game moved, oldest first.</summary>
    public List<SessionPart> Parts { get; set; } = [];
}

public class SessionPart
{
    public int SessionPartId { get; set; }
    public int SessionId { get; set; }
    public int TableId { get; set; }
    public string TableLabel { get; set; } = "";
    public int ChargeBy { get; set; }
    public decimal RatePerMinute { get; set; }
    public decimal RatePerFrame { get; set; }
    public int Frames { get; set; }
    public int PlayedMinutes { get; set; }
    public decimal Amount { get; set; }
    public DateTime EndTime { get; set; }
}

public static class SessionStatus { public const int Running = 1, Stopped = 2, Completed = 3, Cancelled = 4; }

public class SessionRequest : BaseEntity
{
    public int RequestId { get; set; }
    public int TableId { get; set; }
    public int GuestDeviceId { get; set; }
    public string? GuestName { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string? DecisionReason { get; set; }
    public int? SessionId { get; set; }
    /// <summary>The customer says this reservation is theirs; the staff check it.</summary>
    public int? ReservationId { get; set; }
}

public static class RequestStatus { public const int Pending = 1, Approved = 2, Rejected = 3, Cancelled = 4, Expired = 5; }

public class Invoice : BaseEntity
{
    public int InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public DateTime InvoiceDate { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal RoundOff { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string CustomerName { get; set; } = "";
    public string? TableLabel { get; set; }
    public int CustomerId { get; set; }
    public int? ManualDiscountType { get; set; }
    public decimal? ManualDiscountValue { get; set; }
    public string? ManualDiscountReason { get; set; }
    public decimal Due => Status == InvoiceStatus.Cancelled ? 0 : TotalAmount - PaidAmount;
}

public static class InvoiceStatus { public const int Unpaid = 1, PartlyPaid = 2, Paid = 3, Cancelled = 4; }

public class ItemCategory
{
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public int ItemType { get; set; }
}

/// <summary>Food for everybody, goods only at the counter, and the club's own things, which are not sold.</summary>
public static class ItemType { public const int Food = 1, Goods = 2, Own = 3; }

public class MenuItem
{
    public int ItemId { get; set; }
    public int CategoryId { get; set; }
    public string ItemName { get; set; } = "";
    public string? Description { get; set; }
    public decimal SellingPrice { get; set; }
    public int ItemType { get; set; }
    /// <summary>Somebody can mark it as sold out by hand.</summary>
    public bool IsAvailable { get; set; }
    public bool IsStockTracked { get; set; }
    public int ReorderLevel { get; set; }
    /// <summary>Null when it is not counted.</summary>
    public int? InStock { get; set; }

    public bool CanOrder => IsAvailable && (InStock is null || InStock > 0);
}

public class Order : BaseEntity
{
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = "";
    public int CustomerId { get; set; }
    public int? SessionId { get; set; }
    public int? TableId { get; set; }
    public int? GuestDeviceId { get; set; }
    public string? GuestName { get; set; }
    public string? Notes { get; set; }
    public string? CancelReason { get; set; }
    public int? InvoiceId { get; set; }
    /// <summary>Where to bring it: the table being played on, or the one whose code was scanned.</summary>
    public string? TableLabel { get; set; }
    public int? InvoiceStatus { get; set; }
    public List<OrderLine> Lines { get; set; } = [];
    public decimal Total => Lines.Sum(l => l.Total);
}

public class OrderLine
{
    public int OrderItemId { get; set; }
    public int OrderId { get; set; }
    public string ItemName { get; set; } = "";
    public int ItemType { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Total => Quantity * UnitPrice;
    public int BillType => ItemType == Models.ItemType.Goods ? BillLine.Goods : BillLine.FoodAndDrink;
}

public static class OrderStatus { public const int New = 1, Preparing = 2, Ready = 3, Served = 4, Cancelled = 5; }

public record InvoiceLine(string Description, decimal Quantity, decimal UnitPrice, decimal LineTotal, decimal DiscountAmount);
public record Payment(int PaymentMethod, decimal Amount, string? ReferenceNumber, DateTime PaidAt);

public class WaitingEntry : BaseEntity
{
    public int WaitingId { get; set; }
    public int SortOrder { get; set; }
    /// <summary>Only this table, or null for any.</summary>
    public int? TableId { get; set; }
    public int? GuestDeviceId { get; set; }
    public string GuestName { get; set; } = "";
    public int? InvitedTableId { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public int? RequestId { get; set; }
    public int? SessionId { get; set; }

    public bool Wants(int tableId) => TableId is null || TableId == tableId;
}

public static class WaitingStatus { public const int Waiting = 1, Invited = 2, Played = 3, Left = 4, Removed = 5, Missed = 6; }

public class Reservation : BaseEntity
{
    public int ReservationId { get; set; }
    public string ReservationCode { get; set; } = "";
    public int TableId { get; set; }
    public string? GuestName { get; set; }
    public int CustomerId { get; set; }
    public string? CallerMobile { get; set; }
    public string? Notes { get; set; }
    public string? CancelReason { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
}

public static class ReservationStatus { public const int Reserved = 1, Arrived = 2, Cancelled = 3, NoShow = 4; }

public class Customer : BaseEntity
{
    public int CustomerId { get; set; }
    public string CustomerCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Mobile { get; set; }
    public string? Email { get; set; }
    /// <summary>yyyy-MM-dd: a day has no time zone.</summary>
    public string? DateOfBirth { get; set; }
    public int? Gender { get; set; }
    public string? Occupation { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactMobile { get; set; }
    public string? Notes { get; set; }
    public int KycStatus { get; set; }
    public string? KycRejectReason { get; set; }
    public DateTime? KycVerifiedDate { get; set; }
    public bool IsAnonymous { get; set; }
}

public static class KycStatus { public const int NotSubmitted = 1, Pending = 2, Verified = 3, Rejected = 4; }

public class Address
{
    public int AddressType { get; set; }
    public string? Province { get; set; }
    public string? District { get; set; }
    public string? Municipality { get; set; }
    public int? WardNo { get; set; }
    public string? Street { get; set; }
}

public class IdDocument
{
    public int DocumentId { get; set; }
    public int CustomerId { get; set; }
    public int DocumentType { get; set; }
    public string DocumentNumber { get; set; } = "";
    public string? IssuedPlace { get; set; }
    public string? IssuedDate { get; set; }
    public string? ExpiryDate { get; set; }
}

public class Plan : BaseEntity
{
    public int PlanId { get; set; }
    public int MembershipGroupId { get; set; }
    public string PlanName { get; set; } = "";
    public int? ValidityDays { get; set; }
    public decimal Fee { get; set; }
    public int DefaultDiscountType { get; set; }
    public decimal DefaultDiscountValue { get; set; }
    public int DiscountScope { get; set; }
    public bool RequiresKyc { get; set; }
    /// <summary>People who have it now.</summary>
    public int Members { get; set; }
}

public class Membership : BaseEntity
{
    public int CustomerMembershipId { get; set; }
    public int CustomerId { get; set; }
    public int PlanId { get; set; }
    public string PlanName { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public decimal FeeCharged { get; set; }
    /// <summary>The bill of the fee while it is not fully paid. Until then the plan gives no discount.</summary>
    public int? UnpaidInvoiceId { get; set; }
}

public static class MembershipStatus { public const int Active = 1, Expired = 2, Cancelled = 3, Replaced = 4; }

/// <summary>A registered customer with the plan that counts right now. Without one, the plan fields are empty.</summary>
public class Member
{
    public int CustomerId { get; set; }
    public string CustomerCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public int? PlanId { get; set; }
    public string? PlanName { get; set; }
    public int DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public int DiscountScope { get; set; }
}
