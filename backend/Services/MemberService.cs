using System.Globalization;
using System.Net.Mail;
using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

public record SaveCustomer(string? FullName, string? Mobile, string? Email, string? DateOfBirth, int? Gender, string? Occupation,
    string? EmergencyContactName, string? EmergencyContactMobile, string? Notes, Address? CurrentAddress, Address? PermanentAddress);
public record SaveDocument(int DocumentType, string? DocumentNumber, string? IssuedPlace, string? IssuedDate, string? ExpiryDate);
public record SavePlan(string? PlanName, int MembershipGroupId, int? ValidityDays, decimal Fee, int DiscountType, decimal DiscountValue, int DiscountScope, bool RequiresKyc);

/// <summary>Registered customers: their details, the identity check and their membership plan.</summary>
public class MemberService(
    Db db, MemberRepository members, SettingRepository settings, BillingService billing,
    AuditRepository audit, Notifier notifier, TimeProvider time)
{
    public const int MaxFileBytes = 3 * 1024 * 1024;
    private const int MaxDocuments = 5, MaxFiles = 4;

    public Task<List<CustomerRow>> Search(string? text, bool toCheck)
    {
        text = text?.Trim() ?? "";
        return members.Search(text, string.Concat(text.Where(char.IsAsciiDigit)), toCheck, time.Now());
    }

    public async Task<object> Details(int customerId, CurrentUser me)
    {
        var now = time.Now();
        var c = await Get(customerId);
        var mayCheck = me.Permissions.Contains(Permissions.KycVerify);
        var files = (await members.Files(customerId)).ToLookup(f => f.DocumentId);
        var addresses = (await members.Addresses(customerId)).ToDictionary(a => a.AddressType);
        return new
        {
            c.CustomerId, c.CustomerCode, c.FullName, c.Mobile, c.Email, c.DateOfBirth, c.Gender, c.Occupation, c.EmergencyContactName, c.EmergencyContactMobile, c.Notes,
            c.KycStatus, c.KycRejectReason, c.KycVerifiedDate, c.CreatedDate,
            CurrentAddress = addresses.GetValueOrDefault(1), PermanentAddress = addresses.GetValueOrDefault(2),
            // Only the people who check identities see the whole number and the pictures.
            Documents = (await members.Documents(customerId)).Select(d => new
            {
                d.DocumentId, d.DocumentType, DocumentNumber = mayCheck ? d.DocumentNumber : Masked(d.DocumentNumber), d.IssuedPlace, d.IssuedDate, d.ExpiryDate,
                FileCount = files[d.DocumentId].Count(), Files = mayCheck ? files[d.DocumentId].Select(f => new { f.DocumentFileId, f.ContentType }) : [],
            }),
            Member = Discounts.ForScreen(await members.Member(customerId, now)),
            Memberships = (await members.Memberships(customerId)).Select(m => new
            {
                m.CustomerMembershipId, m.PlanId, m.PlanName, m.StartDate, m.EndDate, m.FeeCharged, m.UnpaidInvoiceId,
                Status = m.Status == MembershipStatus.Active && m.EndDate <= now ? MembershipStatus.Expired : m.Status,
            }),
            Games = await members.Games(customerId),
            Bills = me.Permissions.Contains(Permissions.BillingView) ? await members.Bills(customerId) : [],
        };
    }

    private static string Masked(string number) => number.Length <= 4 ? "••••" : "••••" + number[^3..];

    private async Task<Customer> Get(int customerId, bool locked = false) => await members.Find(customerId, locked) ?? throw AppException.NotFound("Customer not found.");

    public async Task<int> Save(int? customerId, SaveCustomer input, CurrentUser me)
    {
        var c = new Customer
        {
            CustomerId = customerId ?? 0, FullName = Text.Required(input.FullName, "Full name", 100), Mobile = Phone(Text.Required(input.Mobile, "Phone number", 20)),
            Email = Email(input.Email), DateOfBirth = Day(input.DateOfBirth, "date of birth", mustBePast: true),
            Gender = input.Gender is null or (>= 1 and <= 3) ? input.Gender : throw AppException.Invalid("Choose a valid gender."),
            Occupation = Text.Optional(input.Occupation, "Occupation", 100), EmergencyContactName = Text.Optional(input.EmergencyContactName, "Emergency contact", 100),
            EmergencyContactMobile = Text.Optional(input.EmergencyContactMobile, "Emergency phone number", 20) is { } other ? Phone(other) : null,
            Notes = Text.Optional(input.Notes, "Note", 500),
        };
        Address[] addresses = [.. new[] { Clean(input.CurrentAddress, 1), Clean(input.PermanentAddress, 2) }.OfType<Address>()];
        await db.InTransaction(async () =>
        {
            if (await members.FindByMobile(c.Mobile!) is { } same && same.CustomerId != customerId)
                throw AppException.Conflict($"{same.FullName} ({same.CustomerCode}) already has this phone number.");
            if (customerId is null)
            {
                c.CustomerCode = await settings.NextNumber("CUSTOMER");
                c.CustomerId = await members.Create(c, me.UserId);
            }
            else
            {
                var before = await Get(customerId.Value, locked: true);
                await members.Update(c, me.UserId);
                if ((before.FullName, before.DateOfBirth) != (c.FullName, c.DateOfBirth)) await CheckAgain(before, me);
            }
            await members.SetAddresses(c.CustomerId, addresses, me.UserId);
            // The details themselves are not copied into the history, so that they can really be erased.
            await audit.Write("Customers", c.CustomerId, customerId is null ? AuditAction.Insert : AuditAction.Update, new { saved = "details" }, me.UserId);
        });
        await notifier.Changed();
        return c.CustomerId;
    }

    /// <summary>What was approved has changed. The plan stays while somebody looks at it again.</summary>
    private async Task CheckAgain(Customer c, CurrentUser me)
    {
        if (c.KycStatus == KycStatus.Verified) await members.SetKyc(c.CustomerId, KycStatus.Pending, null, null, me.UserId);
    }

    public async Task<int> AddDocument(int customerId, SaveDocument input, CurrentUser me)
    {
        if (input.DocumentType is < 1 or > 5) throw AppException.Invalid("Choose the kind of document.");
        var d = new IdDocument
        {
            CustomerId = customerId, DocumentType = input.DocumentType, DocumentNumber = Text.Required(input.DocumentNumber, "Document number", 50),
            IssuedPlace = Text.Optional(input.IssuedPlace, "Place of issue", 100), IssuedDate = Day(input.IssuedDate, "date of issue", mustBePast: true), ExpiryDate = Day(input.ExpiryDate, "expiry date"),
        };
        if (IsOver(d)) throw AppException.Invalid("This document has expired.");
        return await Change(customerId, async c =>
        {
            if ((await members.Documents(customerId)).Count >= MaxDocuments) throw AppException.Conflict($"At most {MaxDocuments} documents.");
            if (await members.SameDocument(d.DocumentType, d.DocumentNumber) is not null) throw AppException.Conflict("A customer with this document is already registered.");
            await CheckAgain(c, me);
            return await members.AddDocument(d, me.UserId);
        }, "document added", me);
    }

    public Task DeleteDocument(int customerId, int documentId, CurrentUser me) => Change(customerId, async c =>
    {
        await EnsureOwn(customerId, documentId);
        await members.DeleteDocument(documentId);
        await CheckAgain(c, me);
        return documentId;
    }, "document removed", me);

    public Task<int> AddFile(int customerId, int documentId, byte[] content, CurrentUser me)
    {
        var type = FileType(content) ?? throw AppException.Invalid("Use a photo (JPG, PNG or WebP) or a PDF.");
        return Change(customerId, async c =>
        {
            await EnsureOwn(customerId, documentId);
            if ((await members.Files(customerId)).Count(f => f.DocumentId == documentId) >= MaxFiles) throw AppException.Conflict($"At most {MaxFiles} pictures for one document.");
            await CheckAgain(c, me);
            return await members.AddFile(documentId, type, content, me.UserId);
        }, "picture added", me);
    }

    private async Task EnsureOwn(int customerId, int documentId)
    {
        if ((await members.Document(documentId))?.CustomerId != customerId) throw AppException.NotFound("Document not found.");
    }

    public async Task<DocumentFile> File(int fileId) => await members.File(fileId) ?? throw AppException.NotFound("Picture not found.");

    /// <summary>Decides by what is in the file, not by its name or what the browser says.</summary>
    private static string? FileType(ReadOnlySpan<byte> f) =>
        f.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? "image/jpeg"
        : f.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? "image/png"
        : f.StartsWith("RIFF"u8) && f.Length > 12 && f[8..].StartsWith("WEBP"u8) ? "image/webp"
        : f.StartsWith("%PDF-"u8) ? "application/pdf" : null;

    /// <summary>Everything is filled in and somebody may check it.</summary>
    public Task Submit(int customerId, CurrentUser me) => Change(customerId, async c =>
    {
        if (c.KycStatus is KycStatus.Pending or KycStatus.Verified) throw AppException.Conflict("This was already sent.");
        List<string> missing = [];
        if (c.DateOfBirth is null) missing.Add("date of birth");
        if ((await members.Addresses(customerId)).Find(a => a.AddressType == 1) is not { District: not null, Municipality: not null }) missing.Add("current address (district and municipality)");
        var files = (await members.Files(customerId)).Select(f => f.DocumentId).ToHashSet();
        if (!(await members.Documents(customerId)).Any(d => files.Contains(d.DocumentId) && !IsOver(d))) missing.Add("an ID document with a picture");
        if (missing.Count > 0) throw AppException.Invalid($"Still missing: {string.Join(", ", missing)}.");
        await members.SetKyc(customerId, KycStatus.Pending, null, null, me.UserId);
        return 0;
    }, "sent for checking", me);

    public Task Decide(int customerId, bool approve, string? reason, CurrentUser me)
    {
        if (!approve) reason = Text.Required(reason, "Reason", 300);
        return Change(customerId, async c =>
        {
            if (c.KycStatus != KycStatus.Pending) throw AppException.Conflict("This customer is not waiting for a check.");
            await members.SetKyc(customerId, approve ? KycStatus.Verified : KycStatus.Rejected, approve ? null : reason, approve ? time.Now() : null, me.UserId);
            return 0;
        }, approve ? "identity approved" : "identity refused", me);
    }

    /// <returns>The bill of the fee, or null when the plan is free.</returns>
    public Task<int?> GivePlan(int customerId, int planId, CurrentUser me) => Change(customerId, async c =>
    {
        var now = time.Now();
        var plan = (await members.Plans()).Find(p => p.PlanId == planId) ?? throw AppException.NotFound("This plan does not exist any more.");
        if (plan.RequiresKyc && c.KycStatus != KycStatus.Verified) throw AppException.Conflict($"{plan.PlanName} needs an approved identity first.");
        var old = (await members.Memberships(customerId)).Find(m => m.Status == MembershipStatus.Active);
        if (old?.UnpaidInvoiceId is not null) throw AppException.Conflict($"The fee for {old.PlanName} is not paid yet. Take the payment or end that plan first.");
        var running = old is not null && (old.EndDate is null || old.EndDate > now);
        if (running && old!.PlanId == planId && old.EndDate is null) throw AppException.Conflict($"{plan.PlanName} never ends, so it needs no renewal.");
        if (old is not null) await members.SetMembershipStatus(old.CustomerMembershipId, running ? MembershipStatus.Replaced : MembershipStatus.Expired, me.UserId);
        // Renewing early does not lose the days that are left.
        var from = running && old!.PlanId == planId ? old.EndDate!.Value : now;
        DateTime? end = plan.ValidityDays is { } days ? from.AddDays(days) : null;
        var id = await members.AddMembership(customerId, planId, now, end, plan.Fee, me.UserId);
        if (plan.Fee == 0) return (int?)null;
        return await billing.Create(customerId, [new BillLine(BillLine.MembershipFee, $"{plan.PlanName} membership", 1, plan.Fee, MembershipId: id)], [], now, me.UserId);
    }, "plan given", me);

    public Task EndPlan(int customerId, string? reason, CurrentUser me)
    {
        reason = Text.Required(reason, "Reason", 300);
        return Change(customerId, async _ =>
        {
            var all = await members.Memberships(customerId);
            var current = all.Find(m => m.Status == MembershipStatus.Active) ?? throw AppException.Conflict("This customer has no plan.");
            await members.SetMembershipStatus(current.CustomerMembershipId, MembershipStatus.Cancelled, me.UserId);
            if (current.UnpaidInvoiceId is not { } bill) return 0;
            await billing.CancelUnpaid(bill, reason, me);
            // The new plan was never paid for, so the one before it counts again.
            if (all.Find(m => m.CustomerMembershipId < current.CustomerMembershipId) is { Status: MembershipStatus.Replaced } before && (before.EndDate is null || before.EndDate > time.Now()))
                await members.SetMembershipStatus(before.CustomerMembershipId, MembershipStatus.Active, me.UserId);
            return 0;
        }, $"plan ended: {reason}", me);
    }

    public Task Remove(int customerId, CurrentUser me) => Change(customerId, async _ =>
    {
        if (await members.PlayingAt(customerId) is { } table) throw AppException.Conflict($"This customer is playing at {table}.");
        if (await members.UnpaidBill(customerId) is not null) throw AppException.Conflict("This customer has an unpaid bill.");
        await members.Erase(customerId, me.UserId);
        return 0;
    }, "removed and details erased", me);

    private async Task<T> Change<T>(int customerId, Func<Customer, Task<T>> change, string what, CurrentUser me)
    {
        var result = await db.InTransaction(async () =>
        {
            var done = await change(await Get(customerId, locked: true));
            await audit.Write("Customers", customerId, AuditAction.Update, new { what }, me.UserId);
            return done;
        });
        await notifier.Changed();
        return result;
    }

    // Plans

    public async Task<object> Plans() => (await members.Plans()).Select(p => new
    {
        p.PlanId, p.PlanName, p.MembershipGroupId, p.ValidityDays, p.Fee, DiscountType = p.DefaultDiscountType, DiscountValue = p.DefaultDiscountValue, p.DiscountScope, p.RequiresKyc, p.Members,
    });

    public async Task<int> SavePlan(int? planId, SavePlan input, CurrentUser me)
    {
        if (input.MembershipGroupId is not (1 or 2)) throw AppException.Invalid("Choose who the plan is for.");
        if (input.ValidityDays is < 1 or > 3650) throw AppException.Invalid("A plan can last from 1 to 3650 days.");
        if (input.Fee is < 0 or > 1_000_000 || input.Fee != ChargeCalculator.Money(input.Fee)) throw AppException.Invalid("Enter a valid fee.");
        if (!Discounts.IsValid(input.DiscountType, input.DiscountValue)) throw AppException.Invalid("Enter a valid discount.");
        if (input.DiscountScope is < 1 or > 3) throw AppException.Invalid("Choose what the discount is for.");
        var plan = new Plan
        {
            PlanId = planId ?? 0, PlanName = Text.Required(input.PlanName, "Name", 100), MembershipGroupId = input.MembershipGroupId, ValidityDays = input.ValidityDays, Fee = input.Fee,
            DefaultDiscountType = input.DiscountType, DefaultDiscountValue = input.DiscountValue, DiscountScope = input.DiscountScope, RequiresKyc = input.RequiresKyc,
        };
        await db.InTransaction(async () =>
        {
            var plans = await members.Plans();
            if (plans.Any(p => p.PlanId != planId && string.Equals(p.PlanName, plan.PlanName, StringComparison.OrdinalIgnoreCase))) throw AppException.Conflict($"{plan.PlanName} already exists.");
            if (planId is null) plan.PlanId = await members.CreatePlan(await settings.NextNumber("PLAN"), plan, me.UserId);
            else if (plans.All(p => p.PlanId != planId)) throw AppException.NotFound("Plan not found.");
            else await members.UpdatePlan(plan, 1, me.UserId);
            await audit.Write("MembershipPlans", plan.PlanId, planId is null ? AuditAction.Insert : AuditAction.Update, input, me.UserId);
        });
        await notifier.Changed();
        return plan.PlanId;
    }

    public async Task DeletePlan(int planId, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var plan = (await members.Plans()).Find(p => p.PlanId == planId) ?? throw AppException.NotFound("Plan not found.");
            if (plan.Members > 0) throw AppException.Conflict($"{plan.Members} {(plan.Members == 1 ? "customer has" : "customers have")} this plan now.");
            await members.UpdatePlan(plan, 0, me.UserId);
            await audit.Write("MembershipPlans", planId, AuditAction.Delete, new { plan.PlanName }, me.UserId);
        });
        await notifier.Changed();
    }

    // Checks of what was typed

    /// <summary>Without spaces and dashes, so the same number is always written the same way.</summary>
    private static string Phone(string value)
    {
        var number = string.Concat(value.Where(c => c is not (' ' or '-' or '(' or ')')));
        var digits = number.StartsWith('+') ? number[1..] : number;
        return digits.Length is >= 7 and <= 15 && digits.All(char.IsAsciiDigit) ? number : throw AppException.Invalid("Enter a valid phone number.");
    }

    private static string? Email(string? value)
    {
        var text = Text.Optional(value, "Email", 100);
        return text is null || (MailAddress.TryCreate(text, out var mail) && mail.Address == text) ? text : throw AppException.Invalid("Enter a valid email address.");
    }

    private bool IsOver(IdDocument d) => d.ExpiryDate is { } day && string.CompareOrdinal(day, Today) < 0;
    private string Today => time.Now().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private string? Day(string? value, string field, bool mustBePast = false)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) || day.Year is < 1900 or > 2200
            || (mustBePast && string.CompareOrdinal(value, Today) > 0)) throw AppException.Invalid($"Enter a valid {field}.");
        return value;
    }

    private static Address? Clean(Address? a, int type)
    {
        if (a is null) return null;
        if (a.WardNo is < 1 or > 99) throw AppException.Invalid("Enter a valid ward number.");
        var clean = new Address
        {
            AddressType = type, Province = Text.Optional(a.Province, "Province", 50), District = Text.Optional(a.District, "District", 50),
            Municipality = Text.Optional(a.Municipality, "Municipality", 100), WardNo = a.WardNo, Street = Text.Optional(a.Street, "Street", 150),
        };
        return (clean.Province ?? clean.District ?? clean.Municipality ?? clean.Street) is null && clean.WardNo is null ? null : clean;
    }
}
