using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

public partial class Attribute
{
    [Key]
    public int AttributeID { get; set; }

    [StringLength(100)]
    public string Name { get; set; } = null!;

    public bool? IsFilterable { get; set; }

    [StringLength(10)]
    public string DisplayType { get; set; } = null!;

    public bool IsGrouping { get; set; }

    public int SortOrder { get; set; }

    [InverseProperty("Attribute")]
    public virtual ICollection<AttributeOption> AttributeOptions { get; set; } = new List<AttributeOption>();

    [InverseProperty("Attribute")]
    public virtual ICollection<VariantAttributeValue> VariantAttributeValues { get; set; } = new List<VariantAttributeValue>();
}
