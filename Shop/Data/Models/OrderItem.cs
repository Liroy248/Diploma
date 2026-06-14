using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

[Index("OrderID", Name = "IX_OrderItems_OrderID")]
[Index("VariantID", Name = "IX_OrderItems_VariantID")]
public partial class OrderItem
{
    [Key]
    public int OrderItemID { get; set; }

    public int OrderID { get; set; }

    public int VariantID { get; set; }

    [StringLength(300)]
    public string ProductName { get; set; } = null!;

    [StringLength(100)]
    public string SKU { get; set; } = null!;

    [StringLength(500)]
    public string? ImageUrl { get; set; }

    [StringLength(500)]
    public string? AttributesDesc { get; set; }

    public int Qty { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal UnitPrice { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? DiscountPrice { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal LineTotal { get; set; }

    [ForeignKey("OrderID")]
    [InverseProperty("OrderItems")]
    public virtual Order Order { get; set; } = null!;

    [ForeignKey("VariantID")]
    [InverseProperty("OrderItems")]
    public virtual ProductVariant Variant { get; set; } = null!;
}
