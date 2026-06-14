using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

[Index("Token", Name = "UQ_RefreshTokens_Token", IsUnique = true)]
public partial class RefreshToken
{
    [Key]
    public int TokenID { get; set; }

    public int UserID { get; set; }

    [StringLength(512)]
    public string Token { get; set; } = null!;

    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    [StringLength(512)]
    public string? UserAgent { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }

    [ForeignKey("UserID")]
    [InverseProperty("RefreshTokens")]
    public virtual User User { get; set; } = null!;
}
