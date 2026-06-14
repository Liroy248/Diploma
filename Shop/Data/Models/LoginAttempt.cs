using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

[Index("Identifier", "AttemptedAt", Name = "IX_LoginAttempts_Identifier")]
public partial class LoginAttempt
{
    [Key]
    public int AttemptID { get; set; }

    [StringLength(256)]
    public string Identifier { get; set; } = null!;

    [StringLength(64)]
    public string? IpAddress { get; set; }

    public bool IsSuccess { get; set; }

    public DateTime AttemptedAt { get; set; }
}
