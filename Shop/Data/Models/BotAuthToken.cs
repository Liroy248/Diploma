using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

[Index("ExpiresAt", Name = "IX_BotAuthTokens_ExpiresAt")]
[Index("Token", Name = "IX_BotAuthTokens_Token")]
[Index("UserID", Name = "IX_BotAuthTokens_UserID")]
public partial class BotAuthToken
{
    [Key]
    public int TokenID { get; set; }

    public int UserID { get; set; }

    [StringLength(100)]
    public string Token { get; set; } = null!;

    [Column(TypeName = "datetime")]
    public DateTime ExpiresAt { get; set; }

    public bool IsUsed { get; set; }

    [Column(TypeName = "datetime")]
    public DateTime CreatedAt { get; set; }

    [ForeignKey("UserID")]
    [InverseProperty("BotAuthTokens")]
    public virtual User User { get; set; } = null!;
}
