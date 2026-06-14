// ─────────────────────────────────────────────
//  DTOs / ViewModels  —  Products admin page
// ─────────────────────────────────────────────
namespace Shop.Models.Dto
{
    // ── DataTable row (список товарів) ──────────────────────────────────────
    public class ProductRowDto
    {
        public int ProductID { get; set; }
        public string Name { get; set; } = "";
        public string? TechnicalDescription { get; set; }
        public string CategoryName { get; set; } = "";
        public int CategoryID { get; set; }
        public int VariantCount { get; set; }
        public decimal? MinPrice { get; set; }
        public int TotalStock { get; set; }
        public DateTime? CreatedAt { get; set; }
        public string? PrimaryImageUrl { get; set; }           // першу картинку першого варіанту
        public List<VariantRowDto> Variants { get; set; } = new();
    }

    public class VariantRowDto
    {
        public int VariantID { get; set; }
        public string SKU { get; set; } = "";
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
        public string? PrimaryImageUrl { get; set; }
        public List<VariantAttributeDto> Attributes { get; set; } = new();
    }

    public class VariantAttributeDto
    {
        public int AttributeID { get; set; }
        public string AttributeName { get; set; } = "";
        public bool IsFilterable { get; set; }
        public int OptionID { get; set; }
        public string OptionValue { get; set; } = "";
    }

    // ── Збереження / оновлення товару ──────────────────────────────────────
    public class SaveProductRequest
    {
        public int? ProductID { get; set; }          // null = створення
        public int CategoryID { get; set; }
        public string Name { get; set; } = "";
        public string? TechnicalDescription { get; set; }
        public List<int> SelectedAttributeIDs { get; set; } = new();
        public List<SaveVariantRequest> Variants { get; set; } = new();
    }

    public class SaveVariantRequest
    {
        public int? VariantID { get; set; }          // null = новий варіант
        public string SKU { get; set; } = "";
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
        public List<VariantAttrValueRequest> AttributeValues { get; set; } = new();
        // base64 або null (нові файли надходять окремим полем)
        public List<string> ExistingImageUrls { get; set; } = new();
        // індекс головного зображення серед ExistingImageUrls + нових
        public int PrimaryImageIndex { get; set; }
    }

    public class VariantAttrValueRequest
    {
        public int AttributeID { get; set; }
        public int OptionID { get; set; }
    }

    // ── Дані для завантаження у модал редагування ──────────────────────────
    public class ProductEditDto
    {
        public int ProductID { get; set; }
        public string Name { get; set; } = "";
        public string? TechnicalDescription { get; set; }
        public int CategoryID { get; set; }
        public List<int> SelectedAttributeIDs { get; set; } = new();
        public List<VariantEditDto> Variants { get; set; } = new();
    }

    public class VariantEditDto
    {
        public int VariantID { get; set; }
        public string SKU { get; set; } = "";
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
        public List<VariantAttrValueRequest> AttributeValues { get; set; } = new();
        public List<ImageEditDto> Images { get; set; } = new();
    }

    public class ImageEditDto
    {
        public int ImageID { get; set; }
        public string Url { get; set; } = "";
        public bool IsPrimary { get; set; }
    }

    // ── Довідники (атрибути + опції) ────────────────────────────────────────
    public class AttributeWithOptionsDto
    {
        public int AttributeID { get; set; }
        public string Name { get; set; } = "";
        public bool IsFilterable { get; set; }
        public List<AttributeOptionDto> Options { get; set; } = new();
    }

    public class AttributeOptionDto
    {
        public int OptionID { get; set; }
        public string Value { get; set; } = "";
    }

    public class CategoryDto
    {
        public int CategoryID { get; set; }
        public string Name { get; set; } = "";
        public int? ParentCategoryID { get; set; }
    }



    public class SaveAttributeRequest
    {
        public int? AttributeID { get; set; }
        public string Name { get; set; } = "";
        public bool IsFilterable { get; set; } = true;
        public bool IsGrouping { get; set; } = true;   // ← добавь
    }

    public class DeleteAttributeRequest
    {
        public int AttributeID { get; set; }
        public bool ForceDelete { get; set; }
    }

    public class SaveOptionRequest
    {
        public int? OptionID { get; set; }
        public int AttributeID { get; set; }
        public string Value { get; set; } = "";
    }
    public class CartItemRequest
    {
        public int VariantID { get; set; }
        public int Qty { get; set; }
    }
    public class DeleteOptionRequest
    {
        public int OptionID { get; set; }
        public bool ForceDelete { get; set; }
    }

    public class SaveCategoryRequest
    {
        public int? CategoryID { get; set; }
        public string Name { get; set; } = "";
        public int? ParentCategoryID { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class DeleteCategoryRequest
    {
        public int CategoryID { get; set; }
    }

    public class ToggleCategoryRequest
    {
        public int CategoryID { get; set; }
        public bool IsActive { get; set; }
    }
}