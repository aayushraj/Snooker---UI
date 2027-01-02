using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

public record SaveItem(int CategoryId, string? ItemName, string? Description, decimal SellingPrice, bool IsAvailable = true, bool IsStockTracked = false, int ReorderLevel = 0);

/// <summary>What the club sells to eat and drink, goods from the shop, and the things it owns.</summary>
public class MenuService(Db db, MenuRepository menu, SettingRepository settings, AuditRepository audit, Notifier notifier)
{
    /// <summary>Everything, also empty categories, for the person who fills them.</summary>
    public async Task<object> All()
    {
        var items = (await menu.AllItems()).ToLookup(i => i.CategoryId);
        return (await menu.Categories()).Select(c => new { c.CategoryId, c.CategoryName, c.ItemType, Items = items[c.CategoryId] });
    }

    public async Task<object> ForStaff() => (await Sellable()).Select(c => new
    {
        c.Category.CategoryId, c.Category.CategoryName, c.Category.ItemType,
        Items = c.Items.Select(i => new { i.ItemId, i.CategoryId, i.ItemName, i.Description, i.SellingPrice, IsAvailable = i.CanOrder, i.InStock }),
    });

    /// <summary>Customers order food themselves; goods are sold at the counter. How many are left is not for them.</summary>
    public async Task<object> ForPhones() => (await Sellable()).Where(c => c.Category.ItemType == ItemType.Food).Select(c => new
    {
        c.Category.CategoryId, c.Category.CategoryName,
        Items = c.Items.Select(i => new { i.ItemId, i.CategoryId, i.ItemName, i.Description, i.SellingPrice, IsAvailable = i.CanOrder }),
    });

    private async Task<IEnumerable<(ItemCategory Category, IEnumerable<MenuItem> Items)>> Sellable()
    {
        var items = (await menu.Items()).ToLookup(i => i.CategoryId);
        return (await menu.Categories()).Where(c => items[c.CategoryId].Any()).Select(c => (c, items[c.CategoryId]));
    }

    /// <param name="itemType">Food, goods or the club's own things. Chosen once: bills and stock depend on it.</param>
    public async Task<int> SaveCategory(int? categoryId, string? name, int itemType, CurrentUser me)
    {
        if (categoryId is null && itemType is < ItemType.Food or > ItemType.Own) throw AppException.Invalid("Choose what the category is for.");
        name = Text.Required(name, "Name", 50);
        var id = await db.InTransaction(async () =>
        {
            var categories = await menu.Categories();
            if (categories.Any(c => c.CategoryId != categoryId && string.Equals(c.CategoryName, name, StringComparison.OrdinalIgnoreCase)))
                throw AppException.Conflict($"{name} already exists.");
            if (categoryId is not { } existing)
            {
                var created = await menu.CreateCategory(name, itemType, me.UserId);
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
            if ((await menu.AllItems()).Any(i => i.CategoryId == categoryId)) throw AppException.Conflict("Move or delete its items first.");
            await menu.UpdateCategory(categoryId, category.CategoryName, 0, me.UserId);
            await audit.Write("ItemCategories", categoryId, AuditAction.Delete, new { category.CategoryName }, me.UserId);
        });
        await notifier.Changed();
    }

    public async Task<int> SaveItem(int? itemId, SaveItem input, CurrentUser me)
    {
        if (input.SellingPrice is < 0 or > 1_000_000 || input.SellingPrice != ChargeCalculator.Money(input.SellingPrice)) throw AppException.Invalid("Enter a valid price.");
        if (input.ReorderLevel is < 0 or > 100_000) throw AppException.Invalid("Enter a valid number for running low.");
        var item = new MenuItem
        {
            ItemId = itemId ?? 0, CategoryId = input.CategoryId, ItemName = Text.Required(input.ItemName, "Name", 100),
            Description = Text.Optional(input.Description, "Description", 200), SellingPrice = input.SellingPrice, IsAvailable = input.IsAvailable,
            IsStockTracked = input.IsStockTracked, ReorderLevel = input.IsStockTracked ? input.ReorderLevel : 0,
        };
        await db.InTransaction(async () =>
        {
            var category = (await menu.Categories()).Find(c => c.CategoryId == input.CategoryId) ?? throw AppException.Invalid("Choose a category.");
            item.ItemType = category.ItemType;
            if (item.ItemType == ItemType.Own) (item.SellingPrice, item.IsStockTracked) = (0, true); // owned, counted, never sold
            if (itemId is null) item.ItemId = await menu.CreateItem(await settings.NextNumber("ITEM"), item, me.UserId);
            else
            {
                var before = await menu.Find(itemId.Value) ?? throw AppException.NotFound("This item is not on the menu any more.");
                if (before.ItemType != item.ItemType) throw AppException.Conflict("An item stays food, goods or the club's own. Add a new item instead.");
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
