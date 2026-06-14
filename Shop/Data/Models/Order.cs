using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

[Index("CreatedAt", Name = "IX_Orders_CreatedAt", AllDescending = true)]
[Index("Status", Name = "IX_Orders_Status")]
[Index("UserID", Name = "IX_Orders_UserID")]
[Index("OrderNumber", Name = "UQ_Orders_OrderNumber", IsUnique = true)]
public partial class Order
{
    [Key]
    public int OrderID { get; set; }

    public int? UserID { get; set; }

    [StringLength(20)]
    public string OrderNumber { get; set; } = null!;

    [StringLength(20)]
    public string Status { get; set; } = null!;

    [StringLength(100)]
    public string FirstName { get; set; } = null!;

    [StringLength(100)]
    public string LastName { get; set; } = null!;

    [StringLength(100)]
    public string? MiddleName { get; set; }

    [StringLength(20)]
    public string Phone { get; set; } = null!;

    [StringLength(200)]
    public string? Email { get; set; }

    [StringLength(20)]
    public string DeliveryType { get; set; } = null!;

    [StringLength(20)]
    public string DeliveryMethod { get; set; } = null!;

    [StringLength(200)]
    public string DeliveryCity { get; set; } = null!;

    [StringLength(500)]
    public string DeliveryAddress { get; set; } = null!;

    [StringLength(20)]
    public string PaymentMethod { get; set; } = null!;

    [StringLength(1000)]
    public string? Comment { get; set; }

    public bool NoCall { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal ItemsTotal { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal DeliveryPrice { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal Total { get; set; }

    [Column(TypeName = "datetime")]
    public DateTime CreatedAt { get; set; }

    [Column(TypeName = "datetime")]
    public DateTime? UpdatedAt { get; set; }

    [InverseProperty("Order")]
    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    [ForeignKey("UserID")]
    [InverseProperty("Orders")]
    public virtual User? User { get; set; }
}
