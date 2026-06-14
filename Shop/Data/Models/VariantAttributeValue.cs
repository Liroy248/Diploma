using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

[PrimaryKey("VariantID", "AttributeID")]
public partial class VariantAttributeValue
{
    [Key]
    public int VariantID { get; set; }

    [Key]
    public int AttributeID { get; set; }

    public int OptionID { get; set; }

    [ForeignKey("AttributeID")]
    [InverseProperty("VariantAttributeValues")]
    public virtual Attribute Attribute { get; set; } = null!;

    [ForeignKey("OptionID")]
    [InverseProperty("VariantAttributeValues")]
    public virtual AttributeOption Option { get; set; } = null!;

    [ForeignKey("VariantID")]
    [InverseProperty("VariantAttributeValues")]
    public virtual ProductVariant Variant { get; set; } = null!;
}
