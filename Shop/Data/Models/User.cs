using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

public partial class User
{
    [Key]
    public int UserID { get; set; }

    [StringLength(256)]
    public string? Email { get; set; }

    [StringLength(20)]
    public string? PhoneNumber { get; set; }

    [StringLength(512)]
    public string? PasswordHash { get; set; }

    [StringLength(100)]
    public string? FirstName { get; set; }

    [StringLength(100)]
    public string? LastName { get; set; }

    public bool IsEmailConfirmed { get; set; }

    public bool IsPhoneConfirmed { get; set; }

    public bool IsActive { get; set; }

    [StringLength(100)]
    public string? TelegramUsername { get; set; }

    public long? TelegramChatId { get; set; }

    [StringLength(256)]
    public string? GoogleSubject { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? LastLoginAt { get; set; }

    [InverseProperty("User")]
    public virtual ICollection<BotAuthToken> BotAuthTokens { get; set; } = new List<BotAuthToken>();

    [InverseProperty("User")]
    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    [InverseProperty("User")]
    public virtual ICollection<Pet> Pets { get; set; } = new List<Pet>();

    [InverseProperty("User")]
    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    [InverseProperty("User")]
    public virtual ICollection<UserAddress> UserAddresses { get; set; } = new List<UserAddress>();

    [InverseProperty("User")]
    public virtual ICollection<VerificationCode> VerificationCodes { get; set; } = new List<VerificationCode>();

    [ForeignKey("UserID")]
    [InverseProperty("Users")]
    public virtual ICollection<Role> Roles { get; set; } = new List<Role>();
}
