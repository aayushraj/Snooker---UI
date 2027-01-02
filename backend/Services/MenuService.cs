using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

public record SaveItem(int CategoryId, string? ItemName, string? Description, decimal SellingPrice, bool IsAvailable = true);

/// <summary>What the club sells to eat and drink.</summary>
public class MenuService(Db db, MenuRepository menu, SettingRepository settings, AuditRepository audit, Notifier notifier)
{
    /// <param name="all">Also categories without items, for the person who fills them.</param>
    public async Task<object> Menu(bool all)
    {
        var items = (await menu.Items()).ToLookup(i => i.CategoryId);
        return (await menu.Categories()).Where(c => all || items[c.CategoryId].Any())
            .Select(c => new { c.CategoryId, c.CategoryName, Items = items[c.CategoryId] });
    }

    public async Task<int> SaveCategory(int? categoryId, string? name, CurrentUser me)
    {
        name = Text.Required(name, "Name", 50);
        var id = await db.InTransaction(async () =>
        {
            var categories = await menu.Categories();
            if (categories.Any(c => c.CategoryId != categoryId && string.Equals(c.CategoryName, name, StringComparison.OrdinalIgnoreCase)))
                throw AppException.Conflict($"{name} already exists.");
            if (categoryId is not { } existing)
            {
                var created = await menu.CreateCategory(name, me.UserId);
                await audit.Write("ItemCategories", created, AuditAction.Insert, new { name }, me.UserId);
                return created;
            }
            if (categories.All(c => c.CategoryId != existing)) throw AppException.NotFound("Category not found.");
            await menu.UpdateCategory(existing, name, 1, me.UserId);
            await audit.Write("ItemCategories", existing, AuditAction.Update, new { name }, me.UserId);
            return existing;
        });
        await notifier.Changed();
        return id;
    }

    public async Task DeleteCategory(int categoryId, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var category = (await menu.Categories()).Find(c => c.CategoryId == categoryId) ?? throw AppException.NotFound("Category not found.");
            if ((await menu.Items()).Any(i => i.CategoryId == categoryId)) throw AppException.Conflict("Move or delete its items first.");
            await menu.UpdateCategory(categoryId, category.CategoryName, 0, me.UserId);
            await audit.Write("ItemCategories", categoryId, AuditAction.Delete, new { category.CategoryName }, me.UserId);
        });
        await notifier.Changed();
    }

    public async Task<int> SaveItem(int? itemId, SaveItem input, CurrentUser me)
    {
        if (input.SellingPrice is < 0 or > 1_000_000 || input.SellingPrice != ChargeCalculator.Money(input.SellingPrice)) throw AppException.Invalid("Enter a valid price.");
        var item = new MenuItem
        {
            ItemId = itemId ?? 0, CategoryId = input.CategoryId, ItemName = Text.Required(input.ItemName, "Name", 100),
            Description = Text.Optional(input.Description, "Description", 200), SellingPrice = input.SellingPrice, IsAvailable = input.IsAvailable,
        };
        await db.InTransaction(async () =>
        {
            if ((await menu.Categories()).All(c => c.CategoryId != input.CategoryId)) throw AppException.Invalid("Choose a category.");
            if (itemId is null) item.ItemId = await menu.CreateItem(await settings.NextNumber("ITEM"), item, me.UserId);
            else
            {
                _ = await menu.Find(itemId.Value) ?? throw AppException.NotFound("This item is not on the menu any more.");
                await menu.UpdateItem(item, 1, me.UserId);
            }
            await audit.Write("Items", item.ItemId, itemId is null ? AuditAction.Insert : AuditAction.Update, input, me.UserId);
        });
        await notifier.Changed();
        return item.ItemId;
    }

    public Task DeleteItem(int itemId, CurrentUser me) => Change(itemId, _ => { }, 0, AuditAction.Delete, me);

    /// <summary>Sold out, or back again. Whoever serves may do this; the price stays as it is.</summary>
    public Task SetAvailable(int itemId, bool available, CurrentUser me) => Change(itemId, i => i.IsAvailable = available, 1, AuditAction.Update, me);

    private async Task Change(int itemId, Action<MenuItem> change, int status, AuditAction action, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var item = await menu.Find(itemId) ?? throw AppException.NotFound("This item is not on the menu any more.");
            change(item);
            await menu.UpdateItem(item, status, me.UserId);
            await audit.Write("Items", itemId, action, new { item.ItemName, item.IsAvailable }, me.UserId);
        });
        await notifier.Changed();
    }
}
