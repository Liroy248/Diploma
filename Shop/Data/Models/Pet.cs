using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Shop.Data.Models;

[Index("UserID", Name = "IX_Pets_UserID")]
public partial class Pet
{
    [Key]
    public int PetID { get; set; }

    public int UserID { get; set; }

    [StringLength(100)]
    public string Name { get; set; } = null!;

    [StringLength(50)]
    public string Species { get; set; } = null!;

    [StringLength(100)]
    public string? SpeciesCustom { get; set; }

    [StringLength(100)]
    public string? Breed { get; set; }

    public DateOnly? BirthDate { get; set; }

    [StringLength(10)]
    public string? Gender { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? WeightKg { get; set; }

    [StringLength(500)]
    public string? PhotoUrl { get; set; }

    [StringLength(2000)]
    public string? Notes { get; set; }

    [StringLength(2000)]
    public string? NotesAiSummary { get; set; }

    public bool IsActive { get; set; }

    [Column(TypeName = "datetime")]
    public DateTime CreatedAt { get; set; }

    [Column(TypeName = "datetime")]
    public DateTime? UpdatedAt { get; set; }

    [ForeignKey("UserID")]
    [InverseProperty("Pets")]
    public virtual User User { get; set; } = null!;
}
