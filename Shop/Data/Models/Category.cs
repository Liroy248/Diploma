using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

public partial class Category
{
    [Key]
    public int CategoryID { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    public int? ParentCategoryID { get; set; }

    public bool? IsActive { get; set; }

    [StringLength(500)]
    public string? ImageUrl { get; set; }

    [StringLength(200)]
    public string? Slug { get; set; }

    [InverseProperty("ParentCategory")]
    public virtual ICollection<Category> InverseParentCategory { get; set; } = new List<Category>();

    [ForeignKey("ParentCategoryID")]
    [InverseProperty("InverseParentCategory")]
    public virtual Category? ParentCategory { get; set; }

    [InverseProperty("Category")]
    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
