using SweetBakery.Interfaces;
using SweetBakery.Models;

namespace SweetBakery.Services;

/// <summary>
/// שירות ניהול מוצרים. הוסב לשימוש ב-<see cref="IJsonFileStore{T}"/> הגנרי,
/// כדי שיהיה מנגנון אחד לכתיבה אטומית ולנעילה – במקום כתיבה ישירה עם File.WriteAllText.
/// </summary>
/// <remarks>
/// חשוב: ההתנהגות שהלקוח רואה לא השתנתה – אותם נתיבים, אותם קודי סטטוס,
/// אותו מבנה Product. השינוי הוא פנימי בלבד (אחסון בטוח יותר).
///
/// הקובץ: App_Data/products.json (הנתיב מגיע מ-Storage:DataFolder בקונפיגורציה).
/// </remarks>
public class ProductService : IProductService
{
    private readonly IJsonFileStore<Product> _store;

    /// <summary>יוצר את השירות מעל ה-store המוזרק.</summary>
    public ProductService(IJsonFileStore<Product> store)
    {
        _store = store;
    }

    /// <inheritdoc />
    public List<Product> GetAll()
    {
        // קריאה סינכרונית נדרשת כי ה-interface הקיים סינכרוני (לא לשנות חוזה של CRUD).
        // ה-blocking על Task מתוך store אסינכרוני הוא מקובל כאן – אין deadlock
        // כי ה-store לא תלוי ב-SynchronizationContext (שרת ASP.NET Core אין בו context כזה).
        return _store.ReadAllAsync().GetAwaiter().GetResult().ToList();
    }

    /// <inheritdoc />
    public Product? GetById(int id)
    {
        return GetAll().FirstOrDefault(p => p.Id == id);
    }

    /// <inheritdoc />
    public List<Product> GetByCategory(string category)
    {
        // השוואה case-insensitive נשמרה מהגרסה הקודמת – התנהגות זהה.
        return GetAll()
            .Where(p => string.Equals(p.Category, category, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <inheritdoc />
    public Product Add(Product product)
    {
        Product? created = null;

        // הוספה אטומית: חישוב ה-Max Id וההוספה קורים תחת אותה נעילה,
        // כך ששני POST מקבילים לא יקבלו את אותו Id.
        _store.UpdateAsync(current =>
        {
            int maxId = current.Count == 0 ? 0 : current.Max(p => p.Id);
            product.Id = maxId + 1;
            created = product;
            return current.Append(product);
        }).GetAwaiter().GetResult();

        // created תמיד ימולא אם לא נזרקה שגיאה.
        return created!;
    }

    /// <inheritdoc />
    public bool Update(int id, Product updatedProduct)
    {
        bool found = false;

        _store.UpdateAsync(current =>
        {
            var list = current.ToList();
            int index = list.FindIndex(p => p.Id == id);
            if (index < 0) return list;

            found = true;
            list[index].Name = updatedProduct.Name;
            list[index].Category = updatedProduct.Category;
            list[index].Price = updatedProduct.Price;
            list[index].QuantityInStock = updatedProduct.QuantityInStock;
            return list;
        }).GetAwaiter().GetResult();

        return found;
    }

    /// <inheritdoc />
    public bool Delete(int id)
    {
        bool found = false;

        _store.UpdateAsync(current =>
        {
            var list = current.ToList();
            int index = list.FindIndex(p => p.Id == id);
            if (index < 0) return list;

            found = true;
            list.RemoveAt(index);
            return list;
        }).GetAwaiter().GetResult();

        return found;
    }
}
