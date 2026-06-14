using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

[Index("SKU", Name = "UQ__ProductV__CA1ECF0D72CAB8B8", IsUnique = true)]
public partial class ProductVariant
{
    [Key]
    public int VariantID { get; set; }

    public int ProductID { get; set; }

    [StringLength(100)]
    public string SKU { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal Price { get; set; }

    public int? StockQuantity { get; set; }

    public string? AttributesCache { get; set; }

    public bool ShowQuantitySelector { get; set; }

    public int MinQuantity { get; set; }

    public int QuantityStep { get; set; }

    [InverseProperty("Variant")]
    public virtual ICollection<Discount> Discounts { get; set; } = new List<Discount>();

    [InverseProperty("Variant")]
    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    [ForeignKey("ProductID")]
    [InverseProperty("ProductVariants")]
    public virtual Product Product { get; set; } = null!;

    [InverseProperty("Variant")]
    public virtual ICollection<ProductImage> ProductImages { get; set; } = new List<ProductImage>();

    [InverseProperty("Variant")]
    public virtual ICollection<Review> Reviews { get; set; } = new List<Review>();

    [InverseProperty("Variant")]
    public virtual ICollection<VariantAttributeValue> VariantAttributeValues { get; set; } = new List<VariantAttributeValue>();
}
