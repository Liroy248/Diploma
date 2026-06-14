using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

public partial class AttributeOption
{
    [Key]
    public int OptionID { get; set; }

    public int AttributeID { get; set; }

    [StringLength(150)]
    public string Value { get; set; } = null!;

    [StringLength(7)]
    public string? ColorHex { get; set; }

    [ForeignKey("AttributeID")]
    [InverseProperty("AttributeOptions")]
    public virtual Attribute Attribute { get; set; } = null!;

    [InverseProperty("Option")]
    public virtual ICollection<VariantAttributeValue> VariantAttributeValues { get; set; } = new List<VariantAttributeValue>();
}
