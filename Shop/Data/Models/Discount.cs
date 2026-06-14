using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

public partial class Discount
{
    [Key]
    public int DiscountID { get; set; }

    public int VariantID { get; set; }

    [StringLength(10)]
    public string Type { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal Value { get; set; }

    public DateTime? StartsAt { get; set; }

    public DateTime? EndsAt { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    [ForeignKey("VariantID")]
    [InverseProperty("Discounts")]
    public virtual ProductVariant Variant { get; set; } = null!;
}
