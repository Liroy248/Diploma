using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

public partial class ProductImage
{
    [Key]
    public int ImageID { get; set; }

    public int VariantID { get; set; }

    [StringLength(500)]
    public string ImageURL { get; set; } = null!;

    public bool? IsPrimary { get; set; }

    [ForeignKey("VariantID")]
    [InverseProperty("ProductImages")]
    public virtual ProductVariant Variant { get; set; } = null!;
}
