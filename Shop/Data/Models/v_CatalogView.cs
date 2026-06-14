using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

[Keyless]
public partial class v_CatalogView
{
    public int ProductID { get; set; }

    public int CategoryID { get; set; }

    [StringLength(300)]
    public string ProductName { get; set; } = null!;

    public string? TechnicalDescription { get; set; }

    [StringLength(4000)]
    public string? AvailableSizes { get; set; }

    [StringLength(4000)]
    public string? AvailableColors { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? MinPrice { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? MaxPrice { get; set; }

    public int? TotalStock { get; set; }
}
