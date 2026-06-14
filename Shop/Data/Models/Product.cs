using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

public partial class Product
{
    [Key]
    public int ProductID { get; set; }

    public int CategoryID { get; set; }

    [StringLength(300)]
    public string Name { get; set; } = null!;

    public string? TechnicalDescription { get; set; }

    public DateTime? CreatedAt { get; set; }

    public string? Description { get; set; }

    [ForeignKey("CategoryID")]
    [InverseProperty("Products")]
    public virtual Category Category { get; set; } = null!;

    [InverseProperty("Product")]
    public virtual ICollection<ProductVariant> ProductVariants { get; set; } = new List<ProductVariant>();
}
