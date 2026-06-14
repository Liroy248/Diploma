using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

public partial class Review
{
    [Key]
    public int ReviewID { get; set; }

    public int VariantID { get; set; }

    [StringLength(150)]
    public string AuthorName { get; set; } = null!;

    public byte Rating { get; set; }

    public string? Comment { get; set; }

    public DateTime? CreatedAt { get; set; }

    public bool? IsVisible { get; set; }

    [ForeignKey("VariantID")]
    [InverseProperty("Reviews")]
    public virtual ProductVariant Variant { get; set; } = null!;
}
