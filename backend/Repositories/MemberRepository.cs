using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories;

/// <summary>Registered customers, their documents and plans. The shared walk-in customer is never included.</summary>
public class MemberRepository(Db db)
{
    private const string Columns = """
        c.CustomerId, c.CustomerCode, c.FullName, c.Mobile, c.Email, CONVERT(CHAR(10), c.DateOfBirth, 23) AS DateOfBirth, c.Gender, c.Occupation,
        c.EmergencyContactName, c.EmergencyContactMobile, c.Notes, c.KycStatus, c.KycRejectReason, c.KycVerifiedDate, c.CreatedDate, c.Status
        """;

    /// <summary>The bill of a plan's fee that is not fully paid.</summary>
    private const string Unpaid = """
        OUTER APPLY (SELECT TOP 1 i.InvoiceId FROM InvoiceLines l JOIN Invoices i ON i.InvoiceId = l.InvoiceId
                     WHERE l.CustomerMembershipId = m.CustomerMembershipId AND i.Status IN (1, 2)) u
        """;

    /// <summary>The plan that counts: not over, its fee is paid, and the identity was not refused.</summary>
    private const string Current = $"""
        SELECT c.CustomerId, c.CustomerCode, c.FullName, x.PlanId, x.PlanName, ISNULL(x.DefaultDiscountType, 1) AS DiscountType,
               ISNULL(x.DefaultDiscountValue, 0) AS DiscountValue, ISNULL(x.DiscountScope, 1) AS DiscountScope
        FROM Customers c
        OUTER APPLY (SELECT p.* FROM CustomerMemberships m JOIN MembershipPlans p ON p.PlanId = m.PlanId {Unpaid}
                     WHERE m.CustomerId = c.CustomerId AND m.Status = 1 AND (m.EndDate IS NULL OR m.EndDate > @now)
                       AND u.InvoiceId IS NULL AND (p.RequiresKyc = 0 OR c.KycStatus <> 4)) x
        WHERE c.Status = 1 AND c.IsAnonymous = 0
        """;

    public async Task<Dictionary<int, Member>> Members(IEnumerable<int> customerIds, DateTime now)
    {
        var ids = customerIds.Distinct().ToArray();
        return ids.Length == 0 ? [] : (await db.Query<Member>($"{Current} AND c.CustomerId IN @ids", new { ids, now })).ToDictionary(m => m.CustomerId);
    }

    public Task<Member?> Member(int customerId, DateTime now) => db.First<Member>($"{Current} AND c.CustomerId = @customerId", new { customerId, now });

    /// <param name="toCheck">Only those whose identity waits for approval.</param>
    public Task<List<CustomerRow>> Search(string text, string digits, bool toCheck, DateTime now) => db.Query<CustomerRow>($"""
        SELECT TOP 50 c.CustomerId, c.CustomerCode, c.FullName, c.Mobile, c.KycStatus, x.PlanName, x.EndDate, CAST(CASE WHEN x.InvoiceId IS NULL THEN 0 ELSE 1 END AS BIT) AS FeeUnpaid
        FROM Customers c
        OUTER APPLY (SELECT p.PlanName, m.EndDate, u.InvoiceId FROM CustomerMemberships m JOIN MembershipPlans p ON p.PlanId = m.PlanId {Unpaid}
                     WHERE m.CustomerId = c.CustomerId AND m.Status = 1 AND (m.EndDate IS NULL OR m.EndDate > @now)) x
        WHERE c.Status = 1 AND c.IsAnonymous = 0 AND (@toCheck = 0 OR c.KycStatus = 2)
          AND (@text = '' OR CHARINDEX(@text, c.FullName) > 0 OR CHARINDEX(@text, c.CustomerCode) > 0 OR (LEN(@digits) >= 3 AND CHARINDEX(@digits, c.Mobile) > 0))
        ORDER BY CASE WHEN @text = '' THEN 0 ELSE 1 END, CASE WHEN @text = '' THEN -c.CustomerId END, c.FullName
        """, new { text, digits, toCheck, now });

    public Task<Customer?> Find(int customerId, bool locked = false) => db.First<Customer>(
        $"SELECT {Columns} FROM Customers c {(locked ? "WITH (UPDLOCK)" : "")} WHERE c.CustomerId = @customerId AND c.Status = 1 AND c.IsAnonymous = 0", new { customerId });

    public Task<Customer?> FindByMobile(string mobile) =>
        db.First<Customer>($"SELECT TOP 1 {Columns} FROM Customers c WHERE c.Mobile = @mobile AND c.Status = 1 AND c.IsAnonymous = 0", new { mobile });

    public Task<int> Create(Customer c, int by) => db.Insert("""
        INSERT INTO Customers (CustomerCode, FullName, Mobile, Email, DateOfBirth, Gender, Occupation, EmergencyContactName, EmergencyContactMobile, Notes, CreatedBy, ModifiedBy)
        VALUES (@CustomerCode, @FullName, @Mobile, @Email, @DateOfBirth, @Gender, @Occupation, @EmergencyContactName, @EmergencyContactMobile, @Notes, @by, @by)
        """, new { c.CustomerCode, c.FullName, c.Mobile, c.Email, c.DateOfBirth, c.Gender, c.Occupation, c.EmergencyContactName, c.EmergencyContactMobile, c.Notes, by });

    public Task Update(Customer c, int by) => db.Execute("""
        UPDATE Customers SET FullName = @FullName, Mobile = @Mobile, Email = @Email, DateOfBirth = @DateOfBirth, Gender = @Gender, Occupation = @Occupation,
            EmergencyContactName = @EmergencyContactName, EmergencyContactMobile = @EmergencyContactMobile, Notes = @Notes,
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE CustomerId = @CustomerId
        """, new { c.CustomerId, c.FullName, c.Mobile, c.Email, c.DateOfBirth, c.Gender, c.Occupation, c.EmergencyContactName, c.EmergencyContactMobile, c.Notes, by });

    public Task SetKyc(int customerId, int status, string? reason, DateTime? verifiedAt, int by) => db.Execute("""
        UPDATE Customers SET KycStatus = @status, KycRejectReason = @reason, KycVerifiedDate = @verifiedAt, KycVerifiedBy = CASE WHEN @verifiedAt IS NULL THEN NULL ELSE @by END,
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE CustomerId = @customerId
        """, new { customerId, status, reason, verifiedAt, by });

    /// <summary>Erases everything personal. The name stays, because it is on bills that must be kept.</summary>
    public Task Erase(int customerId, int by) => db.Execute("""
        DELETE f FROM DocumentFiles f JOIN CustomerDocuments d ON d.DocumentId = f.DocumentId WHERE d.CustomerId = @customerId;
        DELETE FROM CustomerDocuments WHERE CustomerId = @customerId;
        DELETE FROM CustomerAddresses WHERE CustomerId = @customerId;
        UPDATE CustomerMemberships SET Status = 3, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE CustomerId = @customerId AND Status = 1;
        UPDATE Customers SET Mobile = NULL, AlternateMobile = NULL, Email = NULL, DateOfBirth = NULL, Gender = NULL, Nationality = NULL, Occupation = NULL,
            EmergencyContactName = NULL, EmergencyContactMobile = NULL, Notes = NULL, KycStatus = 1, KycRejectReason = NULL,
            Status = 0, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE CustomerId = @customerId;
        """, new { customerId, by });

    public Task<int?> UnpaidBill(int customerId) => db.First<int?>("SELECT TOP 1 InvoiceId FROM Invoices WHERE CustomerId = @customerId AND Status IN (1, 2)", new { customerId });

    public Task<string?> PlayingAt(int customerId) => db.First<string>("""
        SELECT TOP 1 ISNULL(NULLIF(t.TableName, ''), 'Table ' + t.TableNumber) FROM TableSessions s JOIN SnookerTables t ON t.TableId = s.TableId
        WHERE s.CustomerId = @customerId AND s.Status = 1
        """, new { customerId });

    // Addresses and documents

    public Task<List<Address>> Addresses(int customerId) =>
        db.Query<Address>("SELECT CAST(AddressType AS INT) AS AddressType, Province, District, Municipality, CAST(WardNo AS INT) AS WardNo, Street FROM CustomerAddresses WHERE CustomerId = @customerId AND Status <> 0", new { customerId });

    public async Task SetAddresses(int customerId, IEnumerable<Address> addresses, int by)
    {
        await db.Execute("DELETE FROM CustomerAddresses WHERE CustomerId = @customerId", new { customerId });
        foreach (var a in addresses)
            await db.Execute("""
                INSERT INTO CustomerAddresses (CustomerId, AddressType, Province, District, Municipality, WardNo, Street, CreatedBy, ModifiedBy)
                VALUES (@customerId, @AddressType, @Province, @District, @Municipality, @WardNo, @Street, @by, @by)
                """, new { customerId, a.AddressType, a.Province, a.District, a.Municipality, a.WardNo, a.Street, by });
    }

    private const string Documents_ = """
        SELECT DocumentId, CustomerId, CAST(DocumentType AS INT) AS DocumentType, DocumentNumber, IssuedPlace,
               CONVERT(CHAR(10), IssuedDate, 23) AS IssuedDate, CONVERT(CHAR(10), ExpiryDate, 23) AS ExpiryDate
        FROM CustomerDocuments WHERE Status <> 0
        """;

    public Task<List<IdDocument>> Documents(int customerId) => db.Query<IdDocument>($"{Documents_} AND CustomerId = @customerId ORDER BY DocumentId", new { customerId });

    public Task<IdDocument?> Document(int documentId) => db.First<IdDocument>($"{Documents_} AND DocumentId = @documentId", new { documentId });

    public Task<IdDocument?> SameDocument(int type, string number) =>
        db.First<IdDocument>($"{Documents_} AND DocumentType = @type AND DocumentNumber = @number", new { type, number });

    public Task<int> AddDocument(IdDocument d, int by) => db.Insert("""
        INSERT INTO CustomerDocuments (CustomerId, DocumentType, DocumentNumber, IssuedPlace, IssuedDate, ExpiryDate, CreatedBy, ModifiedBy)
        VALUES (@CustomerId, @DocumentType, @DocumentNumber, @IssuedPlace, @IssuedDate, @ExpiryDate, @by, @by)
        """, new { d.CustomerId, d.DocumentType, d.DocumentNumber, d.IssuedPlace, d.IssuedDate, d.ExpiryDate, by });

    public Task DeleteDocument(int documentId) => db.Execute("""
        DELETE FROM DocumentFiles WHERE DocumentId = @documentId;
        DELETE FROM CustomerDocuments WHERE DocumentId = @documentId;
        """, new { documentId });

    public Task<List<DocumentFile>> Files(int customerId) => db.Query<DocumentFile>("""
        SELECT f.DocumentFileId, f.DocumentId, f.ContentType FROM DocumentFiles f JOIN CustomerDocuments d ON d.DocumentId = f.DocumentId
        WHERE d.CustomerId = @customerId ORDER BY f.DocumentFileId
        """, new { customerId });

    public Task<DocumentFile?> File(int fileId) => db.First<DocumentFile>("SELECT DocumentFileId, DocumentId, ContentType, Content FROM DocumentFiles WHERE DocumentFileId = @fileId", new { fileId });

    public Task<int> AddFile(int documentId, string contentType, byte[] content, int by) => db.Insert(
        "INSERT INTO DocumentFiles (DocumentId, ContentType, Content, CreatedBy) VALUES (@documentId, @contentType, @content, @by)", new { documentId, contentType, content, by });

    // Plans

    /// <summary>The plans the club made. The built-in walk-in plan is not one of them.</summary>
    public Task<List<Plan>> Plans() => db.Query<Plan>("""
        SELECT p.*, (SELECT COUNT(*) FROM CustomerMemberships m JOIN Customers c ON c.CustomerId = m.CustomerId AND c.Status = 1
                     WHERE m.PlanId = p.PlanId AND m.Status = 1 AND (m.EndDate IS NULL OR m.EndDate > SYSUTCDATETIME())) AS Members
        FROM MembershipPlans p WHERE p.Status <> 0 AND p.PlanCode <> 'WALKIN' ORDER BY p.Fee, p.PlanName
        """);

    public Task<int> CreatePlan(string code, Plan p, int by) => db.Insert("""
        INSERT INTO MembershipPlans (PlanCode, MembershipGroupId, PlanName, ValidityDays, Fee, DefaultDiscountType, DefaultDiscountValue, DiscountScope, RequiresKyc, CreatedBy, ModifiedBy)
        VALUES (@code, @MembershipGroupId, @PlanName, @ValidityDays, @Fee, @DefaultDiscountType, @DefaultDiscountValue, @DiscountScope, @RequiresKyc, @by, @by)
        """, new { code, p.MembershipGroupId, p.PlanName, p.ValidityDays, p.Fee, p.DefaultDiscountType, p.DefaultDiscountValue, p.DiscountScope, p.RequiresKyc, by });

    public Task UpdatePlan(Plan p, int status, int by) => db.Execute("""
        UPDATE MembershipPlans SET MembershipGroupId = @MembershipGroupId, PlanName = @PlanName, ValidityDays = @ValidityDays, Fee = @Fee, DefaultDiscountType = @DefaultDiscountType,
            DefaultDiscountValue = @DefaultDiscountValue, DiscountScope = @DiscountScope, RequiresKyc = @RequiresKyc, Status = @status,
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE PlanId = @PlanId
        """, new { p.PlanId, p.MembershipGroupId, p.PlanName, p.ValidityDays, p.Fee, p.DefaultDiscountType, p.DefaultDiscountValue, p.DiscountScope, p.RequiresKyc, status, by });

    /// <summary>The newest first.</summary>
    public Task<List<Membership>> Memberships(int customerId) => db.Query<Membership>($"""
        SELECT m.*, p.PlanName, u.InvoiceId AS UnpaidInvoiceId FROM CustomerMemberships m JOIN MembershipPlans p ON p.PlanId = m.PlanId {Unpaid}
        WHERE m.CustomerId = @customerId AND m.Status <> 0 ORDER BY m.CustomerMembershipId DESC
        """, new { customerId });

    public Task<int> AddMembership(int customerId, int planId, DateTime start, DateTime? end, decimal fee, int by) => db.Insert("""
        INSERT INTO CustomerMemberships (CustomerId, PlanId, StartDate, EndDate, FeeCharged, CreatedBy, ModifiedBy) VALUES (@customerId, @planId, @start, @end, @fee, @by, @by)
        """, new { customerId, planId, start, end, fee, by });

    public Task SetMembershipStatus(int membershipId, int status, int by) => db.Execute(
        "UPDATE CustomerMemberships SET Status = @status, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE CustomerMembershipId = @membershipId", new { membershipId, status, by });

    public Task<List<CustomerBill>> Bills(int customerId) => db.Query<CustomerBill>("""
        SELECT TOP 20 InvoiceId, InvoiceNumber, InvoiceDate, TotalAmount, DiscountTotal, CAST(Status AS INT) AS Status FROM Invoices
        WHERE CustomerId = @customerId AND Status <> 0 ORDER BY InvoiceId DESC
        """, new { customerId });

    public Task<int> Games(int customerId) => db.First<int>("SELECT COUNT(*) FROM TableSessions WHERE CustomerId = @customerId AND Status IN (1, 2, 3)", new { customerId });

    /// <summary>Connects a game and its orders with a customer, or with nobody.</summary>
    public Task SetOnSession(int sessionId, int? customerId, string? name, int by) => db.Execute("""
        DECLARE @who INT = ISNULL(@customerId, (SELECT CustomerId FROM Customers WHERE IsAnonymous = 1));
        UPDATE TableSessions SET CustomerId = @who, GuestName = @name, MemberClaim = NULL, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE SessionId = @sessionId;
        UPDATE Orders SET CustomerId = @who WHERE SessionId = @sessionId AND InvoiceId IS NULL;
        """, new { sessionId, customerId, name, by });

    public Task SetClaim(int sessionId, string claim) => db.Execute("UPDATE TableSessions SET MemberClaim = @claim WHERE SessionId = @sessionId", new { sessionId, claim });
}

public class CustomerRow
{
    public int CustomerId { get; set; }
    public string CustomerCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Mobile { get; set; }
    public int KycStatus { get; set; }
    public string? PlanName { get; set; }
    public DateTime? EndDate { get; set; }
    public bool FeeUnpaid { get; set; }
}

public class CustomerBill
{
    public int InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public DateTime InvoiceDate { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal DiscountTotal { get; set; }
    public int Status { get; set; }
}

public class DocumentFile
{
    public int DocumentFileId { get; set; }
    public int DocumentId { get; set; }
    public string ContentType { get; set; } = "";
    public byte[] Content { get; set; } = [];
}
