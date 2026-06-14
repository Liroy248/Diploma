using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

public partial class VerificationCode
{
    [Key]
    public int CodeID { get; set; }

    public int UserID { get; set; }

    [StringLength(10)]
    public string Code { get; set; } = null!;

    [StringLength(30)]
    public string Purpose { get; set; } = null!;

    [StringLength(20)]
    public string Channel { get; set; } = null!;

    public DateTime ExpiresAt { get; set; }

    public DateTime? UsedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    [ForeignKey("UserID")]
    [InverseProperty("VerificationCodes")]
    public virtual User User { get; set; } = null!;
}
