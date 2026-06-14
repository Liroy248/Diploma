using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

[Index("UserID", Name = "IX_UserAddresses_UserID")]
public partial class UserAddress
{
    [Key]
    public int AddressID { get; set; }

    public int UserID { get; set; }

    [StringLength(100)]
    public string City { get; set; } = null!;

    [StringLength(200)]
    public string Street { get; set; } = null!;

    [StringLength(20)]
    public string Building { get; set; } = null!;

    public bool IsDefault { get; set; }

    [Column(TypeName = "datetime")]
    public DateTime CreatedAt { get; set; }

    [ForeignKey("UserID")]
    [InverseProperty("UserAddresses")]
    public virtual User User { get; set; } = null!;
}
